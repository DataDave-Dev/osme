# SPDX-License-Identifier: LGPL-3.0-or-later
# Builds the Windows installer of OSME, from the code to the .exe:
#
#   pwsh installer/windows/build.ps1
#
# On 64-bit Windows, with the .NET SDK, Node with pnpm, Inno Setup 6, and Visual Studio or its
# Build Tools with C++, which is where the Visual C++ libraries PostgreSQL needs come from.
param(
    # The PostgreSQL that goes inside, from the site postgresql.org links to. Its fingerprint is
    # written here: a file that is not exactly that one stops the build (change 0-5-1, decision 16).
    [string] $PostgresVersion = '18.7-2',
    [string] $PostgresSha256 = '74F3740A2E7844118857F297C2067D226F8F2B0652DE96022CE54BB27CD60A79'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-StrictMode -Version Latest

$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$out = "$repo\artifacts\installer"
$files = "$out\files"
$version = ([xml](Get-Content -Raw "$repo\Directory.Build.props")).SelectSingleNode('//Version').InnerText

# Nothing of an earlier build stays: neither its files nor an installer that could pass for this one.
if (Test-Path $files) { Remove-Item -Recurse -Force $files }
New-Item -ItemType Directory -Force $files | Out-Null
Remove-Item "$out\osme-setup-*.exe"

Write-Output "--- PostgreSQL $PostgresVersion"
$zip = "$out\postgresql-$PostgresVersion.zip"
if (-not (Test-Path $zip)) {
    curl.exe --fail --silent --show-error --location --output $zip "https://get.enterprisedb.com/postgresql/postgresql-$PostgresVersion-windows-x64-binaries.zip"
}
$found = (Get-FileHash -Algorithm SHA256 $zip).Hash
if ($found -ne $PostgresSha256) {
    Remove-Item $zip
    throw "The PostgreSQL that was downloaded is not the expected one. SHA-256 expected: $PostgresSha256; found: $found."
}
# Only what the server needs; the rest of the file is pgAdmin, documentation and headers.
tar.exe -xf $zip -C $files pgsql/bin pgsql/lib pgsql/share
Rename-Item "$files\pgsql" postgresql
Remove-Item "$files\postgresql\bin\*" -Include 'stackbuilder.exe', 'wx*.dll'

# Next to PostgreSQL, which looks for them there first: a Windows just installed may not have them.
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$libraries = Get-ChildItem "$(& $vswhere -latest -products * -property installationPath)\VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT" -Directory |
    Sort-Object { [version](Get-Item "$_\vcruntime140.dll").VersionInfo.ProductVersion } | Select-Object -Last 1
foreach ($library in 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll') {
    Copy-Item "$libraries\$library" "$files\postgresql\bin"
}

Write-Output '--- Interface'
pnpm --dir "$repo\src\web" install --frozen-lockfile
pnpm --dir "$repo\src\web" build

Write-Output '--- Server and packages'
dotnet publish "$repo\src\Host" --configuration Release --runtime win-x64 --self-contained --output "$files\server"
Remove-Item "$files\server\appsettings.Development.json"
dotnet build "$repo\src\Modules\ItDesk" --configuration Release
# By name: the folder may also hold packages somebody is trying out.
New-Item -ItemType Directory "$files\packages" | Out-Null
Copy-Item -Recurse "$repo\artifacts\packages\Osme.Modules.ItDesk" "$files\packages\Osme.Modules.ItDesk"

Write-Output '--- Installer'
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
# What the Start menu opens for a new password goes inside, next to the program.
& $iscc /Qp "/DVersion=$version" "/O$files" "$PSScriptRoot\new-password.iss"
& $iscc /Qp "/DVersion=$version" "/DFiles=$files" "/O$out" "$PSScriptRoot\osme.iss"

$installer = Get-Item "$out\osme-setup-$version-x64.exe"
Write-Output ('{0}: {1:N1} MB, SHA-256 {2}' -f $installer.Name, ($installer.Length / 1MB), (Get-FileHash -Algorithm SHA256 $installer).Hash)
