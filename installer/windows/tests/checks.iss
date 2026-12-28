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
var
  Lines: TArrayOfString;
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

  Expect('An older version', 'yes', YesNo(IsBefore('0.1.0', '0.2.0')));
  Expect('Ten goes after nine', 'yes', YesNo(IsBefore('0.9.0', '0.10.0')));
  Expect('The same one', 'no', YesNo(IsBefore('0.1.0', '0.1.0')));
  Expect('A newer one', 'no', YesNo(IsBefore('1.0.0', '0.10.0')));

  Expect('A copy', 'yes', YesNo(IsNameOfCopy('0.1.0-2026-12-28')));
  Expect('A copy of a longer version', 'yes', YesNo(IsNameOfCopy('0.10.0.1-2026-12-28')));
  Expect('A folder of somebody', 'no', YesNo(IsNameOfCopy('january backup')));
  Expect('One with a date', 'no', YesNo(IsNameOfCopy('mine-2026-12-28')));
  Expect('Only a date', 'no', YesNo(IsNameOfCopy('2026-12-28')));
  Expect('A copy with something else', 'no', YesNo(IsNameOfCopy('0.1.0-2026-12-28 (2)')));
  Expect('One not finished', 'no', YesNo(IsNameOfCopy('unfinished')));

  // As a Windows in German answers.
  Lines := ['Aktive Verbindungen', '', '  Proto  Lokale Adresse         Remoteadresse          Status',
    '  TCP    0.0.0.0:135            0.0.0.0:0              ABH' + #214 + 'REN',
    '  TCP    127.0.0.1:5080         0.0.0.0:0              ABH' + #214 + 'REN',
    '  TCP    [::1]:5081             [::]:0                 ABH' + #214 + 'REN',
    '  TCP    10.0.0.4:5082          10.0.0.9:443           HERGESTELLT',
    '  TCP    10.0.0.4:15083         0.0.0.0:0              ABH' + #214 + 'REN',
    '  UDP    0.0.0.0:5084           *:*'];
  Expect('Busy', 'yes', YesNo(IsListedAsBusy(Lines, 5080)));
  Expect('Busy, on version 6', 'yes', YesNo(IsListedAsBusy(Lines, 5081)));
  Expect('Only a connection going out', 'no', YesNo(IsListedAsBusy(Lines, 5082)));
  Expect('Another that ends in the same', 'no', YesNo(IsListedAsBusy(Lines, 5083)));
  Expect('Of UDP', 'no', YesNo(IsListedAsBusy(Lines, 5084)));

  Lines := ['', 'Protocol tcp Port Exclusion Ranges', '', 'Start Port    End Port', '----------    --------',
    '      5357        5357', '     50000       50059     *', '', '* - Administered port exclusions.'];
  Expect('Kept, alone', 'yes', YesNo(IsListedAsKept(Lines, 5357)));
  Expect('Kept, the last of several', 'yes', YesNo(IsListedAsKept(Lines, 50059)));
  Expect('After the last', 'no', YesNo(IsListedAsKept(Lines, 50060)));
  Expect('Before the first', 'no', YesNo(IsListedAsKept(Lines, 5080)));

  Expect('A port of the settings', '5081', IntToStr(NumberAfter('"Port":', '{ "Osme": { "Port": 5081, "DataPath": "x" } }')));
  Expect('The port of the database', '54321', IntToStr(NumberAfter(';Port=', '"Host=127.0.0.1;Port=54321;Database=osme"')));
  Expect('No port', '0', IntToStr(NumberAfter('"Port":', '{ }')));

  SaveStringToFile(ExpandConstant('{param:RESULT}'), Failed + 'done', False);
  Result := False;
end;
