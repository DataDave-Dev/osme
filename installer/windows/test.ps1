# SPDX-License-Identifier: LGPL-3.0-or-later
# Tries the installer that build.ps1 left in artifacts/installer. It installs OSME for real:
# run it on a machine nobody needs, such as the one of GitHub.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-StrictMode -Version Latest

$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$out = "$repo\artifacts\installer"

Write-Output '--- The rules, with made-up machines'
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" /Qp "/O$out" "$PSScriptRoot\tests\checks.iss"
$result = "$out\checks.txt"
Remove-Item $result -ErrorAction Ignore
Start-Process "$out\osme-checks.exe" -ArgumentList '/VERYSILENT', "/RESULT=$result" -Wait
$found = Get-Content -Raw $result
if ($found -ne 'done') { throw "Rules that do not hold:`n$found" }
Write-Output 'every rule holds'

# --- Installing for real ---

$data = 'C:\ProgramData\OSME'
$settings = "$data\config\osme.json"
$program = 'C:\Program Files\OSME'
$installer = (Get-Item "$out\osme-setup-*-x64.exe").FullName
$began = Get-Date

function Check($What, $Holds) {
    if (-not $Holds) { throw "It does not hold: $What" }
    Write-Output "ok  $What"
}

function Invoke-Setup($File, $Name, [string[]] $More = @()) {
    $log = "$out\$Name.log"
    $run = Start-Process $File -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $More) -Wait -PassThru
    if ($run.ExitCode -ne 0) {
        Get-Content $log -Tail 40 | Write-Host
        throw "$Name ended with $($run.ExitCode)"
    }
}

function Send($Session, $Method, $Path, $Body) {
    $base = "https://localhost:$((Get-Content -Raw $settings | ConvertFrom-Json).Osme.Port)"
    $json = if ($Body) { $Body | ConvertTo-Json } else { $null }
    Invoke-RestMethod "$base$Path" -Method $Method -Body $json -ContentType 'application/json' -Headers @{ Origin = $base } `
        -WebSession $Session -SkipCertificateCheck -SkipHttpErrorCheck
}

# As somebody who can sign in to Windows and is not an administrator. The content does not come back: only whether it did.
function Read-AsGuest($Path) {
    Start-Process cmd.exe -ArgumentList '/c', "type `"$Path`"" -Credential $guest -WorkingDirectory C:\ -Wait `
        -RedirectStandardOutput "$out\guest.out" -RedirectStandardError "$out\guest.err"
    (Get-Item "$out\guest.out").Length -gt 0
}

Write-Output '--- Next to another PostgreSQL, and with the port 5080 taken'
Set-Service postgresql-x64-17 -StartupType Manual
Start-Service postgresql-x64-17
$taker = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Any, 5080)
$taker.Start()

Invoke-Setup $installer 'install'

Check 'both services run' (@(Get-Service OSME, OSME-PostgreSQL | Where-Object Status -eq 'Running').Count -eq 2)
$accounts = Get-CimInstance Win32_Service -Filter "Name like 'OSME%'"
Check 'each with an account of its own' (-not ($accounts | Where-Object { $_.StartName -ne "NT SERVICE\$($_.Name)" }))
Check 'and both start with the machine' (-not ($accounts | Where-Object StartMode -ne 'Auto'))
Check 'OSME took the next port' ((Get-Content -Raw $settings | ConvertFrom-Json).Osme.Port -eq 5081)
Check 'who had 5080 still has it' $taker.Server.IsBound
Check 'the other PostgreSQL is still running' ((Get-Service postgresql-x64-17).Status -eq 'Running')
Check 'the database only listens to this machine' (-not (Get-NetTCPConnection -LocalPort 54320 -State Listen | Where-Object LocalAddress -ne '127.0.0.1'))
Check 'nothing was left of making it' (-not (Get-ChildItem "$data\config" -Exclude osme.json))

$connection = (Get-Content -Raw $settings | ConvertFrom-Json).OSME_DB
$env:PGPASSWORD = $connection -replace '.*Password=', ''
$PSNativeCommandUseErrorActionPreference = $false
function Ask($User, $Database, $Query) { (& "$program\postgresql\bin\psql.exe" -X -h 127.0.0.1 -p 54320 -U $User -d $Database -Atc $Query 2>&1) -join "`n" }
Check 'the superuser of the database cannot get in' ((Ask 'postgres' 'postgres' 'select 1') -like '*no pg_hba.conf entry*')
Check 'nor OSME to the database of the superuser' ((Ask 'osme' 'postgres' 'select 1') -like '*no pg_hba.conf entry*')
Check 'OSME is not a superuser' ((Ask 'osme' 'osme' 'select rolsuper or rolcreatedb or rolcreaterole from pg_roles where rolname = current_user') -eq 'f')
$order = Ask 'osme' 'osme' "select string_agg(n, ' ' order by lower(n)) from (values ('Zoila'), (U&'\00C1ngel'), (U&'Andr\00E9s'), (U&'\00D1and\00FA'), ('Nora')) v(n)"
Check 'names go in their order' (($order -replace '[^\x20-\x7E]+', '?') -match '^Andr.*s .*ngel Nora .*and.* Zoila$')
$PSNativeCommandUseErrorActionPreference = $true
$env:PGPASSWORD = $null

Write-Output '--- Signing in'
$temporary = & "$program\server\Osme.Host.exe" --settings-file $settings --issue-system-password 2>$null
$own = "Installer-test-$(Get-Random)-Aa1"
$system = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
Check 'system signs in with a temporary password' (Send $system Post /api/session @{ username = 'system'; password = $temporary }).ok
Check 'and changes it' (Send $system Post /api/session/password @{ current_password = $temporary; password = $own }).ok
Check 'IT desk is there' ((Send $system Get /api/packages | ConvertTo-Json -Depth 5) -match 'itdesk')

Write-Output '--- Who can read what'
$secret = "Guest-$(Get-Random)-Aa1!"
New-LocalUser osme-guest -Password (ConvertTo-SecureString $secret -AsPlainText -Force) | Out-Null
Add-LocalGroupMember Users osme-guest
$guest = [pscredential]::new('osme-guest', (ConvertTo-SecureString $secret -AsPlainText -Force))
Check 'the guest can read what is for everybody' (Read-AsGuest "$program\server\appsettings.json")
foreach ($file in $settings, "$data\data\osme-certificate.pfx", "$data\database\postgresql.conf") {
    Check "but not $file" (-not (Read-AsGuest $file))
}

Write-Output '--- The temporary password is nowhere'
# Not the one of this installation, which only its last screen said: anything with its shape.
$shape = '\b[A-Za-z0-9]{5}(-[A-Za-z0-9]{5}){3}\b'
Check 'the shape is the right one' ($temporary -match "^$shape$")
$logged = Get-WinEvent -FilterHashtable @{ LogName = 'Application', 'System'; StartTime = $began } | Where-Object Message -match $shape
Check 'not in the log of Windows' (-not $logged)
$written = Get-ChildItem "$data\config", "$data\data", $out, $env:TEMP -Recurse -File -Include *.log, *.json, *.txt, *.sql, *.conf | Select-String -Pattern $shape -List
Check "not in a file: $($written.Path)" (-not $written)

Write-Output '--- Uninstalling and installing again'
Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall'
Check 'no service is left' (-not (Get-Service OSME, OSME-PostgreSQL -ErrorAction Ignore))
Check 'nor the program' (-not (Test-Path "$program\server"))
Check 'the data is' ((Test-Path "$data\database\PG_VERSION") -and (Test-Path $settings))
Check 'the other PostgreSQL is still running' ((Get-Service postgresql-x64-17).Status -eq 'Running')

Invoke-Setup $installer 'install-again'
$again = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
Check 'system signs in with the password it had' (Send $again Post /api/session @{ username = 'system'; password = $own }).ok
$taker.Stop()
