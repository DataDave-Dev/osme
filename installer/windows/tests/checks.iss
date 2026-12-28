; SPDX-License-Identifier: LGPL-3.0-or-later
; Runs the rules of checks.iss with made-up machines and installs nothing. test.ps1 builds it and
; runs it with /RESULT=<file>, which ends up with one line for each case that does not hold, and "done".

[Setup]
AppName=OSME, rules of the installer
AppVersion=0
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputBaseFilename=osme-checks

[Code]
#include "..\checks.iss"

var
  Failed: String;

procedure Expect(Which, Expected, Found: String);
begin
  if Expected <> Found then
    Failed := Failed + Which + ': expected "' + Expected + '", found "' + Found + '"' + #13#10;
end;

function YesNo(Value: Boolean): String;
begin
  if Value then Result := 'yes' else Result := 'no';
end;

function InitializeSetup: Boolean;
begin
  Expect('Windows 11', '', WhyNotThisMachine(10, 22000, False, True));
  Expect('Windows 11, the newest', '', WhyNotThisMachine(10, 26200, False, True));
  Expect('Windows 10', '', WhyNotThisMachine(10, 19045, False, True));
  Expect('Windows 8.1', 'NeedsNewerWindows', WhyNotThisMachine(6, 9600, False, True));
  Expect('Windows 7', 'NeedsNewerWindows', WhyNotThisMachine(6, 7601, False, True));
  Expect('Server 2025', '', WhyNotThisMachine(10, 26100, True, True));
  Expect('Server 2022', '', WhyNotThisMachine(10, 20348, True, True));
  Expect('Server 2019', 'NeedsNewerServer', WhyNotThisMachine(10, 17763, True, True));
  Expect('Server 2012', 'NeedsNewerServer', WhyNotThisMachine(6, 9200, True, True));
  Expect('Windows 11 on ARM', 'NeedsX64', WhyNotThisMachine(10, 26100, False, False));
  Expect('Windows 10 of 32 bits', 'NeedsX64', WhyNotThisMachine(10, 19045, False, False));

  Expect('Warns on Windows 10', 'yes', YesNo(IsWindows10(10, 19045, False)));
  Expect('Does not warn on Windows 11', 'no', YesNo(IsWindows10(10, 22000, False)));
  Expect('Does not warn on Server 2022', 'no', YesNo(IsWindows10(10, 20348, True)));

  Expect('Room to spare', '0', IntToStr(MissingMB(Int64(3000) * 1048576, 2048)));
  Expect('Just enough', '0', IntToStr(MissingMB(Int64(2048) * 1048576, 2048)));
  Expect('One byte short', '1', IntToStr(MissingMB(Int64(2048) * 1048576 - 1, 2048)));
  Expect('Half of it', '1024', IntToStr(MissingMB(Int64(1024) * 1048576, 2048)));
  Expect('A disk of many terabytes', '0', IntToStr(MissingMB(Int64(20000000) * 1048576, 2048)));

  SaveStringToFile(ExpandConstant('{param:RESULT}'), Failed + 'done', False);
  Result := False;
end;
