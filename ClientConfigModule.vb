Imports System.IO
Imports System.Net
Imports System.Text
Imports Newtonsoft.Json
Imports System.Threading
Imports System.Windows.Forms

Public Module ClientConfigModule

    Private iniDirectory As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NapTeamClient")




    ' --- 3. Egy beállítás lekérése ---
    Public Async Function SaveClientSettingsAsync(id As String, nev As String, tipus As String) As Task
        SettingsService.Beallitasok.Azonosito = id
        SettingsService.Beallitasok.Nev = nev
        SettingsService.Beallitasok.Tipus = tipus
        SettingsService.Ments()
    End Function

    ' --- 4. Azonosító lekérdezése vagy új létrehozása (offline működés is!) ---
    Public Async Function GetClientIdAsync() As Task(Of String)
        ' 1) Megnézzük, van-e JSON-ban azonosító
        Dim id = SettingsService.Beallitasok.Azonosito
        If Not String.IsNullOrWhiteSpace(id) Then Return id

        ' 2) Próbálkozunk szerverrel, ha van net
        Dim mac = NetworkHelper.GetPrimaryMacAddress()
        Try
            If InternetElérhető() Then
                Dim url = "https://www.nap-team.hu/szerviz-api/get-client-by-mac.php?mac_address=" & Uri.EscapeDataString(mac)
                Dim json = New WebClient().DownloadString(url)
                Dim obj = Newtonsoft.Json.Linq.JObject.Parse(json)
                If obj?("status")?.ToString() = "ok" Then
                    Dim idFromDb = obj("gep_azonosito")?.ToString()
                    Dim nev = obj("nev")?.ToString()
                    Dim tipus = obj("tipus")?.ToString()
                    If Not String.IsNullOrEmpty(idFromDb) Then
                        Await SaveClientSettingsAsync(idFromDb, nev, tipus)
                        Return idFromDb
                    End If
                End If
            End If
        Catch
            ' Ha nincs net vagy szerverhiba, nem gond, folytatunk offline
        End Try

        ' 3) Ha nincs semmi, generálunk új azonosítót helyben (offline)
        Dim ujId = $"cli_{Guid.NewGuid().ToString("N")}"
        Await SaveClientSettingsAsync(ujId, "", "")
        Return ujId
    End Function

    ' --- 5. INI helyi frissítése, név/géptípus update ---
    Public Async Function UpdateClientNameAndTypeAsync(nev As String, tipus As String) As Task
        ' ID marad, ha már van, ha nincs, akkor új
        Dim id = If(Not String.IsNullOrWhiteSpace(SettingsService.Beallitasok.Azonosito),
                SettingsService.Beallitasok.Azonosito,
                $"cli_{Guid.NewGuid().ToString("N")}")

        SettingsService.Beallitasok.Azonosito = id
        SettingsService.Beallitasok.Nev = nev
        SettingsService.Beallitasok.Tipus = tipus
        SettingsService.Ments()
    End Function

    ' --- 6. Internet elérhetőség gyors ellenőrzés ---
    Public Function InternetElérhető() As Boolean
        Try
            Dim req = Net.WebRequest.Create("https://www.google.com")
            req.Timeout = 2000 ' 2 másodperc timeout
            Using resp = req.GetResponse()
                Return True
            End Using
        Catch
            Return False
        End Try
    End Function

    ' --- 7. MessageBox külön szálon (UI-biztos) ---
    Public Sub ShowMessageBoxInNewThread(msg As String, title As String)
        Dim t As New Thread(Sub() MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information))
        t.SetApartmentState(ApartmentState.STA)
        t.Start()
    End Sub

    ' --- 8. (Opcionális) offline tudásbázis, státusz, stb... ---
    Public OfflineValaszok As List(Of Dictionary(Of String, String))

    Public Sub FrissitsAllapot(szoveg As String)
        Try
            If Application.OpenForms().OfType(Of FormDashboard).Any() Then
                Dim dash = Application.OpenForms().OfType(Of FormDashboard).First()
                If dash.lblAllapot.InvokeRequired Then
                    dash.lblAllapot.Invoke(Sub() dash.lblAllapot.Text = szoveg)
                Else
                    dash.lblAllapot.Text = szoveg
                End If
            End If
        Catch ex As Exception
            Logger.Log("⚠ Hiba állapot frissítésnél: " & ex.Message)
        End Try
    End Sub

    ' --- 9. (Opcionális) offline tudásbázis betöltése ---
    Public Sub BetoltOfflineTudas()
        ' ... ez marad, ahogy nálad van ...
    End Sub

End Module
