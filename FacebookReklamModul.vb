Imports System.IO
Imports System.Net.Http
Imports System.Threading.Tasks
Imports Newtonsoft.Json.Linq

Public Module FacebookReklamModul
    Private ReadOnly FacebookJsonUrl As String = "https://www.nap-team.hu/szerviz-api/facebook_posts.json"
    Private ReadOnly LocalJsonPath As String = Path.Combine(Application.StartupPath, "facebook_posts.json")

    ' Mindig letölti és elmenti a fájlt, majd feldolgozza
    Public Async Function LetoltEsBetoltFacebookPosztokatAsync() As Task(Of JArray)
        Try
            Logger.Log($"▶ Facebook posztok lekérdezése indul: {FacebookJsonUrl}")
            Using client As New HttpClient()
                client.Timeout = TimeSpan.FromSeconds(10)
                Dim json = Await client.GetStringAsync(FacebookJsonUrl)
                ' Fájlba mentés
                File.WriteAllText(LocalJsonPath, json, System.Text.Encoding.UTF8)
                Logger.Log($"✅ Facebook posztok elmentve: {LocalJsonPath}")
            End Using
        Catch ex As Exception
            Logger.Log($"❌ Facebook poszt letöltési hiba: {ex.Message}")
        End Try

        ' Próbáljuk meg beolvasni a fájlból!
        Try
            If File.Exists(LocalJsonPath) Then
                Dim jsonText = File.ReadAllText(LocalJsonPath, System.Text.Encoding.UTF8)
                Dim jObj = JObject.Parse(jsonText)
                Logger.Log($"✅ Facebook JSON beolvasva a fájlból, posztok száma: {jObj("data")?.Count}")
                Return jObj("data")
            Else
                Logger.Log("❌ Facebook JSON fájl nem található indításkor!")
            End If
        Catch ex As Exception
            Logger.Log($"❌ Facebook JSON feldolgozás hiba: {ex.Message}")
        End Try

        Return New JArray()
    End Function
End Module







