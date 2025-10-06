Imports System.Net.Http
Imports HidSharp.Utility
Imports NapTeamClient.PrémiumEllenorzo
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Module PrémiumEllenorzo

    Public Async Function FrissitsPremiumAdatokatAsync() As Task
        Dim wasPremium As Boolean = PremiumStatus.IsPremium
        Dim prevExpiry As String = PremiumStatus.GetLejarDatumDisplay()

        Try
            Dim azonosito = SettingsService.Beallitasok?.Azonosito
            If String.IsNullOrWhiteSpace(azonosito) Then
                Logger.Log("[FrissitsPremiumAdatokatAsync] ⚠️ Nincs azonosító, nem lehet lekérdezni a licenszt.")
                Exit Function
            End If

            Dim url = $"https://www.nap-team.hu/szerviz-api/query_license.php?azonosito={Uri.EscapeDataString(azonosito)}"
            Logger.Log("[FrissitsPremiumAdatokatAsync] Lekérdezés URL: " & url)

            Using client As New Net.Http.HttpClient()
                Dim response = Await client.GetStringAsync(url)
                Logger.Log("[FrissitsPremiumAdatokatAsync] Szerver raw válasz: " & response)

                Dim result = JsonConvert.DeserializeObject(Of PrémiumStatusz)(response)
                If result Is Nothing Then
                    Logger.Log("[FrissitsPremiumAdatokatAsync] ❌ Szerver válasz nem értelmezhető.")
                    Exit Function
                End If

                Logger.Log($"[FrissitsPremiumAdatokatAsync] Deszerializált: PremiumUgyfel={result.PremiumUgyfel}, Lejár='{result.EloFizetesErvenyesEddig}'")

                ' A szerver az igazság forrása → csak a memória-beli PremiumStatus-t állítjuk.
                If result.PremiumUgyfel AndAlso Not String.IsNullOrWhiteSpace(result.EloFizetesErvenyesEddig) Then
                    PremiumStatus.SetLejarDatum(result.EloFizetesErvenyesEddig)  ' ISO-8601 formátumot várunk
                Else
                    PremiumStatus.SetLejarDatum("") ' törlés → nem prémium
                End If

                ' Dashboard felirat frissítése
                Dim dashboard = Application.OpenForms().OfType(Of FormDashboard)().FirstOrDefault()
                If dashboard IsNot Nothing Then
                    Await dashboard.FrissitsPremiumFeliratAsync(
                    PremiumStatus.IsPremium,
                    PremiumStatus.GetLejarDatumDisplay()
                )
                End If
            End Using

            ' --- Állapotváltás detektálás és naplózás ---
            Dim isPremiumNow As Boolean = PremiumStatus.IsPremium
            Dim newExpiry As String = PremiumStatus.GetLejarDatumDisplay()

            If Not wasPremium AndAlso isPremiumNow Then
                ' Aktiválódott prémium
                Logger.Log("✅ Prémium funkciók aktiválva.")
                UserLogService.Update("✅ Prémium funkciók aktiválva", Color.LightGreen)
                Try : TrayApp.Current?.FrissitsRustDeskMenu() : Catch : End Try

            ElseIf wasPremium AndAlso Not isPremiumNow Then
                ' Lejárt / inaktív lett
                Logger.Log("ℹ️ Prémium inaktív/lejárt.")
                UserLogService.Update("ℹ️ Prémium inaktív/lejárt", Color.Gray)
                Try : TrayApp.Current?.FrissitsRustDeskMenu() : Catch : End Try

            Else
                ' Nem változott a prémium státusz – ha közben a lejárat dátum módosult, azt is érdemes logolni
                If isPremiumNow AndAlso prevExpiry <> newExpiry Then
                    Logger.Log($"🗓️ Prémium lejárat frissült: {prevExpiry} → {newExpiry}")
                End If
            End If

        Catch ex As Exception
            Logger.Log("[FrissitsPremiumAdatokatAsync] ❌ Hiba: " & ex.ToString())
        End Try

        Logger.Log("[FrissitsPremiumAdatokatAsync] Check → PremiumUgyfel = " & PremiumStatus.IsPremium.ToString())
    End Function






    Public Async Function LekerdezPrémiumStátusztAsync(azonosito As String) As Task(Of PrémiumStatusz)
        Try
            Dim url = $"https://www.nap-team.hu/szerviz-api/query_license.php?azonosito={Uri.EscapeDataString(azonosito)}"
            Logger.Log("[LekerdezPrémiumStátusztAsync] Lekérdezés URL: " & url)

            Using client As New Net.Http.HttpClient()
                Dim resp = Await client.GetStringAsync(url)
                Logger.Log("[LekerdezPrémiumStátusztAsync] Szerver raw válasz: " & resp)

                Dim obj = JsonConvert.DeserializeObject(Of JObject)(resp)
                If obj Is Nothing Then
                    Logger.Log("[LekerdezPrémiumStátusztAsync] ❌ JSON objektum NULL.")
                    Return New PrémiumStatusz With {.PremiumUgyfel = False, .EloFizetesErvenyesEddig = ""}
                End If

                Dim premium As Boolean = obj.Value(Of Boolean?)("premium_ugyfel") = True
                Dim lejar As String = obj.Value(Of String)("licensz_lejar")

                ' ✅ Mindig csak a PremiumStatus modulba írunk
                If premium AndAlso Not String.IsNullOrWhiteSpace(lejar) Then
                    PremiumStatus.SetLejarDatum(lejar)
                Else
                    PremiumStatus.SetLejarDatum("") ' törlés → nem prémium
                End If

                ' (Opcionális) Ha NEM akarod, hogy lokálisan szerkeszthető legyen, akkor NE írd fájlba:
                ' SettingsService.Beallitasok.EloFizetesErvenyesEddig = lejar
                ' Await SettingsService.Ments()

                ' ✅ UI frissítés a PremiumStatus-ból
                Dim dashboard = Application.OpenForms().OfType(Of FormDashboard)().FirstOrDefault()
                If dashboard IsNot Nothing Then
                    Await dashboard.FrissitsPremiumFeliratAsync(
                    PremiumStatus.PremiumUgyfel,
                    PremiumStatus.GetLejarDatumDisplay()
                )
                End If

                Logger.Log($"[Státusz] Premium={PremiumStatus.PremiumUgyfel}, Lejár='{PremiumStatus.GetLejarDatumDisplay()}'")

                Return New PrémiumStatusz With {
                .PremiumUgyfel = premium,
                .EloFizetesErvenyesEddig = lejar
            }
            End Using

        Catch ex As Exception
            Logger.Log("[LekerdezPrémiumStátusztAsync] HIBA: " & ex.ToString())
            Return New PrémiumStatusz With {.PremiumUgyfel = False, .EloFizetesErvenyesEddig = ""}
        End Try
    End Function




    Public Async Function PrémiumSzükségesAsync(Optional funkcioNeve As String = "Ez a funkció", Optional parentForm As Form = Nothing) As Task(Of Boolean)
        Dim beall = SettingsService.Beallitasok
        Dim azonosito As String = beall.Azonosito

        ' --- Szerverről kérjük le! ---
        Dim statusz = Await LekerdezPrémiumStátusztAsync(azonosito)

        ' ----- DÁTUMELLENŐRZÉS: csak jól formázott dátumon fut TryParse -----
        Dim sLejarat As String = ""

        If statusz.EloFizetesErvenyesEddig IsNot Nothing Then
            sLejarat = statusz.EloFizetesErvenyesEddig.ToString().Trim()
        End If

        ' Minden gyanús (null/üres/hibás) esetben üresre állítjuk
        If String.IsNullOrWhiteSpace(sLejarat) OrElse
   sLejarat.ToLower() = "null" OrElse
   sLejarat = "0001-01-01T00:00:00" OrElse
   sLejarat = "0001-01-01 00:00:00" Then
            sLejarat = ""
        End If

        Dim lejart As Boolean = False
        Dim dtLejar As DateTime

        If sLejarat <> "" AndAlso DateTime.TryParse(sLejarat, dtLejar) Then
            If DateTime.Now > dtLejar Then lejart = True
        End If

        Logger.Log("Lejárat értéke a szerverről: '" & sLejarat & "'")



        If Not statusz.PremiumUgyfel OrElse lejart Then
            Dim msg As String = $"{funkcioNeve} csak prémium ügyfeleknek elérhető!" &
                vbCrLf & vbCrLf &
                "A prémium státusz extra szolgáltatásokat, gyorsabb kiszolgálást, kedvezményeket és speciális támogatást tartalmaz." &
                vbCrLf & vbCrLf &
                "Szeretnél most prémiumra váltani, vagy további információkat kapni?"
            Dim result = MessageBox.Show(msg, "Prémium szükséges", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2)

            If result = DialogResult.Yes Then
                Try
                    Dim url As String = $"https://www.nap-team.hu/premium-szerviz-tagsag/?azonosito={Uri.EscapeDataString(azonosito)}"
                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})

                    ' --- Program minimalizálása ---
                    If parentForm IsNot Nothing Then
                        parentForm.WindowState = FormWindowState.Minimized
                    ElseIf Application.OpenForms.Count > 0 Then
                        Application.OpenForms(0).WindowState = FormWindowState.Minimized
                    End If

                Catch ex As Exception
                    MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex.Message)
                End Try
            End If
            Return False
        End If

        Return True
    End Function

    Public Class PrémiumStatusz
        <JsonProperty("premium_ugyfel")>
        Public Property PremiumUgyfel As Boolean = False

        <JsonProperty("licensz_lejar")>
        Public Property EloFizetesErvenyesEddig As String
    End Class

End Module


