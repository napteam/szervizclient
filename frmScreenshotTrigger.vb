' Az úszó gombos mini form, külön modulban vagy a fő formod alatt:
Public Class frmScreenshotTrigger
    Inherits Form
    Public Event TriggerScreenshot As EventHandler

    Public Sub New()
        Me.FormBorderStyle = FormBorderStyle.None
        Me.Width = 54 : Me.Height = 54
        Me.TopMost = True
        Me.StartPosition = FormStartPosition.Manual
        Me.BackColor = Color.Yellow
        Me.ShowInTaskbar = False
        Me.Opacity = 0.9

        Dim btnShot As New Button With {
            .Text = "📸",
            .Font = New Font("Segoe UI Emoji", 20, FontStyle.Bold),
            .Dock = DockStyle.Fill,
            .BackColor = Color.White,
            .FlatStyle = FlatStyle.Flat
        }
        btnShot.FlatAppearance.BorderSize = 1
        Me.Controls.Add(btnShot)
        AddHandler btnShot.Click, Sub() RaiseEvent TriggerScreenshot(Me, EventArgs.Empty)
    End Sub
End Class

