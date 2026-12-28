// SPDX-License-Identifier: LGPL-3.0-or-later
// What the installer does on the machine, step by step (change 0-5-1). Nothing here asks or
// shows: osme.iss decides when, and says how it went.

const
  Service = 'OSME';
  DatabaseService = 'OSME-PostgreSQL';
  Administrators = '*S-1-5-32-544';
  LocalSystem = '*S-1-5-18';
  FirstPort = 5080;
  FirstDatabasePort = 54320;
  PortsToTry = 100;
  SecondsToAnswer = 60;
  // What the installer keeps to itself. It stays after uninstalling, as the data does.
  Notes = 'SOFTWARE\OSME';

type
  TRandomBits = record
    A, B, C, D: Integer;
  end;

// The generator of Windows for keys; the one of Pascal can be guessed. 2: the preferred one of the system.
function BCryptGenRandom(Algorithm: Cardinal; var Bits: TRandomBits; Size, Flags: Cardinal): Cardinal;
  external 'BCryptGenRandom@bcrypt.dll stdcall';
function SetEnvironmentVariable(Name, Value: String): Boolean;
  external 'SetEnvironmentVariableW@kernel32.dll stdcall';
function GetNamedSecurityInfo(Name: String; Kind: Integer; What: Cardinal; var Owner: UINT_PTR;
  Group, Allowed, Audited: UINT_PTR; var Descriptor: UINT_PTR): Cardinal;
  external 'GetNamedSecurityInfoW@advapi32.dll stdcall';
function IsWellKnownSid(Sid: UINT_PTR; Kind: Integer): BOOL;
  external 'IsWellKnownSid@advapi32.dll stdcall';
function LocalFree(Memory: UINT_PTR): UINT_PTR;
  external 'LocalFree@kernel32.dll stdcall';

function DataPath(Name: String): String;
begin
  Result := ExpandConstant('{commonappdata}\OSME');
  if Name <> '' then Result := Result + '\' + Name;
end;

function SettingsPath: String;
begin
  Result := DataPath('config\osme.json');
end;

// Exists only while the database is being made: found at the start, the one there was never finished.
function UnfinishedPath: String;
begin
  Result := DataPath('config\unfinished');
end;

function InQuotes(Text: String): String;
begin
  Result := '"' + Text + '"';
end;

// Runs a program without a window and gives what it says. One that ends badly stops the step with
// what it said. What it is given is not written anywhere, so nothing secret may go in Params either.
function Run(FileName, Params: String): TArrayOfString;
var
  Code: Integer;
  Output: TExecOutput;
  Said: String;
begin
  if not ExecAndCaptureOutput(FileName, Params, ExtractFileDir(FileName), SW_HIDE, ewWaitUntilTerminated, Code, Output) then
    RaiseException(ExtractFileName(FileName) + ': ' + SysErrorMessage(Code));
  if Code <> 0 then
  begin
    Said := Trim(StringJoin(#13#10, Output.StdErr));
    if Said = '' then Said := Trim(StringJoin(#13#10, Output.StdOut));
    RaiseException(ExtractFileName(FileName) + ' (' + IntToStr(Code) + '): ' + Said);
  end;
  Result := Output.StdOut;
end;

// The only line a program had to say.
function RunForLine(FileName, Params: String): String;
var
  Lines: TArrayOfString;
begin
  Lines := Run(FileName, Params);
  if GetArrayLength(Lines) = 0 then RaiseException(ExtractFileName(FileName) + ': ?');
  Result := Trim(Lines[0]);
end;

function System(Name: String): String;
begin
  Result := ExpandConstant('{sys}\') + Name;
end;

procedure Allow(Path, Rights: String);
begin
  Run(System('icacls.exe'), InQuotes(Path) + ' ' + Rights + ' /Q');
end;

procedure Write(Path, Text: String);
begin
  if not SaveStringToFile(Path, Text, False) then
    RaiseException(Path + ': ' + SysErrorMessage(DLLGetLastError));
end;

// 256 bits, in letters and digits that need no quotes anywhere.
function NewKey: String;
var
  Bits: TRandomBits;
  I: Integer;
begin
  Result := '';
  for I := 1 to 2 do
  begin
    if BCryptGenRandom(0, Bits, 16, 2) <> 0 then RaiseException('BCryptGenRandom');
    Result := Result + Format('%.8x%.8x%.8x%.8x', [Bits.A, Bits.B, Bits.C, Bits.D]);
  end;
end;

// The first free port from one on, or 0.
function FreePort(First: Integer): Integer;
var
  Listening, Kept: TArrayOfString;
  Port: Integer;
begin
  Listening := Run(System('netstat.exe'), '-an');
  Kept := Run(System('netsh.exe'), 'interface ipv4 show excludedportrange protocol=tcp');
  Result := 0;
  for Port := First + PortsToTry - 1 downto First do
    if not IsListedAsBusy(Listening, Port) and not IsListedAsKept(Kept, Port) then
      Result := Port;
end;

function HasService(Name: String): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\' + Name);
end;

function BelongsToTheAdministrators(Folder: String): Boolean;
var
  Owner, Descriptor: UINT_PTR;
  Code: Cardinal;
begin
  // 1: a file or folder; 1: its owner; 26: the group of the administrators.
  Code := GetNamedSecurityInfo(Folder, 1, 1, Owner, 0, 0, 0, Descriptor);
  if Code <> 0 then RaiseException(Folder + ': ' + SysErrorMessage(Code));
  Result := IsWellKnownSid(Owner, 26);
  LocalFree(Descriptor);
end;

// Whether the folder of the data is there and no installation of OSME made it: anybody who can sign
// in to Windows may have, and left in it what they wanted. The owner is looked at too, because the
// note stays when somebody deletes the folder by hand, and anybody could make it anew.
function IsFolderOfSomebodyElse: Boolean;
begin
  Result := DirExists(DataPath(''))
    and (not RegValueExists(HKLM, Notes, 'DataPath') or not BelongsToTheAdministrators(DataPath('')));
end;

// Whether there is data of an installation that was finished.
function IsInstalled: Boolean;
begin
  Result := FileExists(SettingsPath) and not FileExists(UnfinishedPath);
end;

function VersionPath: String;
begin
  Result := DataPath('config\version');
end;

// The version that last used the data. It is kept with the data, so that putting a copy back brings its own.
function VersionOfTheData: String;
var
  Text: AnsiString;
begin
  if LoadStringFromFile(VersionPath, Text) then Result := Trim(String(Text)) else Result := '0.0.0';
end;

// Its folders, which only the administrators read; each account is let into its own later.
procedure MakeFolders;
var
  IsNew: Boolean;
begin
  IsNew := not DirExists(DataPath(''));
  if IsNew then
  begin
    // It fails if somebody has just made it.
    if not CreateDir(DataPath('')) then RaiseException(DataPath('') + ': ' + SysErrorMessage(DLLGetLastError));
    RegWriteStringValue(HKLM, Notes, 'DataPath', DataPath(''));
  end;
  Allow(DataPath(''), '/setowner ' + Administrators);
  Allow(DataPath(''), '/reset');
  Allow(DataPath(''), '/inheritance:r /grant ' + Administrators + ':(OI)(CI)F ' + LocalSystem + ':(OI)(CI)F');
  // Until here Windows let anybody leave something in it.
  if IsNew then DelTree(DataPath('*'), False, True, True);
  ForceDirectories(DataPath('config'));
  ForceDirectories(DataPath('data'));
  ForceDirectories(DataPath('backup'));
end;

// A service with an account of its own, that starts with the machine and comes back if it falls.
procedure MakeService(Name, Command, Needs: String);
var
  Verb: String;
begin
  if HasService(Name) then Verb := 'config' else Verb := 'create';
  StringChangeEx(Command, '"', '\"', True);
  Command := Verb + ' ' + Name + ' binPath= ' + InQuotes(Command) + ' obj= ' + InQuotes('NT SERVICE\' + Name) + ' start= auto';
  if Needs <> '' then Command := Command + ' depend= ' + Needs;
  Run(System('sc.exe'), Command);
  Run(System('sc.exe'), 'failure ' + Name + ' reset= 86400 actions= restart/5000/restart/5000/restart/60000');
end;

procedure StopService(Name: String);
var
  Code: Integer;
begin
  if not HasService(Name) then exit;
  // Disabled until StartService: one that had fallen is stopped, but Windows is about to bring it back,
  // and with OSME comes its database, in the middle of what needed them stopped.
  Exec(System('sc.exe'), 'config ' + Name + ' start= disabled', '', SW_HIDE, ewWaitUntilTerminated, Code);
  // Its answer is not looked at: it also ends badly when the service was already stopped.
  Exec(System('net.exe'), 'stop ' + Name + ' /y', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

procedure StartService(Name: String);
begin
  Run(System('sc.exe'), 'config ' + Name + ' start= auto');
  Run(System('net.exe'), 'start ' + Name);
end;

// OSME as it was, when it was stopped for something that in the end was not done.
procedure StartAgain;
begin
  if not HasService(Service) then exit;
  try
    StartService(DatabaseService);
    StartService(Service);
  except
    // What is said is why nothing was done.
    Log('OSME did not start again: ' + GetExceptionMessage);
  end;
end;

procedure MakeDatabaseService;
begin
  MakeService(DatabaseService,
    InQuotes(ExpandConstant('{app}\postgresql\bin\pg_ctl.exe')) + ' runservice -N ' + InQuotes(DatabaseService)
      + ' -D ' + InQuotes(DataPath('database')) + ' -w', '');
  Allow(DataPath('database'), '/grant ' + InQuotes('NT SERVICE\' + DatabaseService + ':(OI)(CI)F') + ' /T');
end;

procedure MakeServerService;
begin
  MakeService(Service,
    InQuotes(ExpandConstant('{app}\server\Osme.Host.exe')) + ' --settings-file ' + InQuotes(SettingsPath), DatabaseService);
  Allow(SettingsPath, '/grant ' + InQuotes('NT SERVICE\' + Service + ':R'));
  Allow(DataPath('data'), '/grant ' + InQuotes('NT SERVICE\' + Service + ':(OI)(CI)M'));
end;

procedure SaveSettings(Port, DatabasePort: Integer; Key: String);
var
  Data, Packages: String;
begin
  Data := DataPath('data');
  Packages := ExpandConstant('{app}\packages');
  StringChangeEx(Data, '\', '\\', True);
  StringChangeEx(Packages, '\', '\\', True);
  Write(SettingsPath,
    '{' + #13#10 +
    '  "OSME_DB": "Host=127.0.0.1;Port=' + IntToStr(DatabasePort) + ';Database=osme;Username=osme;Password=' + Key + '",' + #13#10 +
    '  "Osme": {' + #13#10 +
    '    "Port": ' + IntToStr(Port) + ',' + #13#10 +
    '    "DataPath": "' + Data + '",' + #13#10 +
    '    "PackagesPath": "' + Packages + '"' + #13#10 +
    '  }' + #13#10 +
    '}' + #13#10);
end;

// The database, with a key of its own and closed to everybody but OSME.
procedure MakeDatabase(DatabasePort: Integer; Key: String);
var
  Bin, Me, OwnerKey, OwnerKeyPath, Orders: String;
begin
  Bin := ExpandConstant('{app}\postgresql\bin\');
  // Gone when this ends: it only serves to make the user of OSME, and afterwards nobody gets in with it.
  OwnerKey := NewKey;
  OwnerKeyPath := DataPath('config\owner-key');
  Orders := DataPath('config\orders.sql');

  ForceDirectories(DataPath('database'));
  // initdb gives up the rights of an administrator, so whoever installs is let in by name while it runs.
  Me := RunForLine(System('whoami.exe'), '/user /fo csv /nh');
  Me := '*' + RemoveQuotes(Copy(Me, Pos('","', Me) + 2, Length(Me)));
  try
    Allow(DataPath('database'), '/grant ' + Me + ':(OI)(CI)F');
    Write(OwnerKeyPath, OwnerKey);
    Allow(OwnerKeyPath, '/grant ' + Me + ':R');
    Run(Bin + 'initdb.exe', '-D ' + InQuotes(DataPath('database'))
      + ' -U postgres -E UTF8 --locale=C --locale-provider=icu --icu-locale=es -A scram-sha-256 --pwfile=' + InQuotes(OwnerKeyPath));
    SaveStringToFile(DataPath('database\postgresql.conf'), #10
      + '# OSME' + #10
      + 'listen_addresses = ''127.0.0.1''' + #10
      + 'port = ' + IntToStr(DatabasePort) + #10
      // Next to the data, which only the administrators read; any user reads the log of Windows.
      // One file for each day of the week, that starts over a week later.
      + 'logging_collector = on' + #10
      + 'log_directory = ''log''' + #10
      + 'log_filename = ''%a.log''' + #10
      + 'log_rotation_age = 1d' + #10
      + 'log_rotation_size = 0' + #10
      + 'log_truncate_on_rotation = on' + #10, True);
    Allow(DataPath('database'), '/remove:g ' + Me + ' /T');

    MakeDatabaseService;
    StartService(DatabaseService);

    Write(Orders, 'create role osme login password ''' + Key + ''';' + #10
      + 'create database osme owner osme;' + #10);
    SetEnvironmentVariable('PGPASSWORD', OwnerKey);
    Run(Bin + 'psql.exe', '-X -q -v ON_ERROR_STOP=1 -h 127.0.0.1 -p ' + IntToStr(DatabasePort)
      + ' -U postgres -d postgres -f ' + InQuotes(Orders));
    // On Windows it rules from the next connection on, without telling the server.
    Write(DataPath('database\pg_hba.conf'), '# OSME: its user, on its database, from this machine. Nobody else.' + #10
      + 'host osme osme 127.0.0.1/32 scram-sha-256' + #10);
  finally
    SetEnvironmentVariable('PGPASSWORD', '');
    DeleteFile(OwnerKeyPath);
    DeleteFile(Orders);
  end;
end;

// A temporary password for the system account, straight from the program that makes it.
function NewSystemPassword(ProgramFolder: String): String;
begin
  Result := RunForLine(ProgramFolder + '\server\Osme.Host.exe',
    '--settings-file ' + InQuotes(SettingsPath) + ' --issue-system-password');
end;

// Whether OSME answers, waiting for it as long as was decided.
function Answers(Port: Integer): Boolean;
var
  Request: Variant;
  Second: Integer;
begin
  Result := False;
  for Second := 1 to SecondsToAnswer do
  begin
    try
      Request := CreateOleObject('MSXML2.ServerXMLHTTP.6.0');
      Request.setTimeouts(1000, 1000, 1000, 5000);
      // Its certificate is its own, and may not be a trusted one yet.
      Request.setOption(2, 13056);
      Request.open('GET', 'https://localhost:' + IntToStr(Port) + '/api/session', False);
      Request.send;
      Result := Request.status = 200;
    except
      Log('OSME does not answer yet: ' + GetExceptionMessage);
    end;
    if Result then exit;
    Sleep(1000);
  end;
end;

// --- The network ---

procedure CloseNetwork;
var
  Code: Integer;
begin
  // Its answer is not looked at: it also ends badly when there was no rule.
  Exec(System('netsh.exe'), 'advfirewall firewall delete rule name=' + Service, '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

// Lets the other machines of a private or domain network reach OSME; never those of a public one.
procedure OpenNetwork(Port: Integer);
begin
  CloseNetwork;
  Run(System('netsh.exe'), 'advfirewall firewall add rule name=' + Service + ' dir=in action=allow protocol=TCP localport=' + IntToStr(Port)
    + ' profile=private,domain program=' + InQuotes(ExpandConstant('{app}\server\Osme.Host.exe')));
end;

// Whether Windows takes every network this machine is on for a public one, where the rule does not hold.
function IsOnlyOnPublicNetworks: Boolean;
var
  Firewall: Variant;
  Kinds: Integer;
begin
  Result := False;
  try
    Firewall := CreateOleObject('HNetCfg.FwPolicy2');
    // 1, domain; 2, private; 4, public. More than one when the machine is on several.
    Kinds := Firewall.CurrentProfileTypes;
    Result := (Kinds and 3) = 0;
  except
    Log('The kind of network is not known: ' + GetExceptionMessage);
  end;
end;

// --- The certificate ---

// Only the one this installer added, which is noted when it is.
procedure StopTrusting;
var
  Certificate: String;
  Code: Integer;
begin
  if not RegQueryStringValue(HKLM, Notes, 'TrustedCertificate', Certificate) then exit;
  Exec(System('certutil.exe'), '-delstore Root ' + Certificate, '', SW_HIDE, ewWaitUntilTerminated, Code);
  RegDeleteValue(HKLM, Notes, 'TrustedCertificate');
end;

// The browsers of this machine take the certificate OSME is using for a good one, and no other of OSME.
procedure TrustCertificate;
var
  Path: String;
begin
  Path := DataPath('data\osme-certificate.cer');
  StopTrusting;
  Run(System('certutil.exe'), '-f -addstore Root ' + InQuotes(Path));
  // Windows calls a certificate by this fingerprint.
  RegWriteStringValue(HKLM, Notes, 'TrustedCertificate', GetSHA1OfFile(Path));
end;

// --- The copy before updating ---

function SizeOfFolder(Path: String): Int64;
var
  Found: TFindRec;
begin
  Result := 0;
  if not FindFirst(Path + '\*', Found) then exit;
  try
    repeat
      if (Found.Name = '.') or (Found.Name = '..') then continue;
      if Found.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
        Result := Result + SizeOfFolder(Path + '\' + Found.Name)
      else
        Result := Result + Int64(Found.SizeHigh) * 4294967296 + Found.SizeLow;
    until not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

// What a copy takes, in MB.
function CopyMB: Integer;
begin
  Result := (SizeOfFolder(DataPath('config')) + SizeOfFolder(DataPath('data')) + SizeOfFolder(DataPath('database'))) div 1048576 + 1;
end;

// Where the copy is, or nothing. There is one at most.
function LastCopy: String;
var
  Found: TFindRec;
begin
  Result := '';
  if not FindFirst(DataPath('backup\*'), Found) then exit;
  try
    repeat
      if (Found.Name <> '.') and (Found.Name <> '..') and (Found.Name <> 'unfinished') then
        Result := DataPath('backup\') + Found.Name;
    until not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

procedure CopyFolder(Name, Target: String);
var
  Code: Integer;
  Output: TExecOutput;
begin
  // As a backup program (/B), because the certificate is closed even to the administrators. Without
  // the permissions: the copy takes the ones of its folder.
  if not ExecAndCaptureOutput(System('robocopy.exe'), InQuotes(DataPath(Name)) + ' ' + InQuotes(Target + '\' + Name)
      + ' /E /B /COPY:DAT /DCOPY:DAT /XJ /R:2 /W:2 /NP /NJH /NJS /NDL /NFL', '', SW_HIDE, ewWaitUntilTerminated, Code, Output) then
    RaiseException(SysErrorMessage(Code));
  // From 8 on something was not copied; below, they are ways of saying it went well.
  if Code >= 8 then
  begin
    Log('robocopy (' + IntToStr(Code) + '): ' + StringJoin(#13#10, Output.StdOut));
    RaiseException(FmtMessage(CustomMessage('NotCopied'), [DataPath(Name)]));
  end;
end;

// Files copied from a database at work are no copy. PostgreSQL takes this file away when it closes
// well; if it fell it is still there, and starting it once more puts the data in order.
procedure CloseDatabase;
begin
  if FileExists(DataPath('database\postmaster.pid')) and HasService(DatabaseService) then
  begin
    StartService(DatabaseService);
    StopService(DatabaseService);
  end;
  if FileExists(DataPath('database\postmaster.pid')) then RaiseException(CustomMessage('DoesNotStop'));
end;

// Copies what OSME keeps, with everything stopped. The copy there was goes only when this one is whole.
procedure CopyData;
var
  Unfinished, Target: String;
begin
  Unfinished := DataPath('backup\unfinished');
  Target := DataPath('backup\') + VersionOfTheData + '-' + GetDateTimeString('yyyy/mm/dd', '-', ':');
  CloseDatabase;
  DelTree(Unfinished, True, True, True);
  try
    CopyFolder('config', Unfinished);
    CopyFolder('data', Unfinished);
    CopyFolder('database', Unfinished);
  except
    DelTree(Unfinished, True, True, True);
    RaiseException(GetExceptionMessage);
  end;
  if (LastCopy <> '') and not DelTree(LastCopy, True, True, True) then
    RaiseException(FmtMessage(CustomMessage('NotCopied'), [LastCopy]));
  if not RenameFile(Unfinished, Target) then RaiseException(Target + ': ' + SysErrorMessage(DLLGetLastError));
end;
