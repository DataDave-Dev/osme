// SPDX-License-Identifier: LGPL-3.0-or-later
// The user and the temporary password of the system account, with a button to copy it. The last
// screen of the installer shows it, and so does the access of the Start menu that makes a new one.

var
  PasswordBox: TNewEdit;

procedure CopyPassword(Sender: TObject);
begin
  PasswordBox.SelectAll;
  SendMessage(PasswordBox.Handle, $0301 { WM_COPY }, 0, 0);
end;

// Gives where it ends, for what goes below.
function ShowPassword(Page: TWinControl; Left, Top, Width: Integer; Password: String): Integer;
var
  Text: TNewStaticText;
  Button: TNewButton;
begin
  Text := TNewStaticText.Create(Page);
  Text.Parent := Page;
  Text.AutoSize := False;
  Text.WordWrap := True;
  Text.SetBounds(Left, Top, Width, 0);
  Text.Caption := CustomMessage('PasswordIs');
  Text.AdjustHeight;

  Button := TNewButton.Create(Page);
  Button.Parent := Page;
  Button.Caption := CustomMessage('CopyPassword');
  Button.OnClick := @CopyPassword;

  PasswordBox := TNewEdit.Create(Page);
  PasswordBox.Parent := Page;
  PasswordBox.ReadOnly := True;
  PasswordBox.Font.Name := 'Consolas';
  PasswordBox.Font.Size := 12;
  PasswordBox.Text := Password;
  PasswordBox.SetBounds(Left, Text.Top + Text.Height + ScaleY(6), ScaleX(230), PasswordBox.Height);

  Button.SetBounds(PasswordBox.Left + PasswordBox.Width + ScaleX(8), PasswordBox.Top, ScaleX(75), PasswordBox.Height);
  Result := PasswordBox.Top + PasswordBox.Height;
end;
