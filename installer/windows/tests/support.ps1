# SPDX-License-Identifier: LGPL-3.0-or-later
# What test.ps1 needs to install OSME, talk to it, be somebody else, and press the buttons of its screens.

function Check($What, $Holds) {
    if (-not $Holds) { throw "It does not hold: $What" }
    Write-Output "ok  $What"
}

function CheckSame($What, $Expected, $Found) {
    if ("$Expected" -ne "$Found") { throw "It does not hold: $What. Expected '$Expected', found '$Found'" }
    Write-Output "ok  $What"
}

function Wait-Until([scriptblock] $Holds, $Seconds = 60) {
    foreach ($second in 1..$Seconds) {
        if (& $Holds) { return $true }
        Start-Sleep 1
    }
    $false
}

# --- The installer ---

function Invoke-Setup($File, $Name, [string[]] $More = @(), $Expected = 0) {
    $log = "$tried\$Name.log"
    $run = Start-Process $File -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $More) -Wait -PassThru
    if ($run.ExitCode -ne $Expected) {
        Get-Content $log -Tail 40 | Write-Host
        throw "$Name ended with $($run.ExitCode), and not with $Expected"
    }
}

function Invoke-WithoutRoom($File, $Name) {
    fsutil.exe file createnew C:\filler ([int64](Get-PSDrive C).Free - 1GB) | Out-Null
    try { Invoke-Setup $File $Name -Expected 1 } finally { Remove-Item C:\filler }
}

# The same program as another version, to try updating.
function New-Setup($Version, $Extra) {
    if ($Extra) { Set-Content "$out\files\server\$Extra" 'x' }
    & $iscc /Qp "/DVersion=$Version" "/DFiles=$out\files" '/DCompression=none' "/O$out\other-versions" "$PSScriptRoot\..\osme.iss" | Out-Null
    if ($Extra) { Remove-Item "$out\files\server\$Extra" }
    "$out\other-versions\osme-setup-$Version-x64.exe"
}

function Get-Installed {
    (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4D00ECA9-FF8E-4E97-852A-828D3C39B2EE}_is1').DisplayVersion
}

function Remove-Osme {
    Invoke-Setup (Get-Item "$program\unins*.exe").FullName 'uninstall-to-start-over'
    Remove-Item -Recurse -Force $data
}

# --- OSME ---

function Get-Port { (Get-Content -Raw $settings | ConvertFrom-Json).Osme.Port }
function Get-Key { (Get-Content -Raw $settings | ConvertFrom-Json).OSME_DB -replace '.*Password=', '' }
function Get-Address { "https://localhost:$(Get-Port)" }
function New-Session { [Microsoft.PowerShell.Commands.WebRequestSession]::new() }

function Send($Session, $Method, $Path, $Body) {
    $json = if ($Body) { $Body | ConvertTo-Json } else { $null }
    Invoke-RestMethod "$(Get-Address)$Path" -Method $Method -Body $json -ContentType 'application/json' -Headers @{ Origin = Get-Address } `
        -WebSession $Session -SkipCertificateCheck -SkipHttpErrorCheck
}

function Test-Answers { try { (Send (New-Session) Get /api/session).ok } catch { $false } }
function Get-KeptPorts { (netsh.exe interface ipv4 show excludedportrange protocol=tcp) -join "`n" }

# That the ticket and the attachment of the test are there, for the account of the test.
function Test-Kept($What) {
    $session = New-Session
    $entered = (Send $session Post /api/session @{ username = 'ana'; password = $own }).ok
    $title = (Send $session Get $ticket).data.title
    Invoke-WebRequest "$(Get-Address)$attachment" -WebSession $session -SkipCertificateCheck -OutFile "$tried\attachment"
    $isSame = (Get-FileHash "$tried\attachment").Hash -eq (Get-FileHash $picture).Hash
    Check $What ($entered -and $title -eq 'Kept through everything' -and $isSame)
}

# The certificates this machine trusts with its own name, which is the one of OSME too.
function Get-Trusted { Get-ChildItem Cert:\LocalMachine\Root | Where-Object Subject -eq "CN=$env:COMPUTERNAME" | ForEach-Object Thumbprint }
function Get-TrustedOfOsme { Get-Trusted | Where-Object { $_ -notin $others } }
function Get-InUse { [Security.Cryptography.X509Certificates.X509CertificateLoader]::LoadPkcs12FromFile("$data\data\osme-certificate.pfx", $null).Thumbprint }

# --- Somebody who can sign in to Windows and is not an administrator ---

$secret = ConvertTo-SecureString "Guest-$(Get-Random)-Aa1!" -AsPlainText -Force
if (Get-LocalUser osme-guest -ErrorAction Ignore) { Remove-LocalUser osme-guest }
New-LocalUser osme-guest -Password $secret | Out-Null
Add-LocalGroupMember Users osme-guest
$guest = [pscredential]::new('osme-guest', $secret)

# Gives what it said, errors included. It takes this environment, whose temporary folder is not theirs;
# and nobody will answer if a window is left waiting, so it has a minute.
function Invoke-AsGuest($Command) {
    $run = Start-Process cmd.exe -ArgumentList "/c set TEMP=C:\Users\Public&& set TMP=C:\Users\Public&& $Command" -Credential $guest -WorkingDirectory C:\ -PassThru `
        -RedirectStandardOutput "$tried\guest.out" -RedirectStandardError "$tried\guest.err"
    if (-not $run.WaitForExit(60000)) {
        Write-Host "Left waiting: $Command"
        taskkill.exe /T /F /PID $run.Id | Out-Null
        $run.WaitForExit()
    }
    "$(Get-Content -Raw "$tried\guest.out")$(Get-Content -Raw "$tried\guest.err")"
    Remove-Item "$tried\guest.out", "$tried\guest.err"
}

# Whether Windows asks for an administrator to open it. Nobody answers: it is closed, as saying no.
function Test-AsksForAdministrator($Path) {
    $how = [Diagnostics.ProcessStartInfo]::new($Path, '/VERYSILENT /SUPPRESSMSGBOXES')
    $how.UseShellExecute = $false
    $how.WorkingDirectory = 'C:\'
    $how.UserName = $guest.UserName
    $how.Password = $guest.Password
    $how.Environment['TEMP'] = $how.Environment['TMP'] = 'C:\Users\Public'
    $run = [Diagnostics.Process]::Start($how)
    $asks = Wait-Until { Get-Process consent -ErrorAction Ignore } 30
    if ($asks) { Stop-Process -Name consent -Force }
    if (-not $run.WaitForExit(30000)) { taskkill.exe /T /F /PID $run.Id | Out-Null }
    $asks
}

function Read-AsGuest($Path) {
    if (-not (Test-Path $Path)) { throw "There is no $Path" }
    (Invoke-AsGuest "type `"$Path`" >nul && echo it was read") -match 'it was read'
}

# Has them try something over and over while something else is done, and gives whether they ever could.
function Test-GuestManages($Command, [scriptblock] $Meanwhile) {
    Set-Content C:\Users\Public\try.cmd "@echo off`r`necho yes> C:\Users\Public\trying`r`n:again`r`nif exist C:\Users\Public\enough exit`r`n$Command`r`nif errorlevel 1 goto again`r`necho yes> C:\Users\Public\managed"
    $run = Start-Process cmd.exe -ArgumentList '/c C:\Users\Public\try.cmd' -Credential $guest -WorkingDirectory C:\ -PassThru
    try {
        if (-not (Wait-Until { Test-Path C:\Users\Public\trying })) { throw 'The guest did not get to try' }
        & $Meanwhile | Out-Null
    } finally {
        Set-Content C:\Users\Public\enough ''
        if (-not $run.WaitForExit(30000)) { taskkill.exe /T /F /PID $run.Id | Out-Null }
        $managed = Test-Path C:\Users\Public\managed
        Remove-Item C:\Users\Public\try.cmd, C:\Users\Public\trying, C:\Users\Public\enough, C:\Users\Public\managed -ErrorAction Ignore
    }
    $managed
}

# --- The screens ---

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public sealed record Control(IntPtr Handle, string Kind, string Text, bool IsEnabled);

public struct Edges { public int Left, Top, Right, Bottom; }

public static class Screens
{
    delegate bool Each(IntPtr window, IntPtr extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr extra);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Each each, IntPtr extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Edges edges);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr canvas, uint how);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr a, IntPtr b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr size, StringBuilder text);

    static Control Look(IntPtr window)
    {
        var kind = new StringBuilder(256);
        GetClassName(window, kind, 256);
        var text = new StringBuilder(4096);
        SendMessage(window, 0x000D /* WM_GETTEXT */, 4096, text);
        return new Control(window, kind.ToString(), text.ToString().Replace("&", ""), IsWindowEnabled(window));
    }

    /// <summary>The windows Inno Setup has open.</summary>
    public static List<IntPtr> Wizards()
    {
        var found = new List<IntPtr>();
        EnumWindows((window, _) =>
        {
            var kind = new StringBuilder(256);
            GetClassName(window, kind, 256);
            if (kind.ToString() is "TWizardForm" or "TSelectLanguageForm" && IsWindowVisible(window)) found.Add(window);
            return true;
        }, 0);
        return found;
    }

    /// <summary>What can be seen in them.</summary>
    public static List<Control> Shown()
    {
        var found = new List<Control>();
        foreach (var window in Wizards())
            EnumChildWindows(window, (child, _) => { if (IsWindowVisible(child)) found.Add(Look(child)); return true; }, 0);
        return found;
    }

    /// <summary>What Windows tells the window of a button when somebody presses it.</summary>
    public static void Push(IntPtr button) => PostMessage(GetParent(button), 0x0111 /* WM_COMMAND */, 0, button);
}
'@

function Wait-Button($Text) {
    if (-not (Wait-Until { [Screens]::Shown() | Where-Object { $_.Text -eq $Text -and $_.IsEnabled } } 180)) {
        Save-Screen 'failed'
        throw "There is no button '$Text'. There is: $([Screens]::Shown() | Where-Object Text | ForEach-Object { "[$($_.Kind)] $($_.Text)" })"
    }
}

function Push-Button($Text) {
    Wait-Button $Text
    [Screens]::Push(([Screens]::Shown() | Where-Object { $_.Text -eq $Text -and $_.IsEnabled })[0].Handle)
    Start-Sleep 1
}

function Save-Screen($Name, $Button) {
    if ($Button) { Wait-Button $Button }
    Start-Sleep 1
    # The window draws itself, so it does not matter whether there is a desktop to look at.
    foreach ($window in [Screens]::Wizards()) {
        $edges = [Edges]::new()
        [Screens]::GetWindowRect($window, [ref] $edges) | Out-Null
        $image = [System.Drawing.Bitmap]::new($edges.Right - $edges.Left, $edges.Bottom - $edges.Top)
        $canvas = [System.Drawing.Graphics]::FromImage($image)
        $handle = $canvas.GetHdc()
        [Screens]::PrintWindow($window, $handle, 2) | Out-Null # 2: PW_RENDERFULLCONTENT
        $canvas.ReleaseHdc($handle)
        $image.Save("$tried\$Name.png")
    }
}

# The password on the screen, if there is one.
function Get-Shown { [Screens]::Shown() | Where-Object Kind -eq 'TNewEdit' | Select-Object -First 1 -ExpandProperty Text }

# As a person would: page by page, with a picture of each.
function Install-WithScreens($File, $Name, $Buttons, $CopyButton, [string[]] $More = @()) {
    Start-Process $File -ArgumentList (@("/LOG=`"$tried\screens-$Name.log`"") + $More)
    $page = 0
    foreach ($button in $Buttons) {
        $page++
        Save-Screen "$Name-$page" $button
        if ($button -eq $Buttons[-1]) {
            $shown = [pscustomobject]@{ Password = Get-Shown; Text = ([Screens]::Shown().Text) -join "`n" }
        }
        if ($button -eq $Buttons[-1] -and $CopyButton) {
            Set-Clipboard 'something else'
            Push-Button $CopyButton
            if ((Get-Clipboard) -ne $shown.Password) { throw 'The button does not copy the password' }
        }
        Push-Button $button
    }
    # While it closes, another one would not open.
    if (-not (Wait-Until { -not (Get-Process osme-setup* -ErrorAction Ignore) })) { throw "$Name did not close" }
    $shown
}
