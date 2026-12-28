# SPDX-License-Identifier: LGPL-3.0-or-later
# Tries the installer that build.ps1 left in artifacts/installer. It installs OSME for real, more
# than once, and deletes its data: run it on a machine nobody needs, such as the one of GitHub.
# It leaves what each installation wrote, and pictures of its screens, in artifacts/installer/tried.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-StrictMode -Version Latest

$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$out = "$repo\artifacts\installer"
$tried = "$out\tried"
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (Test-Path $tried) { Remove-Item -Recurse $tried }
New-Item -ItemType Directory $tried | Out-Null

$data = 'C:\ProgramData\OSME'
$settings = "$data\config\osme.json"
$program = 'C:\Program Files\OSME'
$menu = 'C:\ProgramData\Microsoft\Windows\Start Menu\Programs'
$installer = (Get-Item "$out\osme-setup-*-x64.exe").FullName
$version = (Get-Item $installer).VersionInfo.FileVersion.Trim() -replace '^(\d+\.\d+\.\d+).*', '$1'
$began = Get-Date

. "$PSScriptRoot\tests\support.ps1"

Write-Output '--- The rules, with made-up machines'
& $iscc /Qp "/O$out" "$PSScriptRoot\tests\checks.iss"
Start-Process "$out\osme-checks.exe" -ArgumentList '/VERYSILENT', "/RESULT=$tried\checks.txt" -Wait
CheckSame 'every rule holds' 'done' (Get-Content -Raw "$tried\checks.txt")

Write-Output '--- When it must not install'
Copy-Item $installer C:\Users\Public\osme-setup.exe
Check 'Windows asks for an administrator' (Test-AsksForAdministrator C:\Users\Public\osme-setup.exe)
Check 'and without one nothing changes' (-not (Test-Path $program) -and -not (Test-Path $data) -and -not (Get-Service OSME* -ErrorAction Ignore))
Invoke-AsGuest "mkdir $data&& echo mine> $data\mine.txt" | Out-Null
Invoke-Setup $installer 'foreign-folder' -Expected 1
Check 'it says which folder is not of OSME' ((Get-Content -Raw "$tried\foreign-folder.log").Contains("The folder $data is already on this computer"))
Check 'which stays as it was' ((Get-ChildItem $data).Name -eq 'mine.txt' -and -not (Test-Path $program))
Remove-Item -Recurse $data
Invoke-WithoutRoom $installer 'no-room-at-all'
Check 'without room it says how much is missing' ((Get-Content -Raw "$tried\no-room-at-all.log") -match '\d+ MB')
Check 'and the machine is as it was' (-not (Test-Path $program) -and -not (Test-Path $data) -and -not (Get-Service OSME* -ErrorAction Ignore))

Write-Output '--- Next to another PostgreSQL, and with the port 5080 taken'
$others = @(Get-Trusted)
Write-Output "certificates with the name of this machine it already trusted: $others"
Set-Service postgresql-x64-17 -StartupType Manual
Start-Service postgresql-x64-17
$taker = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Any, 5080)
$taker.Start()

# From the moment it looks for free ports, with the first look at the folder already done.
$signal = Start-ThreadJob { while (-not (Get-Process netstat -ErrorAction Ignore)) { }; Set-Content C:\Users\Public\now '' }
Check 'nobody else can leave anything where the data goes, while it is installed' (-not (Test-GuestManages "if not exist C:\Users\Public\now goto again`r`nmkdir $data\planted" {
    Invoke-Setup $installer 'install' }))
Check 'and they were trying' (Test-Path C:\Users\Public\now)
Remove-Job -Force $signal
Remove-Item C:\Users\Public\now
CheckSame 'only the administrators and Windows are let in' 'BUILTIN\Administrators NT AUTHORITY\SYSTEM' ((Get-Acl $data).Access.IdentityReference.Value | Sort-Object)

Check 'both services run' (@(Get-Service OSME, OSME-PostgreSQL | Where-Object Status -eq 'Running').Count -eq 2)
$accounts = Get-CimInstance Win32_Service -Filter "Name like 'OSME%'"
Check 'each with an account of its own' (-not ($accounts | Where-Object { $_.StartName -ne "NT SERVICE\$($_.Name)" }))
Check 'and both start with the machine' (-not ($accounts | Where-Object StartMode -ne 'Auto'))
CheckSame 'OSME took the next port' 5081 (Get-Port)
CheckSame 'and the Start menu goes to it' 'URL=https://localhost:5081' (Get-Content "$menu\OSME.url" | Where-Object { $_ -like 'URL=*' })
Check 'who had 5080 still has it' $taker.Server.IsBound
Check 'the other PostgreSQL is still running' ((Get-Service postgresql-x64-17).Status -eq 'Running')
Check 'the database only listens to this machine' (-not (Get-NetTCPConnection -LocalPort 54320 -State Listen | Where-Object LocalAddress -ne '127.0.0.1'))
Check 'and Windows keeps its port for it' ((Get-KeptPorts) -match '54320 +54320 +\*')
Check 'the licenses of what goes inside are there' (@('OSME', 'PostgreSQL', 'ICU', '.NET', 'Npgsql', 'libsodium - LICENSE', 'react - LICENSE', 'Inno Setup' |
    Where-Object { -not (Test-Path "$program\licenses\$_.txt") }).Count -eq 0)
CheckSame 'nothing was left of making it' 'osme.json version' (Get-ChildItem "$data\config" | Sort-Object Name).Name

$env:PGPASSWORD = Get-Key
$PSNativeCommandUseErrorActionPreference = $false
function Ask($User, $Database, $Query) { (& "$program\postgresql\bin\psql.exe" -X -h 127.0.0.1 -p 54320 -U $User -d $Database -Atc $Query 2>&1) -join "`n" }
Check 'the superuser of the database cannot get in' ((Ask 'postgres' 'postgres' 'select 1') -like '*no pg_hba.conf entry*')
Check 'nor OSME to the database of the superuser' ((Ask 'osme' 'postgres' 'select 1') -like '*no pg_hba.conf entry*')
Check 'OSME only gives its key encrypted' ((Get-Content -Raw $settings) -match 'Require Auth=ScramSHA256')
CheckSame 'OSME is not a superuser' 'f' (Ask 'osme' 'osme' 'select rolsuper or rolcreatedb or rolcreaterole from pg_roles where rolname = current_user')
$PSNativeCommandUseErrorActionPreference = $true
$env:PGPASSWORD = $null

Write-Output '--- The network and the certificate'
$rule = Get-NetFirewallRule -DisplayName OSME
Check 'one rule, for private and domain networks only' (@($rule).Count -eq 1 -and "$($rule.Profile)" -eq 'Domain, Private')
Check 'and for the port of OSME only' (($rule | Get-NetFirewallPortFilter).LocalPort -eq '5081')
CheckSame 'this machine trusts the certificate in use, and no other of OSME' (Get-InUse) (Get-TrustedOfOsme)
Check 'without its key' (-not (Get-Item "Cert:\LocalMachine\Root\$(Get-InUse)").HasPrivateKey)
CheckSame 'so there is no warning' 200 (curl.exe --silent --show-error --output NUL --write-out '%{http_code}' https://localhost:5081/)

Write-Output '--- As a service of Windows'
$service = Get-CimInstance Win32_Service -Filter "Name = 'OSME'"
function Start-OsmeWith($Argument) {
    Stop-Service OSME
    Invoke-CimMethod $service -MethodName Change -Arguments @{ PathName = "$($service.PathName)$Argument" } | Out-Null
    Start-Service OSME
    if (-not (Wait-Until { Test-Answers })) { throw 'OSME does not answer' }
}
Start-OsmeWith ' --reset-system-password'
Start-OsmeWith ''
Check 'a password it makes is not in the log of Windows, which says how to ask for one' (Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Osme.Host'; StartTime = $began } |
    Where-Object Message -match '--issue-system-password')

# OSME needs its accounts to get ready, and for a while somebody else has them.
function Start-OsmeHeld($Seconds) {
    Stop-Service OSME
    $env:PGPASSWORD = Get-Key
    Start-Process "$program\postgresql\bin\psql.exe" -NoNewWindow -ArgumentList '-X', '-q', '-h', '127.0.0.1', '-p', '54320', '-U', 'osme', '-d', 'osme', '-c',
        "`"begin; lock table core.user_account in access exclusive mode; select pg_sleep($Seconds)`""
    $env:PGPASSWORD = $null
    Start-Sleep 2
    Start-Service OSME
}
Start-OsmeHeld 15
Stop-Service OSME
Check 'told to stop while it gets ready, it does not come back' (-not (Wait-Until { (Get-Service OSME).Status -ne 'Stopped' } 20))
Start-OsmeHeld 45
Check 'a start longer than what Windows waits ends well' (-not (Test-Answers) -and (Wait-Until { Test-Answers } 180))

Stop-Process -Force -Id (Get-Content "$data\database\postmaster.pid")[0]
Check 'with its database fallen, both come back on their own' ((Wait-Until { (Get-Service OSME-PostgreSQL).Status -eq 'Stopped' }) -and (Wait-Until { Test-Answers } 240))

Write-Output '--- Signing in'
$temporary = & "$program\server\Osme.Host.exe" --settings-file $settings --issue-system-password 2>$null
$own = "Installer-test-$(Get-Random)-Aa1"
$system = New-Session
Check 'system signs in with a temporary password' (Send $system Post /api/session @{ username = 'system'; password = $temporary }).ok
Check 'and changes it' (Send $system Post /api/session/password @{ current_password = $temporary; password = $own }).ok
Check 'the first setup is done' (Send $system Post /api/setup @{ company_name = 'Acme'; given_name = 'Ana'; first_surname = 'Admin'; username = 'ana'; password = $own }).ok
$ana = New-Session
Check 'its administrator signs in' (Send $ana Post /api/session @{ username = 'ana'; password = $own }).ok
Check 'IT desk is there' ((Send $ana Get /api/packages).data.name -contains 'itdesk')
$ticket = "/api/docs/itdesk.ticket/$((Send $ana Post /api/docs/itdesk.ticket @{ title = 'Kept through everything' }).data.id)"
$picture = Get-Item "$repo\brand\osme\osme-logo-dark.png"
$attached = Invoke-RestMethod "$(Get-Address)$ticket/attachments" -Method Post -Form @{ file = $picture } -Headers @{ Origin = Get-Address } -WebSession $ana -SkipCertificateCheck
$attachment = "$ticket/attachments/$($attached.data.id)"
Test-Kept 'there is a ticket with its attachment'
$names = 'Zoila', "`u{C1}ngel", "Andr`u{E9}s", "`u{D1}and`u{FA}", 'Nora'
$roles = @((Send $ana Get /api/users/roles).data.id)
foreach ($name in $names) {
    $made = Send $ana Post /api/users @{ username = "user$([array]::IndexOf($names, $name))"; given_name = $name; first_surname = 'Test'; password = $own; roles = $roles }
    if (-not $made.ok) { throw "There is no account for $name" }
}
$people = (Send $ana Get /api/docs/itdesk.ticket/fields/assignee_id/accounts).data.name -replace ' Test$' | Where-Object { $_ -in $names }
CheckSame 'people go by the order of their names' "Andr`u{E9}s `u{C1}ngel Nora `u{D1}and`u{FA} Zoila" $people

Write-Output '--- Who can read what'
Check 'somebody else can read what is for everybody' (Read-AsGuest "$program\server\appsettings.json")
foreach ($file in $settings, "$data\data\osme-certificate.pfx", "$data\database\postgresql.conf", (Get-Item "$data\database\log\*.log")[0].FullName,
    (Get-ChildItem "$data\data" -Recurse -File | Where-Object Length -eq $picture.Length).FullName) {
    Check "but not $file" (-not (Read-AsGuest $file))
}

Write-Output '--- A new password from the Start menu'
$process = (Get-CimInstance Win32_Service -Filter "Name = 'OSME'").ProcessId
$shortcut = (Get-Item "$menu\OSME - *.lnk").FullName
Check 'Windows asks for an administrator' (Test-AsksForAdministrator "$program\osme-new-password.exe")
Check 'and without one the password is the same' (Send (New-Session) Post /api/session @{ username = 'system'; password = $own }).ok
Start-Process $shortcut
Save-Screen 'new-password-1' 'Create password'
Push-Button 'Create password'
Save-Screen 'new-password-2' 'Finish'
$renewed = Get-Shown
Push-Button 'Finish'
Check 'the one there was no longer works' (-not (Send (New-Session) Post /api/session @{ username = 'system'; password = $own }).ok)
Check 'system was signed out' ((Send $system Get /api/session).data.state -ne 'signed_in')
Check 'and nobody else' ((Send $ana Get /api/session).data.state -eq 'signed_in')
$system = New-Session
Check 'the new one works' (Send $system Post /api/session @{ username = 'system'; password = $renewed }).ok
Check 'only to change it' (Send $system Get /api/session).data.account.mustChangePassword
Check 'and it is changed' (Send $system Post /api/session/password @{ current_password = $renewed; password = $own }).ok
CheckSame 'OSME did not stop' $process (Get-CimInstance Win32_Service -Filter "Name = 'OSME'").ProcessId

Write-Output '--- The same version again: a missing file, and a certificate that was renewed'
$before = Get-InUse
Stop-Service OSME
Remove-Item "$data\data\osme-certificate.*", "$program\server\Osme.Core.dll"
Check 'nobody else can read the key of the database while it works' (-not (Test-GuestManages "type $settings >nul 2>nul" {
    Invoke-Setup $installer 'repair' }))
Check 'the missing file is back' (Test-Path "$program\server\Osme.Core.dll")
Check 'the certificate is another' ((Get-InUse) -ne $before)
CheckSame 'the new one is trusted and the old one is not' (Get-InUse) (Get-TrustedOfOsme)
CheckSame 'on the same port' 5081 (Get-Port)
Check 'without a copy, which is for updating' (-not (Get-ChildItem "$data\backup"))
Test-Kept 'with the same data'

Write-Output '--- Other versions'
$today = Get-Date -Format 'yyyy-MM-dd'
$older = New-Setup '0.0.1'
$newer = New-Setup "$version.1" -Extra 'only-in-this-one.txt'
$newest = New-Setup "$version.2"
$broken = New-Setup "$version.3"

$process = (Get-CimInstance Win32_Service -Filter "Name = 'OSME'").ProcessId
Invoke-Setup $older 'older' -Expected 1
Check 'an older one says it cannot' ((Get-Content -Raw "$tried\older.log") -match "already of OSME $version, which is newer")
CheckSame 'and changes nothing' $process (Get-CimInstance Win32_Service -Filter "Name = 'OSME'").ProcessId

Invoke-WithoutRoom $newer 'no-room'
Check 'without room for the copy, it says how much is missing' ((Get-Content -Raw "$tried\no-room.log") -match '\d+ MB')
CheckSame 'and nothing changes' $process (Get-CimInstance Win32_Service -Filter "Name = 'OSME'").ProcessId

$inUse = [IO.File]::Open("$data\data\in-use", 'Create', 'ReadWrite', 'None')
try { Invoke-Setup $newer 'no-copy' -Expected 7 } finally { $inUse.Close(); Remove-Item "$data\data\in-use" }
CheckSame 'when the copy fails, the version is the one there was' $version (Get-Content "$data\config\version")
Check 'and nothing is left of the copy' (-not (Get-ChildItem "$data\backup"))
Test-Kept 'and OSME works as it did'
Check 'and starts with the machine' (-not (Get-Service OSME, OSME-PostgreSQL | Where-Object StartType -ne 'Automatic'))

# As the Explorer does when an administrator opens the folder.
icacls.exe $data /grant 'osme-guest:(OI)(CI)R' /Q | Out-Null
Check 'somebody was let in by hand' (Read-AsGuest $settings)
Invoke-Setup $newer 'update'
Check 'updating leaves them out' (-not (Read-AsGuest $settings))
CheckSame 'a newer one is installed' "$version.1" (Get-Installed)
Check 'with its files' (Test-Path "$program\server\only-in-this-one.txt")
CheckSame 'there is a copy of the data' "$version-$today" (Get-ChildItem "$data\backup").Name
$copy = "$data\backup\$version-$today"
Check 'whole' ((Test-Path "$copy\database\PG_VERSION") -and (Test-Path "$copy\config\osme.json") -and (Test-Path "$copy\data\osme-certificate.pfx"))
Check 'that others cannot read' (-not (Read-AsGuest "$copy\config\osme.json") -and -not (Read-AsGuest "$copy\data\osme-certificate.pfx"))
CheckSame 'on the same port' 5081 (Get-Port)
Test-Kept 'with the same data'

# What was left of making the database, if it could not be deleted then; and a folder of somebody next to the copy.
Set-Content "$data\config\unfinished" ''
New-Item -ItemType Directory "$data\backup\my own" | Out-Null
# Both had fallen, and a file cannot be replaced: this one has to stay open, so nobody may close who has it.
Stop-Service OSME, OSME-PostgreSQL -Force
$open = [IO.File]::Open("$program\osme.ico", 'Open', 'Read', 'None')
try { Invoke-Setup $newest 'stopped-halfway' '/NOCLOSEAPPLICATIONS' -Expected 5 } finally { $open.Close() }
Check 'stopped halfway, both start with the machine as before' (-not (Get-Service OSME, OSME-PostgreSQL | Where-Object StartType -ne 'Automatic'))
Check 'a folder that is not a copy stays' (Test-Path "$data\backup\my own")
Remove-Item "$data\backup\my own"
# The program may be the new one by now, and have changed the data: this copy is the only good one.
Set-Content "$data\backup\$version.1-$today\the-good-one" ''
Invoke-Setup $newest 'update-again'
Check 'and opening it again does not replace the copy' (Test-Path "$data\backup\$version.1-$today\the-good-one")
CheckSame 'the second time there is one copy, the last one' "$version.1-$today" (Get-ChildItem "$data\backup").Name
Check 'and no files of the older one' (-not (Test-Path "$program\server\only-in-this-one.txt"))
Test-Kept 'with the same data'

Stop-Service OSME
# In IPv4 and IPv6: with only one of them taken, OSME would answer in the other.
$holder = [Net.Sockets.TcpListener]::Create(5081)
$holder.ExclusiveAddressUse = $true
$holder.Start()
Invoke-Setup $broken 'update-that-does-not-start' -Expected 1
$shown = Install-WithScreens $broken 'does-not-start' @('OK', 'I accept the agreement', 'Next', 'Next', 'Install', 'Finish')
Check 'when OSME does not start, the last screen says so and where the copy is' ($shown.Text -match 'OSME is not ready yet' -and $shown.Text.Contains("$data\backup\$version.2-$today"))
Check 'and so does the log' ((Get-Content -Raw "$tried\update-that-does-not-start.log").Contains("$data\backup\$version.2-$today"))
$holder.Stop()
# With Windows about to bring it back, as it does with a service that falls.
Invoke-Setup $broken 'repair-after-that'
Check 'and both start with the machine again' (-not (Get-Service OSME, OSME-PostgreSQL | Where-Object StartType -ne 'Automatic'))
CheckSame 'opening it again keeps that copy' "$version.2-$today" (Get-ChildItem "$data\backup").Name
Test-Kept 'and leaves it working'

Write-Output '--- Back to the version before, with the copy, as the guide says'
Set-Content "$data\data\made-after-updating.txt" 'x'
Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall-to-go-back'
New-Item -ItemType Directory C:\moved-away | Out-Null
Move-Item "$data\config", "$data\data", "$data\database" C:\moved-away
Check 'what was moved away is still closed to others' (-not (Read-AsGuest C:\moved-away\config\osme.json))
Copy-Item -Recurse "$data\backup\$version.2-$today\*" $data
Invoke-Setup $newest 'back'
CheckSame 'the version before is installed' "$version.2" (Get-Installed)
Check 'with the data of then' (-not (Test-Path "$data\data\made-after-updating.txt"))
Test-Kept 'and it works'
Invoke-Setup $broken 'update-after-going-back'
Test-Kept 'and can be updated again'

Write-Output '--- Uninstalling and installing again'
Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall'
Check 'no service is left' (-not (Get-Service OSME, OSME-PostgreSQL -ErrorAction Ignore))
Check 'nor the program' (-not (Test-Path "$program\server"))
Check 'nor anything in the Start menu' (-not (Get-ChildItem "$menu\OSME*"))
Check 'nor the port of its database' ((Get-KeptPorts) -notmatch '54320 +54320 +\*')
Check 'nor the rule of the network' (-not (Get-NetFirewallRule -DisplayName OSME -ErrorAction Ignore))
CheckSame 'nor the trust in its certificate' '' (Get-TrustedOfOsme)
CheckSame 'and only in its own' "$others" "$(Get-Trusted)"
Check 'the data is, and it says where' ((Test-Path "$data\database\PG_VERSION") -and (Get-Content -Raw "$tried\uninstall.log").Contains($data))
Check 'the other PostgreSQL is still running' ((Get-Service postgresql-x64-17).Status -eq 'Running')

Invoke-Setup $installer 'older-than-the-data' -Expected 1
Invoke-Setup $broken 'install-again' '/MERGETASKS=!network'
Check 'without the box, no rule' (-not (Get-NetFirewallRule -DisplayName OSME -ErrorAction Ignore))
Check 'system signs in with the password it had' (Send (New-Session) Post /api/session @{ username = 'system'; password = $own }).ok
Test-Kept 'with the same data'
# Windows is in English, and that is what it proposes.
$shown = Install-WithScreens $broken 'again' @('OK', 'I accept the agreement', 'Next', 'Next', 'Install', 'Finish')
Check 'the last screen shows no password, and says which accounts to use' (-not $shown.Password -and $shown.Text -match 'the accounts you already had')
# Only the first time: with a browser open, the next one gives it the address and ends.
Check 'and opens the browser' (Wait-Until { Get-CimInstance Win32_Process | Where-Object CommandLine -match (Get-Address) })
$taker.Stop()

Write-Output '--- The data put back from a backup, as the guide says'
Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall-before-the-backup'
Move-Item $data C:\my-backup
Copy-Item -Recurse C:\my-backup $data
Invoke-Setup $broken 'backup-put-back' -Expected 1
Check 'it is not used as it is, and it says not to delete it' ((Get-Content -Raw "$tried\backup-put-back.log") -match 'do not delete it')
Remove-Item -Recurse -Force $data
Invoke-Setup $broken 'install-for-the-backup'
Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall-for-the-backup'
Remove-Item -Recurse -Force "$data\config", "$data\data", "$data\database"
Copy-Item -Recurse C:\my-backup\config, C:\my-backup\data, C:\my-backup\database $data
Invoke-Setup $broken 'install-with-the-backup'
Test-Kept 'and done as it says, it has the data of the backup'

Write-Output '--- With its screens, and the data deleted by hand'
Remove-Osme
Invoke-AsGuest "mkdir $data" | Out-Null
# Not even if it seems to be of the administrators: it is not the one OSME made.
icacls.exe $data /setowner Administrators /Q | Out-Null
Invoke-Setup $installer 'folder-made-again' -Expected 1
Check 'a folder somebody else made again is not taken either' (-not (Test-Path $program))
Remove-Item -Recurse $data

# What an installation left halfway would leave of the port.
netsh.exe interface ipv4 add excludedportrange protocol=tcp startport=54320 numberofports=1 store=persistent | Out-Null
reg.exe add HKLM\SOFTWARE\OSME /v KeptPort /d 54320 /f | Out-Null

Start-Process $installer '/LANG=en'
Wait-Button 'I accept the agreement'
Invoke-Setup $installer 'second-at-once' -Expected 1
Check 'with one open, a second one does nothing' (-not (Test-Path $program))
Get-Process osme-setup* | Stop-Process -Force
Start-Sleep 2

Get-NetConnectionProfile | Set-NetConnectionProfile -NetworkCategory Public
# In a Windows in English, so the language is asked for.
$shown = Install-WithScreens $installer 'es' @('Acepto el acuerdo', 'Siguiente', 'Siguiente', 'Instalar', 'Finalizar') 'Copiar' '/LANG=es'
Check 'it says that others cannot get in from a public network' ($shown.Text -match 'Windows tiene esta red como p')
Check 'the port that was already kept is the one its database uses' ((Get-Content -Raw $settings) -match ';Port=54320;')
Check 'the password it showed works' (Send (New-Session) Post /api/session @{ username = 'system'; password = $shown.Password }).ok

$key = Get-Key
Remove-Osme
Get-NetConnectionProfile | Set-NetConnectionProfile -NetworkCategory Private
$shown = Install-WithScreens $installer 'en' @('OK', 'I accept the agreement', 'Next', 'Next', 'Install', 'Finish') 'Copy'
Check 'and says nothing of it from a private one' ($shown.Text -notmatch 'has this network as public')
Check 'the password it showed works' (Send (New-Session) Post /api/session @{ username = 'system'; password = $shown.Password }).ok
Check 'each installation has a key of its own for its database' ($key -and (Get-Key) -ne $key)

Write-Output '--- The temporary password is nowhere'
# None of the ones of this test, nor anything with their shape.
$shape = '\b[A-Za-z0-9]{5}(-[A-Za-z0-9]{5}){3}\b'
Check 'the shape is the right one' ($temporary -match "^$shape$" -and $renewed -match "^$shape$" -and $shown.Password -match "^$shape$")
$logged = Get-WinEvent -FilterHashtable @{ LogName = 'Application', 'System'; StartTime = $began } | Where-Object Message -match $shape
Check 'not in the log of Windows' (-not $logged)
Set-Content "$tried\control.log" $temporary
$written = @(Get-ChildItem $data, $tried, $env:TEMP -Recurse -File -Include *.log, *.json, *.txt, *.sql, *.conf, version -ErrorAction Ignore |
    Select-String -Pattern $shape -List).Path
Remove-Item "$tried\control.log"
CheckSame 'nor in a file, but for the one put there to try this' "$tried\control.log" $written
