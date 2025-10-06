' Új modul:
Public Module HibaBejelento
    Public Sub KulddKritikusHibat(hibaSzoveg As String)
        Try
            ModDiagnosztika.MentsKritikusHibakatSzerverre(
                New List(Of String) From {hibaSzoveg},
                ModDiagnosztika.TryGetMacAddress()
            )
        Catch ex As Exception
            ' Nehogy egy hiba jelentés miatt is leálljon a program
        End Try
    End Sub
End Module

