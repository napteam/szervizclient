Imports System.IO

Module ModReklamok
    Public Function BetoltReklamKepeket(reklamDir As String) As List(Of String)
        If Not Directory.Exists(reklamDir) Then Return New List(Of String)
        Dim ext = {".jpg", ".jpeg", ".png", ".bmp"}
        Return Directory.GetFiles(reklamDir).Where(Function(f) ext.Contains(Path.GetExtension(f).ToLower())).ToList()
    End Function
End Module

