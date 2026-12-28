// SPDX-License-Identifier: LGPL-3.0-or-later
// What OSME asks of a machine (change 0-5-1, decisions 3 and 17). Only rules: they look at
// nothing by themselves, so tests/checks.iss tries them with machines nobody has at hand.

const
  FirstBuildOfWindows11 = 22000;
  FirstBuildOfServer2022 = 20348;
  NeededMB = 2048;

// The name of the text that says why OSME cannot be installed there; empty when it can.
function WhyNotThisMachine(Major, Build: Cardinal; IsServer, IsX64: Boolean): String;
begin
  if not IsX64 then
    Result := 'NeedsX64'
  else if IsServer and ((Major < 10) or (Build < FirstBuildOfServer2022)) then
    Result := 'NeedsNewerServer'
  else if Major < 10 then
    Result := 'NeedsNewerWindows'
  else
    Result := '';
end;

// Installed all the same, after a warning: Microsoft no longer updates it.
function IsWindows10(Major, Build: Cardinal; IsServer: Boolean): Boolean;
begin
  Result := (Major = 10) and (Build < FirstBuildOfWindows11) and not IsServer;
end;

// How many megabytes are missing, rounded up; none when there is room.
function MissingMB(FreeBytes: Int64; Needed: Integer): Int64;
begin
  Result := Int64(Needed) - FreeBytes div 1048576;
  if Result < 0 then Result := 0;
end;
