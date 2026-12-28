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
