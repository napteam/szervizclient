Public Class FormFrissitesKesz
    Private Sub FormFrissitesKesz_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.Text = "Frissítés befejeződött"
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.Size = New Size(420, 240)
        Me.BackColor = Color.White

        Dim lbl As New Label With {
            .Text = "✅ A frissítés sikeresen megtörtént!" & vbCrLf & vbCrLf &
                    "A program legújabb verziója elindult." & vbCrLf &
                    "Köszönjük, hogy a NAP-TEAM ügyfélprogramot használja.",
            .AutoSize = False,
            .TextAlign = ContentAlignment.MiddleCenter,
            .Font = New Font("Segoe UI", 11, FontStyle.Regular),
            .Size = New Size(380, 120),
            .Location = New Point(20, 20)
        }
        Me.Controls.Add(lbl)

        Dim btnOk As New Button With {
            .Text = "Rendben",
            .Size = New Size(100, 35),
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .BackColor = Color.LightSteelBlue,
            .Location = New Point((Me.ClientSize.Width - 100) \ 2, 150)
        }
        AddHandler btnOk.Click, Sub() Me.Close()
        Me.Controls.Add(btnOk)
    End Sub
End Class
