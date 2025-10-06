Imports System.IO
Imports Newtonsoft.Json

Module ModGepek
    ' Ezt használd FormDashboard.Termek-ként!
    Public Function BetoltGepeket(jsonPath As String) As List(Of FormDashboard.Termek)
        If Not File.Exists(jsonPath) Then Return New List(Of FormDashboard.Termek)
        Try
            Dim json = File.ReadAllText(jsonPath)
            Return JsonConvert.DeserializeObject(Of List(Of FormDashboard.Termek))(json)
        Catch
            Return New List(Of FormDashboard.Termek)
        End Try
    End Function
End Module

