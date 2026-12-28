// SPDX-License-Identifier: LGPL-3.0-or-later
// What OSME asks of a machine (change 0-5-1, decisions 3 and 17). Only rules: they look at
// nothing by themselves, so tests/checks.iss tries them with machines nobody has at hand.

const
  FirstBuildOfWindows11 = 22000;
  FirstBuildOfServer2022 = 20348;
  NeededMB = 2048;

function EndsWith(Tail, Text: String): Boolean;
begin
  Result := (Length(Text) >= Length(Tail)) and (Copy(Text, Length(Text) - Length(Tail) + 1, Length(Tail)) = Tail);
end;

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

// Whether a version goes before another: 0.9.0 before 0.10.0.
function IsBefore(Version, Other: String): Boolean;
var
  A, B: Int64;
begin
  if not StrToVersion(Version, A) or not StrToVersion(Other, B) then
    RaiseException(Version + ', ' + Other + ': ?');
  Result := ComparePackedVersion(A, B) < 0;
end;

// Whether a folder is named as the copies are, a version and a date: 0.1.0-2026-12-28.
function IsNameOfCopy(Name: String): Boolean;
var
  Version: Int64;
  Date: String;
  I: Integer;
begin
  Date := Copy(Name, Length(Name) - 10, 11);
  for I := 1 to Length(Date) do
    if (Date[I] >= '0') and (Date[I] <= '9') then Date[I] := '0';
  Result := (Date = '-0000-00-00') and StrToVersion(Copy(Name, 1, Length(Name) - 11), Version);
end;

// Whether something listens on the port, in the answer of netstat. Only the numbers are read:
// the words change with the language of Windows. Who only listens has nobody at the other end, port 0.
function IsListedAsBusy(Lines: TArrayOfString; Port: Integer): Boolean;
var
  I: Integer;
  Parts: TArrayOfString;
begin
  Result := False;
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Parts := StringSplit(Trim(Lines[I]), [' '], stExcludeEmpty);
    if (GetArrayLength(Parts) >= 3) and (Parts[0] = 'TCP') then
      if EndsWith(':' + IntToStr(Port), Parts[1]) and EndsWith(':0', Parts[2]) then
        Result := True;
  end;
end;

// Whether Windows keeps the port for itself, in the answer of netsh: rows with the first and the last.
function IsListedAsKept(Lines: TArrayOfString; Port: Integer): Boolean;
var
  I: Integer;
  Parts: TArrayOfString;
begin
  Result := False;
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Parts := StringSplit(Trim(Lines[I]), [' '], stExcludeEmpty);
    if GetArrayLength(Parts) >= 2 then
      if (StrToIntDef(Parts[0], 0) > 0) and (StrToIntDef(Parts[0], 0) <= Port) and (Port <= StrToIntDef(Parts[1], 0)) then
        Result := True;
  end;
end;

// The number after a mark in a text, or 0: the ports in the settings this installer wrote.
function NumberAfter(Mark, Text: String): Integer;
var
  At: Integer;
  Digits: String;
begin
  At := Pos(Mark, Text);
  Digits := '';
  if At > 0 then
  begin
    At := At + Length(Mark);
    while (At <= Length(Text)) and (Text[At] = ' ') do At := At + 1;
    while (At <= Length(Text)) and (Text[At] >= '0') and (Text[At] <= '9') do
    begin
      Digits := Digits + Text[At];
      At := At + 1;
    end;
  end;
  Result := StrToIntDef(Digits, 0);
end;
