Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Text
Imports Newtonsoft.Json

Public Module GepekLetolto

    Public Async Function DownloadgepAdatokAsync() As Task
        Try
            Dim jsonUrl As String = "https://webshop.nap-team.hu/gepek-export.json"
            Dim targetFolder As String = Application.StartupPath
            Dim imageFolder As String = Path.Combine(targetFolder, "reklam_kepek")
            Dim jsonPath As String = Path.Combine(targetFolder, "gepek-export.json")

            ' 🔧 Létrehozás, ha nem létezik
            If Not Directory.Exists(imageFolder) Then
                Directory.CreateDirectory(imageFolder)
            End If

            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("NapTeamClient/1.0")
                Dim jsonText As String = Await client.GetStringAsync(jsonUrl)
                File.WriteAllText(jsonPath, jsonText, Encoding.UTF8)

                ' ⬇️ Deszerializálás a FormDashboard.Termek típusra
                Dim termekek = JsonConvert.DeserializeObject(Of List(Of FormDashboard.Termek))(jsonText)

                For Each t In termekek
                    If String.IsNullOrWhiteSpace(t.kep) Then Continue For

                    Dim imageName = Path.GetFileName(t.kep)
                    Dim imagePath = Path.Combine(imageFolder, imageName)

                    If Not File.Exists(imagePath) Then
                        Try
                            Dim imgBytes = Await client.GetByteArrayAsync(t.kep)
                            File.WriteAllBytes(imagePath, imgBytes)
                            Logger.Log("✅ Gép kép letöltve: " & imageName)
                        Catch ex As Exception
                            File.AppendAllText("reklam_hibak.log", $"❌ Nem sikerült letölteni: {t.kep} - {ex.Message}{vbCrLf}")
                        End Try
                    End If
                Next
            End Using

        Catch ex As Exception
            File.AppendAllText("reklam_hibak.log", $"❌ Letöltési hiba: {ex.Message}{vbCrLf}")
        End Try
    End Function

    Public Class Termek
        Public Property nev As String
        Public Property link As String
        Public Property rovid_leiras As String
        Public Property ar As String
        Public Property kep As String
        ' Kiegészítés:
        Public Property cpu As String
        Public Property ram As String
        Public Property ssd As String
        Public Property vga As String
        Public Property kijelzo As String
    End Class

End Module

