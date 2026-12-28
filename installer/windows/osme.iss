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

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Code]
#include "checks.iss"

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
