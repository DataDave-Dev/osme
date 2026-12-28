; SPDX-License-Identifier: LGPL-3.0-or-later
; The Windows installer of OSME (decision 0046). It is built by build.ps1, which gathers what goes
; inside and says where it is (Files) and which version it is (Version).

[Setup]
; What tells Windows that a newer installer is of the same program. It never changes.
AppId={{4D00ECA9-FF8E-4E97-852A-828D3C39B2EE}
AppName=OSME
AppVersion={#Version}
AppVerName=OSME {#Version}
AppPublisher=OSME
VersionInfoVersion={#Version}
OutputBaseFilename=osme-setup-{#Version}-x64
LicenseFile=..\..\LICENSE
SetupIconFile=..\..\brand\osme\osme.ico

; The program goes where Windows keeps programs, and the data apart, in ProgramData.
DefaultDirName={autopf}\OSME
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin

; Which machines it accepts is in checks.iss, to say it in plain words.
ArchitecturesInstallIn64BitMode=x64os

ShowLanguageDialog=yes
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

[Languages]
; The first one is for a Windows in any other language.
Name: en; MessagesFile: "compiler:Default.isl,texts.en.isl"
Name: es; MessagesFile: "compiler:Languages\Spanish.isl,texts.es.isl"

[Tasks]
Name: network; Description: "{cm:FromOtherMachines}"

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; The account of the service cannot make its own source in the log of Windows, and without one what it says is lost.
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\Osme.Host"; ValueType: expandsz; ValueName: "EventMessageFile"; ValueData: "{app}\server\System.Diagnostics.EventLog.Messages.dll"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\Osme.Host"; ValueType: dword; ValueName: "TypesSupported"; ValueData: "7"

[Run]
Filename: "{code:Address}"; Description: "{cm:OpenOsme}"; Flags: postinstall shellexec nowait skipifsilent; Check: Works

[Code]
#include "checks.iss"
#include "steps.iss"
#include "password-panel.iss"

var
  Port, DatabasePort: Integer;
  // Empty when the installation uses the data of an earlier one.
  Password: String;
  // What went wrong once the program was copied; empty when all went well.
  Problem: String;

function Say(Text: String; Kind: TMsgBoxType; Buttons, Unattended: Integer): Integer;
begin
  Result := SuppressibleMsgBox(Text, Kind, Buttons, Unattended);
end;

// Before the first screen, and before anything changes.
function InitializeSetup: Boolean;
var
  Windows: TWindowsVersion;
  IsServer: Boolean;
  Why: String;
  Free, Total, Missing: Int64;
begin
  Result := False;
  GetWindowsVersionEx(Windows);
  IsServer := Windows.ProductType <> VER_NT_WORKSTATION;

  Why := WhyNotThisMachine(Windows.Major, Windows.Build, IsServer, ProcessorArchitecture = paX64);
  if Why <> '' then
  begin
    Say(CustomMessage(Why), mbCriticalError, MB_OK, IDOK);
    exit;
  end;

  if not GetSpaceOnDisk64(ExpandConstant('{commonappdata}'), Free, Total) then
    RaiseException(SysErrorMessage(DLLGetLastError));
  Missing := MissingMB(Free, NeededMB);
  if Missing > 0 then
  begin
    Say(FmtMessage(CustomMessage('NoRoom'), [IntToStr(NeededMB), IntToStr(Missing)]), mbCriticalError, MB_OK, IDOK);
    exit;
  end;

  Result := not IsWindows10(Windows.Major, Windows.Build, IsServer)
    or (Say(CustomMessage('OnWindows10'), mbConfirmation, MB_YESNO, IDYES) = IDYES);
end;

// With the files not copied yet: what can still stop the installation without leaving anything halfway.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Settings: AnsiString;
begin
  Result := '';
  try
    StopService(Service);
    StopService(DatabaseService);

    if FileExists(UnfinishedPath) then
    begin
      DelTree(DataPath('database'), True, True, True);
      DeleteFile(SettingsPath);
    end;

    if LoadStringFromFile(SettingsPath, Settings) then
    begin
      Port := NumberAfter('"Port":', String(Settings));
      DatabasePort := NumberAfter(';Port=', String(Settings));
    end
    else if DirExists(DataPath('database')) then
      Result := FmtMessage(CustomMessage('NoSettings'), [DataPath('database'), SettingsPath])
    else
    begin
      Port := FreePort(FirstPort);
      DatabasePort := FreePort(FirstDatabasePort);
    end;
    if (Result = '') and ((Port = 0) or (DatabasePort = 0)) then
      Result := CustomMessage('NoPort');
  except
    Result := GetExceptionMessage;
  end;
end;

procedure MakeItWork;
var
  Key: String;
  IsNew: Boolean;
begin
  IsNew := not FileExists(SettingsPath);
  MakeFolders;
  if IsNew then
  begin
    Write(UnfinishedPath, '');
    Key := NewKey;
    MakeDatabase(DatabasePort, Key);
    SaveSettings(Port, DatabasePort, Key);
    Password := NewSystemPassword;
    DeleteFile(UnfinishedPath);
  end
  else
  begin
    MakeDatabaseService;
    Run(System('net.exe'), 'start ' + DatabaseService);
  end;
  MakeServerService;
  Run(System('net.exe'), 'start ' + Service);
  if not Answers(Port) then RaiseException(CustomMessage('DoesNotAnswer'));

  if WizardIsTaskSelected('network') then OpenNetwork(Port) else CloseNetwork;
  TrustCertificate;
end;

function Address(Param: String): String;
begin
  Result := 'https://localhost:' + IntToStr(Port);
end;

function Works: Boolean;
begin
  Result := Problem = '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then exit;
  try
    MakeItWork;
  except
    Problem := GetExceptionMessage;
    Log('OSME was left without working: ' + Problem);
    Say(FmtMessage(CustomMessage('DoesNotWork'), [Problem]), mbCriticalError, MB_OK, IDOK);
  end;
end;

// The last screen: where OSME is, and how to get in.
procedure CurPageChanged(CurPageID: Integer);
var
  Body: TNewStaticText;
  Text: String;
  Bottom: Integer;
begin
  if CurPageID <> wpFinished then exit;
  Body := WizardForm.FinishedLabel;
  if not Works then
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('NotFinished');
    Body.Caption := FmtMessage(CustomMessage('DoesNotWork'), [Problem]);
    Body.AdjustHeight;
    exit;
  end;

  WizardForm.FinishedHeadingLabel.Caption := CustomMessage('Finished');
  Text := FmtMessage(CustomMessage('OnThisMachine'), [Address('')]);
  if WizardIsTaskSelected('network') then
  begin
    Text := Text + #13#10#13#10 + FmtMessage(CustomMessage('OnOtherMachines'), [Lowercase(GetComputerNameString), IntToStr(Port)]);
    if IsOnlyOnPublicNetworks then Text := Text + #13#10#13#10 + CustomMessage('PublicNetwork');
  end;
  if Password = '' then Text := Text + #13#10#13#10 + CustomMessage('SameAccounts');
  Body.Caption := Text;
  Body.AdjustHeight;

  Bottom := Body.Top + Body.Height;
  if Password <> '' then
    Bottom := ShowPassword(Body.Parent, Body.Left, Bottom + ScaleY(12), Body.Width, Password);
  WizardForm.RunList.Top := Bottom + ScaleY(12);
end;

// For whoever installs without screens.
function GetCustomSetupExitCode: Integer;
begin
  if Problem = '' then Result := 0 else Result := 1;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usUninstall then exit;
  StopService(Service);
  StopService(DatabaseService);
  if HasService(Service) then Run(System('sc.exe'), 'delete ' + Service);
  if HasService(DatabaseService) then Run(System('sc.exe'), 'delete ' + DatabaseService);
  CloseNetwork;
  StopTrusting;
end;
