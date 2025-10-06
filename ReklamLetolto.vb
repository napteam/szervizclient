Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module ReklamLetolto

    Public ReadOnly reklJsonUrl As String = "https://www.nap-team.hu/szerviz-api/reklamok_lista.php"
    Private ReadOnly reklMediaBaseUrl As String = "https://www.nap-team.hu/szerviz-api/reklamok/"
    Private ReadOnly helyiMappa As String = Path.Combine(Application.StartupPath, "reklamok")

    ' ✅ Reklám JSON letöltése és mentése
    Public Async Function DownloadReklamAdatokAsync() As Task
        Try
            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("NapTeamClient/1.0")
                Dim jsonContent = Await client.GetStringAsync(reklJsonUrl)
                Dim jsonPath = Path.Combine(helyiMappa, "reklamok.json")

                If Not Directory.Exists(helyiMappa) Then Directory.CreateDirectory(helyiMappa)
                File.WriteAllText(jsonPath, jsonContent)

                Logger.Log("✅ reklám JSON letöltve: " & jsonPath)
                Await DownloadReklamMediaAsync(jsonContent)
            End Using
        Catch ex As Exception
            Logger.Log("❌ Hiba a reklámadatok letöltésekor: " & ex.Message)
        End Try
    End Function

    ' ✅ Reklám médiafájlok letöltése
    Public Async Function DownloadReklamMediaAsync(jsonContent As String) As Task
        Try
            Dim jArrayParsed = JArray.Parse(jsonContent)

            If Not Directory.Exists(helyiMappa) Then Directory.CreateDirectory(helyiMappa)

            Using client As New HttpClient()
                client.DefaultRequestHeaders.UserAgent.ParseAdd("NapTeamClient/1.0")

                For Each item In jArrayParsed
                    Dim fileName As String = item.ToString() ' Ez sima string
                    If String.IsNullOrWhiteSpace(fileName) Then Continue For

                    Dim localPath = Path.Combine(helyiMappa, fileName)
                    If File.Exists(localPath) Then Continue For

                    Try
                        Dim fullUrl = reklMediaBaseUrl & Uri.EscapeDataString(fileName)
                        Dim data = Await client.GetByteArrayAsync(fullUrl)
                        Await File.WriteAllBytesAsync(localPath, data)
                        Logger.Log("✅ Letöltve: " & fileName)
                    Catch ex2 As Exception
                        Logger.Log("❌ Letöltési hiba: " & fileName & " – " & ex2.Message)
                    End Try
                Next
            End Using
        Catch ex As Exception
            Logger.Log("❌ Hiba a médiafájlok feldolgozásakor: " & ex.Message)
        End Try
    End Function

    ' ✅ Reklám JSON és média betöltése + frissítés ellenőrzés
    Public Sub BetoltReklamJsonEsMedia()
        Try
            Dim url As String = reklJsonUrl
            Dim celFajl As String = Path.Combine(helyiMappa, "reklamok.json")

            Logger.Log("🔄 BetoltReklamJsonEsMedia indult: " & Now.ToString("yyyy.MM.dd. HH:mm:ss"))

            Dim kellLetolteni As Boolean = Not File.Exists(celFajl)

            If Not kellLetolteni Then
                Dim helyiDatum = File.GetLastWriteTimeUtc(celFajl)
                Dim req = WebRequest.Create(url)
                req.Method = "HEAD"
                req.Headers.Add("User-Agent", "NapTeamClient")

                Using resp = req.GetResponse()
                    Dim modDateString = resp.Headers("Last-Modified")
                    Dim szerverDatum As DateTime
                    If Not String.IsNullOrEmpty(modDateString) AndAlso DateTime.TryParse(modDateString, szerverDatum) Then
                        szerverDatum = szerverDatum.ToUniversalTime()
                        If szerverDatum > helyiDatum Then kellLetolteni = True
                    Else
                        Logger.Log("❌ Nem értelmezhető a szerver Last-Modified dátuma: " & If(modDateString, "null"))
                    End If
                End Using
            End If

            If kellLetolteni Then
                If Not Directory.Exists(helyiMappa) Then Directory.CreateDirectory(helyiMappa)
                Using kliens As New WebClient()
                    kliens.Headers(HttpRequestHeader.UserAgent) = "NapTeamClient"
                    kliens.DownloadFile(url, celFajl)
                    Logger.Log("✔ reklám JSON letöltve: " & celFajl)
                End Using
            End If

            If File.Exists(celFajl) Then
                Dim json = File.ReadAllText(celFajl)
                Dim tomb = JsonConvert.DeserializeObject(Of List(Of String))(json)

                Using kliens As New WebClient()
                    For Each nev In tomb
                        Dim helyiUtvonal = Path.Combine(helyiMappa, nev)
                        If Not File.Exists(helyiUtvonal) Then
                            Dim fullUrl = reklMediaBaseUrl & Uri.EscapeDataString(nev)
                            Try
                                kliens.DownloadFile(fullUrl, helyiUtvonal)
                                Logger.Log("✔ Letöltve: " & nev)
                            Catch ex As Exception
                                Logger.Log("❌ Hiba (" & nev & "): " & ex.Message)
                            End Try
                        End If
                    Next
                End Using
            End If

            Logger.Log("✅ BetoltReklamJsonEsMedia BEFEJEZŐDÖTT: " & Now.ToString("yyyy.MM.dd. HH:mm:ss"))
        Catch ex As Exception
            Logger.Log("❌ BetoltReklamJsonEsMedia hiba: " & ex.Message)
        End Try
    End Sub

End Module

