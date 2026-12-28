// SPDX-License-Identifier: LGPL-3.0-or-later
// What the installer does on the machine, step by step (change 0-5-1). Nothing here asks or
// shows: osme.iss decides when, and says how it went.

const
  Service = 'OSME';
  DatabaseService = 'OSME-PostgreSQL';
  // Of the administrators, who may do anything in it, as Windows itself may. Nobody else, and
  // nothing comes from the folder above.
  Closed = 'O:BAG:BAD:P(A;OICI;FA;;;BA)(A;OICI;FA;;;SY)';
  FirstPort = 5080;
  FirstDatabasePort = 54320;
  PortsToTry = 100;
  ShowKeptPorts = 'interface ipv4 show excludedportrange protocol=tcp';
  SecondsToAnswer = 60;
  // What the installer keeps to itself. It stays after uninstalling, as the data does.
  Notes = 'SOFTWARE\OSME';

type
  TRandomBits = record
    A, B, C, D: Integer;
  end;
  // SECURITY_ATTRIBUTES
  TSecurity = record
    Size: Cardinal;
    Descriptor: UINT_PTR;
    IsInherited: BOOL;
  end;
  // BY_HANDLE_FILE_INFORMATION
  TFileInformation = record
    Attributes, Made, MadeHigh, Read, ReadHigh, Written, WrittenHigh, Volume, SizeHigh, SizeLow, Links: Cardinal;
    IndexHigh, IndexLow: Integer;
  end;

var
  // Whether what was stopped has to be at work again when this ends.
  IsStopped: Boolean;
  // Whether the folder of the data was made just now, and not by an earlier installation.
  IsFolderNew: Boolean;

// The generator of Windows for keys; the one of Pascal can be guessed. 2: the preferred one of the system.
function BCryptGenRandom(Algorithm: Cardinal; var Bits: TRandomBits; Size, Flags: Cardinal): Cardinal;
  external 'BCryptGenRandom@bcrypt.dll stdcall';
function SetEnvironmentVariable(Name, Value: String): Boolean;
  external 'SetEnvironmentVariableW@kernel32.dll stdcall';
function GetTickCount: Cardinal;
  external 'GetTickCount@kernel32.dll stdcall';
function GetNamedSecurityInfo(Name: String; Kind: Integer; What: Cardinal; var Owner: UINT_PTR;
  Group, Allowed, Audited: UINT_PTR; var Descriptor: UINT_PTR): Cardinal;
  external 'GetNamedSecurityInfoW@advapi32.dll stdcall';
function SetNamedSecurityInfo(Name: String; Kind: Integer; What: Cardinal; Owner, Group, Allowed, Audited: UINT_PTR): Cardinal;
  external 'SetNamedSecurityInfoW@advapi32.dll stdcall';
function ConvertStringSecurityDescriptorToSecurityDescriptor(Text: String; Revision: Cardinal; var Descriptor: UINT_PTR; Size: UINT_PTR): BOOL;
  external 'ConvertStringSecurityDescriptorToSecurityDescriptorW@advapi32.dll stdcall';
function GetSecurityDescriptorDacl(Descriptor: UINT_PTR; var IsThere: BOOL; var Allowed: UINT_PTR; var IsByDefault: BOOL): BOOL;
  external 'GetSecurityDescriptorDacl@advapi32.dll stdcall';
function IsWellKnownSid(Sid: UINT_PTR; Kind: Integer): BOOL;
  external 'IsWellKnownSid@advapi32.dll stdcall';
function LocalFree(Memory: UINT_PTR): UINT_PTR;
  external 'LocalFree@kernel32.dll stdcall';
function CreateDirectory(Name: String; var Security: TSecurity): BOOL;
  external 'CreateDirectoryW@kernel32.dll stdcall';
function CreateFile(Name: String; Access, Share: Cardinal; Security: UINT_PTR; How, Flags: Cardinal; Template: UINT_PTR): UINT_PTR;
  external 'CreateFileW@kernel32.dll stdcall';
function GetFileInformationByHandle(Handle: UINT_PTR; var Information: TFileInformation): BOOL;
  external 'GetFileInformationByHandle@kernel32.dll stdcall';
function CloseHandle(Handle: UINT_PTR): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

function DataPath(Name: String): String;
begin
  Result := ExpandConstant('{commonappdata}\OSME');
  if Name <> '' then Result := Result + '\' + Name;
end;

function SettingsPath: String;
begin
  Result := DataPath('config\osme.json');
end;

// Exists only while the database is being made. Found at the start, the one there was never finished;
// unless there is a version, which is written when it is: this file may have outlived it.
function UnfinishedPath: String;
begin
  Result := DataPath('config\unfinished');
end;

function VersionPath: String;
begin
  Result := DataPath('config\version');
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
  Kept := Run(System('netsh.exe'), ShowKeptPorts);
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

// What NTFS calls a folder for as long as it exists, wherever it is moved. $80: only to look at it;
// 7: shared with everybody; 3: one that exists; $02200000: a folder, and not where it may lead.
function IdentityOf(Folder: String): String;
var
  Handle: UINT_PTR;
  Information: TFileInformation;
  IsKnown: Boolean;
begin
  Handle := CreateFile(Folder, $80, 7, 0, 3, $02200000, 0);
  IsKnown := GetFileInformationByHandle(Handle, Information);
  CloseHandle(Handle);
  if not IsKnown then RaiseException(Folder + ': ?');
  Result := Format('%.8x%.8x', [Information.IndexHigh, Information.IndexLow]);
end;

// Whether the folder of the data is there and no installation of OSME made it: anybody who can sign
// in to Windows may have, and left in it what they wanted. It has to be the very same one, because
// anybody could put another in its place once somebody deletes it by hand; and of the administrators.
function IsFolderOfSomebodyElse: Boolean;
var
  Noted: String;
begin
  Result := False;
  if not DirExists(DataPath('')) then exit;
  Result := True;
  if RegQueryStringValue(HKLM, Notes, 'DataFolder', Noted) then
    Result := (Noted <> IdentityOf(DataPath(''))) or not BelongsToTheAdministrators(DataPath(''));
end;

// Why that folder is not used. With data of OSME in it, it may be a backup put back by hand: whoever
// reads this must not delete it.
function WhyNotThatFolder: String;
begin
  if FileExists(SettingsPath) then Result := 'MaybeABackup' else Result := 'NotOurs';
  Result := FmtMessage(CustomMessage(Result), [DataPath('')]);
end;

// Whether there is data of an installation that was finished.
function IsInstalled: Boolean;
begin
  Result := FileExists(SettingsPath) and (FileExists(VersionPath) or not FileExists(UnfinishedPath));
end;

// The version that last used the data. It is kept with the data, so that putting a copy back brings its own.
function VersionOfTheData: String;
var
  Text: AnsiString;
begin
  if LoadStringFromFile(VersionPath, Text) then Result := Trim(String(Text)) else Result := '0.0.0';
end;

// Its folders, which only the administrators read; each account is let into its own later. The first
// one is born closed, and one that is there is closed in a single step: there is no moment when
// somebody else can leave something in it, or read what it keeps.
procedure MakeFolders;
var
  Security: TSecurity;
  IsThere, IsByDefault: BOOL;
  Allowed: UINT_PTR;
  Code, I: Integer;
  Names: TArrayOfString;
begin
  if not ConvertStringSecurityDescriptorToSecurityDescriptor(Closed, 1, Security.Descriptor, 0) then
    RaiseException(SysErrorMessage(DLLGetLastError));
  try
    if DirExists(DataPath('')) then
    begin
      if IsFolderOfSomebodyElse then RaiseException(WhyNotThatFolder);
      GetSecurityDescriptorDacl(Security.Descriptor, IsThere, Allowed, IsByDefault);
      // 1: a file or folder; $80000004: who may do what, and nothing from the folder above.
      Code := SetNamedSecurityInfo(DataPath(''), 1, $80000004, 0, 0, Allowed, 0);
      if Code <> 0 then RaiseException(DataPath('') + ': ' + SysErrorMessage(Code));
    end
    else
    begin
      Security.Size := SizeOf(Security);
      // It fails if somebody has just made it.
      if not CreateDirectory(DataPath(''), Security) then RaiseException(DataPath('') + ': ' + SysErrorMessage(DLLGetLastError));
      IsFolderNew := True;
      if not RegWriteStringValue(HKLM, Notes, 'DataFolder', IdentityOf(DataPath(''))) then RaiseException(Notes);
    end;
  finally
    LocalFree(Security.Descriptor);
  end;
  Names := ['config', 'data', 'backup'];
  for I := 0 to 2 do
    if not ForceDirectories(DataPath(Names[I])) then RaiseException(DataPath(Names[I]) + ': ' + SysErrorMessage(DLLGetLastError));
end;

// Takes back what MakeFolders made, when nothing was installed. Only folders with nothing inside go.
procedure UnmakeFolders;
begin
  if not IsFolderNew then exit;
  RemoveDir(DataPath('config'));
  RemoveDir(DataPath('data'));
  RemoveDir(DataPath('backup'));
  RemoveDir(DataPath(''));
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
  IsStopped := True;
  if Exec(System('net.exe'), 'stop ' + Name + ' /y', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0) then exit;
  // It was not running. If it had fallen Windows is about to bring it back, and with OSME comes its
  // database, in the middle of what needs them stopped. Nothing calls that off, so it is disabled.
  Exec(System('sc.exe'), 'config ' + Name + ' start= disabled', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(System('net.exe'), 'stop ' + Name + ' /y', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

procedure StartService(Name: String);
begin
  Run(System('sc.exe'), 'config ' + Name + ' start= auto');
  Run(System('net.exe'), 'start ' + Name);
end;

// For when it may be running already, or not be able to: why not only goes to the log.
procedure TryToStart(Name: String);
begin
  if not HasService(Name) then exit;
  try
    StartService(Name);
  except
    Log(Name + ' was not started: ' + GetExceptionMessage);
  end;
end;

// OSME as it was, when it was stopped for something that in the end was not done.
procedure StartAgain;
begin
  if not IsStopped then exit;
  TryToStart(DatabaseService);
  TryToStart(Service);
  IsStopped := False;
end;

// Keeps Windows from giving the port of the database to others: it is among the ones it hands out,
// and Hyper-V takes them by the hundred when the machine starts. OSME can still use it.
procedure KeepPort(Port: Integer);
var
  Kept: String;
begin
  Kept := 'excludedportrange protocol=tcp startport=' + IntToStr(Port) + ' numberofports=1 store=persistent';
  try
    if IsListedAsKept(Run(System('netsh.exe'), ShowKeptPorts), Port) then exit;
    Run(System('netsh.exe'), 'interface ipv4 add ' + Kept);
    RegWriteStringValue(HKLM, Notes, 'KeptPort', IntToStr(Port));
  except
    // OSME works without it, until somebody else takes the port.
    Log('The port ' + IntToStr(Port) + ' was not kept: ' + GetExceptionMessage);
  end;
end;

procedure ReleasePort;
var
  Port: String;
  Code: Integer;
begin
  if not RegQueryStringValue(HKLM, Notes, 'KeptPort', Port) then exit;
  Exec(System('netsh.exe'), 'interface ipv4 delete excludedportrange protocol=tcp startport=' + Port + ' numberofports=1 store=persistent',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
  RegDeleteValue(HKLM, Notes, 'KeptPort');
end;

// PostgreSQL has ten minutes to put its data in order after the machine went off: past them its
// service would say it stopped, with the database still at it.
procedure MakeDatabaseService;
begin
  MakeService(DatabaseService,
    InQuotes(ExpandConstant('{app}\postgresql\bin\pg_ctl.exe')) + ' runservice -N ' + InQuotes(DatabaseService)
      + ' -D ' + InQuotes(DataPath('database')) + ' -w -t 600', '');
  Allow(DataPath('database'), '/grant ' + InQuotes('NT SERVICE\' + DatabaseService + ':(OI)(CI)F') + ' /T');
end;

procedure MakeServerService;
begin
  MakeService(Service,
    InQuotes(ExpandConstant('{app}\server\Osme.Host.exe')) + ' --settings-file ' + InQuotes(SettingsPath), DatabaseService);
  Allow(SettingsPath, '/grant ' + InQuotes('NT SERVICE\' + Service + ':R'));
  Allow(DataPath('data'), '/grant ' + InQuotes('NT SERVICE\' + Service + ':(OI)(CI)M'));
end;

// Only an encrypted key is given: another program could be on the port of a database that is stopped.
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
    '  "OSME_DB": "Host=127.0.0.1;Port=' + IntToStr(DatabasePort) + ';Database=osme;Username=osme;Require Auth=ScramSHA256;Password=' + Key + '",' + #13#10 +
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

    KeepPort(DatabasePort);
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
  Began: Cardinal;
begin
  Result := False;
  Began := GetTickCount;
  repeat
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
  until GetTickCount - Began > SecondsToAnswer * 1000;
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
// OSME says which, and refuses one that is good for anything else: that folder is not only of the
// administrators.
procedure TrustCertificate;
var
  Said: TArrayOfString;
  Path: String;
begin
  StopTrusting;
  Path := ExpandConstant('{tmp}\osme.cer');
  try
    Said := StringSplit(RunForLine(ExpandConstant('{app}\server\Osme.Host.exe'),
      '--settings-file ' + InQuotes(SettingsPath) + ' --certificate-to-trust'), [' '], stExcludeEmpty);
    if GetArrayLength(Said) <> 2 then RaiseException('?');
    Write(Path, '-----BEGIN CERTIFICATE-----' + #13#10 + Said[1] + #13#10 + '-----END CERTIFICATE-----' + #13#10);
    Run(System('certutil.exe'), '-f -addstore Root ' + InQuotes(Path));
    // Windows calls a certificate by its fingerprint.
    RegWriteStringValue(HKLM, Notes, 'TrustedCertificate', Said[0]);
  except
    // OSME works all the same: the browser of this machine warns once, as the others do.
    Log('The certificate is not trusted: ' + GetExceptionMessage);
  end;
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

// Where the copy is, or nothing. There is one at most; what somebody else left there is not one.
function LastCopy: String;
var
  Found: TFindRec;
begin
  Result := '';
  if not FindFirst(DataPath('backup\*'), Found) then exit;
  try
    repeat
      if IsNameOfCopy(Found.Name) then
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
  if FileExists(DataPath('database\postmaster.pid')) then
  begin
    TryToStart(DatabaseService);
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
  if DirExists(Unfinished) and not DelTree(Unfinished, True, True, True) then
    RaiseException(FmtMessage(CustomMessage('NotCopied'), [Unfinished]));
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
