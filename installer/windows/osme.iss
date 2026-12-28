; SPDX-License-Identifier: LGPL-3.0-or-later
; The Windows installer of OSME (decision 0046). It is built by build.ps1, which gathers what goes
; inside and says where it is (Files) and which version it is (Version).

; The test builds other versions without waiting for them to be compressed.
#ifndef Compression
  #define Compression "lzma2/max"
#endif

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
; Once the files are being changed, stopping halfway would leave no program at all.
AllowCancelDuringInstall=no
; One at a time, whoever opened it.
SetupMutex=OSME-setup,Global\OSME-setup
PrivilegesRequired=admin

; Which machines it accepts is in checks.iss, to say it in plain words.
ArchitecturesInstallIn64BitMode=x64os

ShowLanguageDialog=yes
WizardStyle=modern
Compression={#Compression}
SolidCompression=yes

[Languages]
; The first one is for a Windows in any other language.
Name: en; MessagesFile: "compiler:Default.isl,texts.en.isl"
Name: es; MessagesFile: "compiler:Languages\Spanish.isl,texts.es.isl"

[Tasks]
Name: network; Description: "{cm:FromOtherMachines}"

[InstallDelete]
; What an older version left and this one no longer has. The packages of others stay.
Type: filesandordirs; Name: "{app}\server"
Type: filesandordirs; Name: "{app}\postgresql"
Type: filesandordirs; Name: "{app}\packages\Osme.Modules.ItDesk"
; With the name in the other language, if it was installed in it.
Type: files; Name: "{autoprograms}\OSME - *.lnk"

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\brand\osme\osme.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\OSME"; Filename: "{code:Address}"; IconFilename: "{app}\osme.ico"
Name: "{autoprograms}\{cm:NewPassword}"; Filename: "{app}\osme-new-password.exe"; Parameters: "/LANG={language}"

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
  // Whether there was no data of an earlier installation.
  IsNew: Boolean;
  // Empty when the installation uses the data of an earlier one.
  Password: String;
  // What went wrong once the program was copied; empty when all went well.
  Problem: String;

function Say(Text: String; Kind: TMsgBoxType; Buttons, Unattended: Integer): Integer;
begin
  Result := SuppressibleMsgBox(Text, Kind, Buttons, Unattended);
end;

// Why this installer cannot be used with the data there is; empty when it can.
function WhyTooOld: String;
begin
  Result := '';
  if IsInstalled and IsBefore('{#Version}', VersionOfTheData) then
    Result := FmtMessage(CustomMessage('IsOlder'), ['{#Version}', VersionOfTheData]);
end;

// Before the first screen, and before anything changes.
function InitializeSetup: Boolean;
var
  Windows: TWindowsVersion;
  IsServer: Boolean;
  Why: String;
  Free, Total, Missing: Int64;
  Needed: Integer;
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

  if IsFolderOfSomebodyElse then
  begin
    Say(WhyNotThatFolder, mbCriticalError, MB_OK, IDOK);
    exit;
  end;

  Why := WhyTooOld;
  if Why <> '' then
  begin
    Say(Why, mbCriticalError, MB_OK, IDOK);
    exit;
  end;

  Needed := NeededMB;
  if IsInstalled and (VersionOfTheData <> '{#Version}') then Needed := Needed + CopyMB;

  if not GetSpaceOnDisk64(ExpandConstant('{commonappdata}'), Free, Total) then
    RaiseException(SysErrorMessage(DLLGetLastError));
  Missing := MissingMB(Free, Needed);
  if Missing > 0 then
  begin
    Say(FmtMessage(CustomMessage('NoRoom'), [IntToStr(Needed), IntToStr(Missing)]), mbCriticalError, MB_OK, IDOK);
    exit;
  end;

  Result := not IsWindows10(Windows.Major, Windows.Build, IsServer)
    or (Say(CustomMessage('OnWindows10'), mbConfirmation, MB_YESNO, IDYES) = IDYES);
end;

// With the program not copied yet: what can still stop the installation, and leave what there was at work.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Settings: AnsiString;
begin
  Result := '';
  try
    // Before anything is read from it: the folder that was looked at before the screens may be another.
    MakeFolders;
    if WhyTooOld <> '' then RaiseException(WhyTooOld);
    StopService(Service);
    StopService(DatabaseService);

    IsNew := not IsInstalled;
    if not IsNew then
    begin
      if not LoadStringFromFile(SettingsPath, Settings) then RaiseException(SettingsPath);
      Port := NumberAfter('"Port":', String(Settings));
      DatabasePort := NumberAfter(';Port=', String(Settings));
    end
    else
    begin
      if FileExists(UnfinishedPath) and not FileExists(VersionPath) then
      begin
        DelTree(DataPath('database'), True, True, True);
        DeleteFile(SettingsPath);
      end;
      if DirExists(DataPath('database')) then
        RaiseException(FmtMessage(CustomMessage('NoSettings'), [DataPath('database'), SettingsPath]));
      // The one that an installation left halfway kept: to look for a free one, it would be taken.
      ReleasePort;
      Port := FreePort(FirstPort);
      DatabasePort := FreePort(FirstDatabasePort);
    end;
    if (Port = 0) or (DatabasePort = 0) then RaiseException(CustomMessage('NoPort'));

    if not IsNew and (VersionOfTheData <> '{#Version}') then CopyData;
  except
    Result := GetExceptionMessage;
    UnmakeFolders;
    StartAgain;
  end;
end;

// However it ends: cancelled, or for a file that could not be copied.
procedure DeinitializeSetup;
begin
  StartAgain;
end;

procedure MakeItWork;
var
  Key: String;
begin
  if IsNew then
  begin
    Write(UnfinishedPath, '');
    Key := NewKey;
    MakeDatabase(DatabasePort, Key);
    SaveSettings(Port, DatabasePort, Key);
    Password := NewSystemPassword(ExpandConstant('{app}'));
    Write(VersionPath, '{#Version}');
  end
  else
  begin
    KeepPort(DatabasePort);
    MakeDatabaseService;
    StartService(DatabaseService);
  end;
  DeleteFile(UnfinishedPath);
  MakeServerService;
  StartService(Service);
  IsStopped := False;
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

// What went wrong, and where the data is as it was before updating.
function WhatWentWrong: String;
begin
  Result := FmtMessage(CustomMessage('DoesNotWork'), [Problem]);
  if LastCopy <> '' then Result := Result + #13#10#13#10 + FmtMessage(CustomMessage('CopyIsIn'), [LastCopy]);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // With the copy made and before the program changes: from here on, however this ends, the new one
  // may start and change the data. Noted later, opening the installer again would copy that data as
  // if it were of the version before, in place of the good copy.
  if (CurStep = ssInstall) and not IsNew then Write(VersionPath, '{#Version}');
  if CurStep <> ssPostInstall then exit;
  try
    MakeItWork;
  except
    Problem := GetExceptionMessage;
    Log('OSME was left without working. ' + WhatWentWrong);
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
  if Works then
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('Finished');
    Text := FmtMessage(CustomMessage('OnThisMachine'), [Address('')]);
    if WizardIsTaskSelected('network') then
    begin
      Text := Text + #13#10#13#10 + FmtMessage(CustomMessage('OnOtherMachines'), [Lowercase(GetComputerNameString), IntToStr(Port)]);
      if IsOnlyOnPublicNetworks then Text := Text + #13#10#13#10 + CustomMessage('PublicNetwork');
    end;
    if Password = '' then Text := Text + #13#10#13#10 + CustomMessage('SameAccounts');
  end
  else
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('NotFinished');
    Text := WhatWentWrong;
  end;
  Body.Caption := Text;
  Body.AdjustHeight;

  Bottom := Body.Top + Body.Height;
  // Also when something failed after it was made: next time there would be none to show.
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
  // The last thing it says.
  if CurUninstallStep = usDone then
    Say(FmtMessage(CustomMessage('DataStays'), [DataPath('')]), mbInformation, MB_OK, IDOK);
  if CurUninstallStep <> usUninstall then exit;
  StopService(Service);
  StopService(DatabaseService);
  if HasService(Service) then Run(System('sc.exe'), 'delete ' + Service);
  if HasService(DatabaseService) then Run(System('sc.exe'), 'delete ' + DatabaseService);
  CloseNetwork;
  ReleasePort;
  StopTrusting;
end;
