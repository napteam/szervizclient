
Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Text
Imports System.Threading.Tasks
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports System.Linq
Public Module HttpService


    Private ReadOnly client As New HttpClient() With {
        .Timeout = TimeSpan.FromSeconds(10)
    }

    Friend apiUrl As String = "https://www.nap-team.hu/szerviz-api/"
    ' Pingelés

    Public Async Function SendPingAsync(gepAzonosito As String) As Task(Of Boolean)
        Try
            Dim token As String = "SzuPeRTitK0s123!"
            Dim url As String = $"{apiUrl}ping.php?gep_azonosito={gepAzonosito}&token={token}"

            client.DefaultRequestHeaders.UserAgent.Clear()
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NapTeamClient/1.0")

            Dim response As HttpResponseMessage = Await client.GetAsync(url)
            Dim result As String = Await response.Content.ReadAsStringAsync()

            Logger.Log($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - Lekért azonosító: {gepAzonosito}")
            Logger.Log($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - Szerver válasz: {result}")

            Return response.IsSuccessStatusCode AndAlso result.Trim().ToLower() = "ok"
        Catch ex As Exception
            Logger.Log($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - Hiba: {ex.Message}")
            Return False
        End Try
    End Function

    ' ✅ Üzenetek lekérdezése (Async)
    Public Async Function LekerdezUzenetek(clientId As String) As Task(Of List(Of Uzenet))
        Dim uzenetek As New List(Of Uzenet)()
        Try
            Dim url As String = $"{apiUrl}getmessages.php"
            Dim payload = New Dictionary(Of String, String) From {
            {"token", "SzuPeRTitK0s123!"},
            {"gep_azonosito", clientId}
        }
            Dim json = JsonConvert.SerializeObject(payload)
            Dim content = New StringContent(json, Encoding.UTF8, "application/json")
            Dim response = Await client.PostAsync(url, content)

            If response.IsSuccessStatusCode Then
                Dim jsonResponse As String = Await response.Content.ReadAsStringAsync()
                Try
                    Dim token = Newtonsoft.Json.Linq.JToken.Parse(jsonResponse)
                    If token.Type = Newtonsoft.Json.Linq.JTokenType.Array Then
                        uzenetek = JsonConvert.DeserializeObject(Of List(Of Uzenet))(jsonResponse)
                        If uzenetek Is Nothing Then
                            Logger.Log("❌ Deszerializált lista Nothing, JSON: " & jsonResponse)
                            Return New List(Of Uzenet)()
                        End If
                        Logger.Log($"📩 {uzenetek.Count} üzenet lekérve.")
                        If uzenetek.Count > 0 Then
                            Dim preview = JsonConvert.SerializeObject(uzenetek.Take(1))
                            Logger.Log($"📝 Első üzenet: {preview}")
                        End If
                    Else
                        Logger.Log("❌ Váratlan JSON formátum, nem tömb: " & jsonResponse)
                    End If
                Catch jsonEx As Exception
                    Logger.Log("❌ JSON feldolgozási hiba: " & jsonEx.Message & vbCrLf & jsonResponse)
                End Try
            Else
                Logger.Log("❌ Hiba HTTP lekérdezésnél: " & response.StatusCode)
            End If
        Catch ex As Exception
            Logger.Log("❌ Hiba az üzenetek lekérdezésekor: " & ex.Message)
        End Try

        Return uzenetek
    End Function





    ' ✅ Üzenetek megtekintettként jelölése
    Public Async Function JelolUzeneteketMegtekintettkentAsync(clientId As String) As Task
        Try
            Dim url As String = $"{apiUrl}mark-read.php"
            Dim payload = New Dictionary(Of String, Object) From {
            {"token", "SzuPeRTitK0s123!"},
            {"gep_azonosito", clientId}
        }
            Dim json = Newtonsoft.Json.JsonConvert.SerializeObject(payload)
            Dim content = New StringContent(json, Encoding.UTF8, "application/json")
            Dim response = Await client.PostAsync(url, content)

            If Not response.IsSuccessStatusCode Then
                Logger.Log($"{DateTime.Now:u} ❌ JelolUzeneteketMegtekintettkentAsync: Nem sikerült a kérés, válaszkód: {response.StatusCode}")
            Else
                Logger.Log($"{DateTime.Now:u} ✅ Üzenetek megjelölve megtekintettként (azonosító: {clientId})")
            End If
        Catch ex As Exception
            Logger.Log($"{DateTime.Now:u} ❌ Hiba a megtekintés jelölésénél: {ex.Message}")
        End Try
    End Function



    Public Async Function KuldUzenet(gepAzonosito As String, uzenet As String, kuldo As String, Optional forceEmail As Boolean = False) As Task(Of Boolean)
        Try
            Dim url As String = $"{apiUrl}sendmessage.php"
            Dim payload As New Dictionary(Of String, String) From {
            {"token", "SzuPeRTitK0s123!"},
            {"gep_azonosito", gepAzonosito},
            {"uzenet", uzenet},
            {"kuldo", kuldo}
        }
            If forceEmail Then
                payload.Add("force_email", "1")
            End If

            Dim json = JsonConvert.SerializeObject(payload)
            Dim content = New StringContent(json, Encoding.UTF8, "application/json")
            Using cli As New HttpClient()
                Dim response = Await cli.PostAsync(url, content)
                Dim body = Await response.Content.ReadAsStringAsync()
                If Not response.IsSuccessStatusCode Then
                    MessageBox.Show("Hiba: " & body, "Chat küldés", MessageBoxButtons.OK, MessageBoxIcon.Error)
                    Return False
                End If
                Dim jo = JObject.Parse(body)
                Return (jo.ContainsKey("status") AndAlso jo("status").ToString() = "ok")
            End Using
        Catch ex As Exception
            MessageBox.Show("Hálózati hiba: " & ex.Message, "Chat küldés", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return False
        End Try
    End Function



    ' ✅ Token lekérés
    Public Async Function GetApiTokenForm(azonosito As String) As Task(Of String)
        Dim url = apiUrl & "get-token.php"
        Dim data = New Dictionary(Of String, String) From {{"gep_azonosito", azonosito}}
        Dim content = New FormUrlEncodedContent(data)
        Dim response = Await client.PostAsync(url, content)
        Dim responseBody = Await response.Content.ReadAsStringAsync()
        If response.IsSuccessStatusCode Then
            Dim jObj = JObject.Parse(responseBody)
            Return jObj?("token")?.ToString()
        End If
        Return ""
    End Function

    Public Async Function GetClientByIdAsync(azonosito As String) As Task(Of JObject)
        Try
            Dim url = apiUrl & "getclientbyid.php"

            ' ⬇️ A szerver form-encodolt POST-ot vár, nem JSON-t
            Dim form As New FormUrlEncodedContent(New Dictionary(Of String, String) From {
            {"token", "SzuPeRTitK0s123!"},
            {"gep_azonosito", azonosito}
        })

            Dim response = Await client.PostAsync(url, form)
            Dim body = Await response.Content.ReadAsStringAsync()

            If Not response.IsSuccessStatusCode Then
                Logger.Log($"{DateTime.Now:u} ❌ GetClientByIdAsync HTTP hiba: {response.StatusCode} | {body}{Environment.NewLine}")
                Return Nothing
            End If

            Dim jo As JObject = JObject.Parse(body)
            Logger.Log($"{DateTime.Now:u} ✅ GetClientByIdAsync válasz (azonosító: {azonosito}) → {jo.ToString()}{Environment.NewLine}")
            Return jo

        Catch ex As Exception
            Logger.Log($"{DateTime.Now:u} ❌ GetClientByIdAsync kivétel: {ex.Message}{Environment.NewLine}")
            Return Nothing
        End Try
    End Function



    Public Async Function GetClientByMacAsync(mac As String) As Task(Of JObject)
        Try
            Dim url = apiUrl & "get-client-by-mac.php"
            Dim normMac = NormalizeMac(mac)
            Dim payload = New Dictionary(Of String, String) From {
            {"token", "SzuPeRTitK0s123!"},
            {"mac_address", normMac}
        }
            Return Await HttpPostJsonAsync(url, payload)
        Catch ex As Exception
            Return Nothing
        End Try
    End Function


    ' ✅ Token-adatok dictionary-ként
    Public Async Function GetTokenDataAsync(azonosito As String) As Task(Of Dictionary(Of String, String))
        Dim url = apiUrl & "get-token.php"
        Dim data = New With {.gep_azonosito = azonosito}
        Dim response = Await HttpPostJsonAsync(url, data)
        Return If(response IsNot Nothing, response.ToObject(Of Dictionary(Of String, String))(), Nothing)
    End Function

    ' ✅ Regisztráció
    Public Async Function Register(azonosito As String, nev As String, tipus As String) As Task
        Try
            Dim macNorm As String = NormalizeMac(NetworkHelper.GetPrimaryMacAddress()) ' kisbetű + ':'

            Dim payload As New Dictionary(Of String, String) From {
            {"token", "SzuPeRTitK0s123!"},
            {"gep_azonosito", azonosito},
            {"mac_address", macNorm},  ' valóban normalizált
            {"nev", nev},
            {"tipus", tipus},
            {"rendszer_info", Environment.OSVersion.ToString()},
            {"verzio", System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion}
        }

            ' (opcionális) log- és POST ugyanaz, mint eddig...
            Dim payloadLog = New Dictionary(Of String, String)(payload) : payloadLog("token") = "***REJTETT***"
            Logger.Log($"{DateTime.Now:u} 🌐 REG payload: {JsonConvert.SerializeObject(payloadLog, Formatting.Indented)}")

            Dim url As String = apiUrl & "register.php"
            Dim result As JObject = Await HttpPostJsonAsync(url, payload)

            If result Is Nothing Then
                Logger.Log("❌ Regisztráció sikertelen: Nincs válasz")
                Return
            End If

            Logger.Log($"{DateTime.Now:u} ▶ Register válasz: {result}")
        Catch ex As Exception
            Logger.Log("❌ Hiba a regisztráció során: " & ex.Message)
        End Try
    End Function


    ' --- MAC normalizáló: kisbetű + kettőspont, pl. "bc:0f:f3:ca:68:3b"
    Public Function NormalizeMac(raw As String) As String
        If String.IsNullOrWhiteSpace(raw) Then Return ""
        Dim hex = New String(raw.Where(Function(c) Uri.IsHexDigit(c)).ToArray()).ToLowerInvariant()
        If hex.Length <> 12 Then Return raw ' ha nem 12 hex, hagyjuk érintetlenül
        Return String.Join(":", Enumerable.Range(0, 6).Select(Function(i) hex.Substring(i * 2, 2)))
    End Function



    ' ✅ Eredeti szinkron GetMessage (változatlanul)
    Public Function GetMessage(clientId As String) As String
        Try
            Dim url As String = apiUrl & "getmessage.php?azonosito=" & Uri.EscapeDataString(clientId)
            Dim request = CType(WebRequest.Create(url), HttpWebRequest)
            request.Method = "GET"

            Using response = CType(request.GetResponse(), HttpWebResponse)
                Using reader = New StreamReader(response.GetResponseStream())
                    Return reader.ReadToEnd()
                End Using
            End Using
        Catch ex As Exception
            Logger.Log("❌ GetMessage hiba: " & ex.Message)
            Return ""
        End Try
    End Function

    ' ✅ Új: aszinkron GetMessageAsync változat
    Public Async Function GetMessageAsync(clientId As String) As Task(Of String)
        Try
            Dim url As String = apiUrl & "getmessage.php?azonosito=" & Uri.EscapeDataString(clientId)
            Dim response = Await client.GetAsync(url)
            Return Await response.Content.ReadAsStringAsync()
        Catch ex As Exception
            Logger.Log("❌ GetMessageAsync hiba: " & ex.Message)
            Return ""
        End Try
    End Function

    ' ✅ Kérdés naplózás
    Public Async Function LogKerdesAsync(azonosito As String, kerdes As String) As Task(Of Boolean)
        Try
            Dim url As String = apiUrl & "log-question.php"
            Dim payload As New Dictionary(Of String, String) From {
    {"token", "SzuPeRTitK0s123!"},
    {"gep_azonosito", azonosito},
   {"mac_address", NormalizeMac(NetworkHelper.GetPrimaryMacAddress())},
    {"nev", Environment.UserName},
    {"tipus", Environment.MachineName},
    {"rendszer_info", Environment.OSVersion.ToString()},
    {"verzio", System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion
}
}


            Dim result As JObject = Await HttpPostJsonAsync(url, payload)
            Return result IsNot Nothing AndAlso result("status")?.ToString() = "ok"
        Catch ex As Exception
            Logger.Log("❌ Hiba LogKerdesAsync során: " & ex.Message)
            Return False
        End Try
    End Function

    ' ✅ Státusz frissítés – EnsureSuccessStatusCode helyett log + ellenőrzés

    Public Async Function HttpPostJsonAsync(url As String, payload As Object) As Task(Of JObject)
        Try
            client.DefaultRequestHeaders.UserAgent.Clear()
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NAP-TEAM-Client/1.0")
            client.DefaultRequestHeaders.Accept.Clear()
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json")

            Dim json = JsonConvert.SerializeObject(payload)
            Dim content = New StringContent(json, Encoding.UTF8, "application/json")

            Dim response = Await client.PostAsync(url, content)
            Dim responseBody = Await response.Content.ReadAsStringAsync()

            If Not response.IsSuccessStatusCode Then
                Logger.Log("❌ HIBA (" & url & "): " & responseBody)
                Return Nothing
            End If

            Return JObject.Parse(responseBody)
        Catch ex As Exception
            Logger.Log("❌ HttpPostJsonAsync hiba: " & ex.Message)
            Return Nothing
        End Try
    End Function

    ' ✅ Facebook posztok aszinkron letöltése logolással
    Public Async Function LetoltEsMentFacebookPostsAsync() As Task
        Try
            Dim url As String = $"{apiUrl}facebook_posts.json"
            Logger.Log($"▶ Facebook posztok letöltése indul: {url}")
            Dim response = Await client.GetAsync(url)
            If response.IsSuccessStatusCode Then
                Dim jsonResponse As String = Await response.Content.ReadAsStringAsync()
                Dim localPath = Path.Combine(Application.StartupPath, "facebook_posts.json")
                System.IO.File.WriteAllText(localPath, jsonResponse, System.Text.Encoding.UTF8)
                Logger.Log($"✅ Facebook posztok elmentve: {localPath}")
            Else
                Logger.Log($"❌ FacebookPosts letöltés HTTP hiba: {response.StatusCode}")
            End If
        Catch ex As Exception
            Logger.Log($"❌ FacebookPosts letöltés/mentés kivétel: {ex.Message}")
        End Try
    End Function
    ' Mindig a helyi fájlból olvassuk be a Facebook posztokat!
    Public Function BeolvasFacebookPosts() As JArray
        Try
            Dim localPath = Path.Combine(Application.StartupPath, "facebook_posts.json")
            If System.IO.File.Exists(localPath) Then
                Dim jsonText = System.IO.File.ReadAllText(localPath, System.Text.Encoding.UTF8)
                Dim jObj = JObject.Parse(jsonText)
                Dim arr = jObj("data")
                Logger.Log($"✅ Facebook posztok betöltve a fájlból, db: {If(arr IsNot Nothing, arr.Count, 0)}")
                Return arr
            Else
                Logger.Log("❌ Facebook JSON fájl nem található olvasáskor!")
            End If
        Catch ex As Exception
            Logger.Log($"❌ Facebook JSON olvasási hiba: {ex.Message}")
        End Try
        Return New JArray()
    End Function



    Public Async Function GetAsync(url As String) As Task(Of String)
        Try
            Dim response As HttpResponseMessage = Await client.GetAsync(url)
            response.EnsureSuccessStatusCode()
            Return Await response.Content.ReadAsStringAsync()
        Catch ex As Exception
            Return Nothing
        End Try
    End Function
    Public Async Function JelentsHibatSzerverre(mac As String, hiba As String, hash As String, datum As String) As Task(Of Boolean)
        Try
            Dim url = "https://www.nap-team.hu/szerviz-api/diagnosztika_hibak.php"
            Dim payload = New With {
                .mac = mac,
                .hiba = hiba,
                .hash = hash,
                .date = datum
            }
            Dim json = JsonConvert.SerializeObject(payload)
            Using client As New HttpClient()
                Dim content = New StringContent(json, Encoding.UTF8, "application/json")
                Dim response = Await client.PostAsync(url, content)
                Dim responseBody = Await response.Content.ReadAsStringAsync()
                Logger.Log("▶ Hibajelentés válasz: " & responseBody)
                Return response.IsSuccessStatusCode
            End Using
        Catch ex As Exception
            Logger.Log("❌ Hibajelentés hiba: " & ex.Message)
            Return False
        End Try
    End Function

    Public Class LicenseInfo
        Public Property Active As Boolean
        Public Property Premium As Boolean
        Public Property PremiumUntil As DateTime?
        Public Property Message As String
    End Class

    Public Async Function GetLicenseInfoAsync(azonosito As String) As Task(Of LicenseInfo)
        Try
            Dim json As JObject = Await QueryLicenseAsync(azonosito)
            Dim info As New LicenseInfo With {
            .Active = json.SelectToken("aktiv")?.ToObject(Of Boolean?)() = True,
            .Premium = json.SelectToken("premium_ugyfel")?.ToObject(Of Boolean?)() = True,
            .Message = json.SelectToken("message")?.ToString()
        }

            Dim dt As DateTime
            If DateTime.TryParse(json.SelectToken("licensz_lejar")?.ToString(), dt) Then
                info.PremiumUntil = dt
            End If

            Return info
        Catch ex As Exception
            Logger.Log("❌ GetLicenseInfoAsync hiba: " & ex.Message)
            Return New LicenseInfo With {.Active = False, .Premium = False, .Message = "Licenc-ellenőrzési hiba"}
        End Try
    End Function

    Public Async Function NaplozzStatuszValtozastAsync(azonosito As String, cim As String, ujErtek As String) As Task

        Try
            Dim tartalom = $"Státusz módosítás: {cim} értéke => {ujErtek}"
            Await MentsNaploBejegyzestAsync(azonosito, cim, tartalom)
        Catch ex As Exception
            Logger.Log("❌ Naplózás sikertelen: " & ex.Message)
        End Try
    End Function

    Public Async Function MentsNaploBejegyzestAsync(azonosito As String, cim As String, tartalom As String) As Task
        Try
            Dim url = "https://www.nap-team.hu/szerviz-api/naplo_bejegyzes.php"
            Dim postData = New Dictionary(Of String, String) From {
            {"azonosito", azonosito},
            {"cim", cim},
            {"tartalom", tartalom}
        }

            Using client As New Net.Http.HttpClient()
                Dim content = New Net.Http.FormUrlEncodedContent(postData)
                Dim response = Await client.PostAsync(url, content)
                Dim result = Await response.Content.ReadAsStringAsync()
                Logger.Log("📝 Naplóbejegyzés válasz: " & result)
            End Using
        Catch ex As Exception
            Logger.Log("❌ Naplóbejegyzés hiba: " & ex.ToString())
        End Try
    End Function

    Public Async Function QueryLicenseAsync(azonosito As String) As Task(Of JObject)
        Dim url = $"https://www.nap-team.hu/szerviz-api/query_license.php?azonosito={azonosito}"
        Using client As New Net.Http.HttpClient()
            Dim response = Await client.GetAsync(url)
            Dim json = Await response.Content.ReadAsStringAsync()
            Return Newtonsoft.Json.Linq.JObject.Parse(json)
        End Using
    End Function

    Public Async Function KulddKattintasLogot(elemNeve As String) As Task
        Try
            If SettingsService.Beallitasok Is Nothing Then
                Logger.Log("⚠️ KulddKattintasLogot: Beallitasok = Nothing")
                Return
            End If

            Dim verzio As String = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString()

            Dim data As New Dictionary(Of String, String) From {
                {"azonosito", SettingsService.Beallitasok.Azonosito},
                {"nev", SettingsService.Beallitasok.Nev},
                {"elem", elemNeve},
                {"datum", DateTime.Now.ToString("u")},
                {"verzio", verzio},
                {"premium", If(PremiumStatus.IsPremium, "1", "0")}
            }

            Dim content = New FormUrlEncodedContent(data)
            Dim response = Await (New HttpClient()).PostAsync("https://www.nap-team.hu/szerviz-api/kattintas_log.php", content)

            If response.IsSuccessStatusCode Then
                Logger.Log("📬 Kattintás log szerverre küldve: " & elemNeve)
            Else
                Logger.Log("⚠️ Kattintás log sikertelen: " & response.StatusCode.ToString())
            End If
        Catch ex As Exception
            Logger.Log("❌ Hiba kattintás logolásakor: " & ex.Message)
        End Try
    End Function

    ' ESEMÉNY a UI-nak: ha frissült a cache, a UI újratöltheti a listát
    Public Event ReklamFrissult()

    Private ReadOnly reklmUrl As String = "https://webshop.nap-team.hu/gepek-export.php"
    Private ReadOnly reklmCachePath As String =
    Path.Combine(Application.StartupPath, "gepek-export.json")

    Private reklmEtag As String = Nothing
    Private reklmTimer As System.Threading.Timer = Nothing

    ' Indításkor: 1) cache-ből azonnal lehet rajzolni; 2) háttérben frissít a szerverről
    Public Async Function Reklam_EnsureAtStartupAsync() As Task(Of Boolean)
        Try
            Dim cachePath = Reklam_GetCachePath()
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath))

            If File.Exists(cachePath) Then
                Logger.Log($"🗂 Reklám cache megvan: {cachePath}")
            Else
                Logger.Log("ℹ️ Reklám cache még nincs; első letöltés szükséges.")
            End If


            Dim changed = Await Reklam_RefreshOnceAsync().ConfigureAwait(False)
            If changed Then
                Logger.Log("✅ Reklám lista frissült (200 OK) – UI értesítése.")
                RaiseEvent ReklamFrissult()
            Else
                Logger.Log("ℹ️ Reklám lista nem változott (304 / hiba → cache marad).")
            End If

            Return changed
        Catch ex As Exception
            Logger.Log("❌ Reklam_EnsureAtStartupAsync hiba: " & ex.Message)
            Return False
        End Try
    End Function


    ' Egyszeri frissítés ETag-gel (true = volt változás és írtunk cache-t)
    Public Async Function Reklam_RefreshOnceAsync() As Task(Of Boolean)
        Try
            Using hc As New HttpClient()
                hc.Timeout = TimeSpan.FromSeconds(10)
                hc.DefaultRequestHeaders.UserAgent.ParseAdd("NAP-TEAM-Client/1.0")
                hc.DefaultRequestHeaders.Accept.Clear()
                hc.DefaultRequestHeaders.Accept.ParseAdd("application/json")

                If Not String.IsNullOrEmpty(reklmEtag) Then
                    hc.DefaultRequestHeaders.IfNoneMatch.Clear()
                    hc.DefaultRequestHeaders.IfNoneMatch.Add(New EntityTagHeaderValue(reklmEtag))
                End If

                Dim resp = Await hc.GetAsync(reklmUrl).ConfigureAwait(False)

                If resp.StatusCode = Net.HttpStatusCode.NotModified Then
                    ' 304 → nincs változás
                    Return False
                End If

                If Not resp.IsSuccessStatusCode Then
                    Logger.Log($"⚠️ Reklám letöltés HTTP hiba: {CInt(resp.StatusCode)} {resp.ReasonPhrase}")
                    Return False
                End If

                Dim body = Await resp.Content.ReadAsStringAsync().ConfigureAwait(False)

                ' Gyors validáció: legyen legalább egy JSON tömb vagy objektum benne
                Dim token = Newtonsoft.Json.Linq.JToken.Parse(body)

                Dim itemCount As Integer = 0
                If token.Type = JTokenType.Array Then
                    itemCount = DirectCast(token, JArray).Count
                ElseIf token.Type = JTokenType.Object AndAlso token("items") IsNot Nothing AndAlso token("items").Type = JTokenType.Array Then
                    itemCount = DirectCast(token("items"), JArray).Count
                End If

                Logger.Log($"📥 Reklám JSON letöltve a szerverről. Tételszám: {itemCount}")

                Dim cachePath = Reklam_GetCachePath()
                File.WriteAllText(cachePath, body, Encoding.UTF8)
                Logger.Log($"💾 Reklám cache elmentve: {cachePath}")
                ' ETag eltárolása (ha van)
                Dim et = resp.Headers.ETag
                If et IsNot Nothing Then reklmEtag = et.Tag

                Return True
            End Using
        Catch ex As Exception
            Logger.Log("❌ Reklam_RefreshOnceAsync hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' Időzített automatikus frissítés (percben). Példa: Reklam_StartAutoRefresh(30)
    Public Sub Reklam_StartAutoRefresh(Optional minutes As Integer = 30)
        Try
            Dim due = TimeSpan.FromMinutes(minutes)
            Dim period = TimeSpan.FromMinutes(Math.Max(5, minutes)) ' min. 5 perc

            If reklmTimer IsNot Nothing Then
                reklmTimer.Change(due, period)
                Logger.Log($"⏱️ Reklám auto-refresh újraszabva: {minutes} perc")
                Return
            End If

            reklmTimer = New System.Threading.Timer(
    Async Sub(state As Object)
        Try
            Dim changed = Await Reklam_RefreshOnceAsync().ConfigureAwait(False)
            If changed Then RaiseEvent ReklamFrissult()
        Catch
        End Try
    End Sub,
    Nothing, due, period)

            Logger.Log($"⏱️ Reklám auto-refresh elindítva: {minutes} perc")
        Catch ex As Exception
            Logger.Log("❌ Reklam_StartAutoRefresh hiba: " & ex.Message)
        End Try
    End Sub

    ' Helyi cache elérési út – UI hasznosíthatja a betöltéshez
    Public Function Reklam_GetCachePath() As String
        ' Mindig az EXE mappába tegye/onnan olvassa:
        Return Path.Combine(Application.StartupPath, "gepek-export.json")
    End Function

End Module