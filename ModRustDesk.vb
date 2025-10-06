Imports System.Diagnostics
Imports System.IO
Imports System.Windows.Forms

Public Module ModRustDesk

    ''' <summary>
    ''' Elindítja a RustDesk programot, és hiba esetén figyelmeztet.
    ''' </summary>
    Public Sub InditsRustDesk()
        Try
            Dim exePath As String = Path.Combine(Application.StartupPath, "rustdesk", "rustdesk.exe")
            If Not File.Exists(exePath) Then
                MessageBox.Show("A RustDesk nem található ezen az elérési úton:" & vbCrLf & exePath,
                            "Fájl nem található", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            Process.Start(exePath)
        Catch ex As Exception
            MessageBox.Show("Nem sikerült elindítani a RustDesk-et:" & vbCrLf & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Module

