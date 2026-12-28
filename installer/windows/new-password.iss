; SPDX-License-Identifier: LGPL-3.0-or-later
; What the Start menu opens to get a new temporary password for the system account (change 0-5-1,
; decision 5). It installs nothing: it is made with Inno Setup to ask Windows for an administrator,
; and to share the steps and the look of the installer.

[Setup]
AppName=OSME
AppVersion={#Version}
AppVerName=OSME
AppPublisher=OSME
VersionInfoVersion={#Version}
VersionInfoDescription=OSME
OutputBaseFilename=osme-new-password
SetupIconFile=..\..\brand\osme\osme.ico
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=admin
ShowLanguageDialog=no
WizardStyle=modern

[Languages]
Name: en; MessagesFile: "compiler:Default.isl,new-password.en.isl"
Name: es; MessagesFile: "compiler:Languages\Spanish.isl,new-password.es.isl"

[Code]
#include "checks.iss"
#include "steps.iss"
#include "password-panel.iss"

var
  Password, Problem: String;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then exit;
  try
    // It is installed next to the program.
    Password := NewSystemPassword(ExtractFileDir(ExpandConstant('{srcexe}')));
  except
    Problem := GetExceptionMessage;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Body: TNewStaticText;
begin
  if CurPageID <> wpFinished then exit;
  Body := WizardForm.FinishedLabel;
  Body.Caption := '';
  if Problem = '' then
    ShowPassword(Body.Parent, Body.Left, Body.Top, Body.Width, Password)
  else
  begin
    Body.Caption := FmtMessage(CustomMessage('NotMade'), [Problem]);
    Body.AdjustHeight;
  end;
end;

// It asks nothing on the way out: until its button is pressed nothing has changed.
procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  Confirm := False;
end;

function GetCustomSetupExitCode: Integer;
begin
  if Problem = '' then Result := 0 else Result := 1;
end;
