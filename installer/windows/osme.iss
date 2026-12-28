; SPDX-License-Identifier: LGPL-3.0-or-later
; The Windows installer of OSME (decision 0046). It is built by build.ps1, which gathers what goes
; inside and says where it is (Files) and which version it is (Version).

[Setup]
; What tells Windows that a newer installer is of the same program. It never changes.
AppId={{4D00ECA9-FF8E-4E97-852A-828D3C39B2EE}
AppName=OSME
AppVersion={#Version}
AppVerName=OSME {#Version}
VersionInfoVersion={#Version}
OutputBaseFilename=osme-setup-{#Version}-x64
LicenseFile=..\..\LICENSE

; The program goes where Windows keeps programs, and the data apart, in ProgramData.
DefaultDirName={autopf}\OSME
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin

; Intel or AMD, 64 bits. Not "x64compatible", which would also let ARM in.
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os

ShowLanguageDialog=yes
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: en; MessagesFile: "compiler:Default.isl"
Name: es; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
