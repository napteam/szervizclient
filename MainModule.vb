Imports System
Imports System.IO
Imports System.Net.Http
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports Newtonsoft.Json
Imports System.Runtime.InteropServices
Imports System.Threading

Module MainModule
    <DllImport("user32.dll", SetLastError:=True, CharSet:=CharSet.Auto)>
    Private Function RegisterWindowMessage(lpString As String) As UInteger
    End Function

    <DllImport("user32.dll", SetLastError:=True)>
    Private Function PostMessage(hWnd As IntPtr, Msg As UInteger, wParam As IntPtr, lParam As IntPtr) As Boolean
    End Function

    Private ReadOnly BROADCAST As IntPtr = New IntPtr(&HFFFF)
    Private Const SHOW_MSG_NAME As String = "NAPTEAM_CLIENT_SHOW_DASHBOARD"
    Private Const url As String = "https://www.nap-team.hu/szerviz-api/offline_knowledge.json"
    Public Const API_BASE_URL As String = "https://www.nap-team.hu/szerviz-api/"
    Public ReadOnly reklJsonUrl As String = "https://www.nap-team.hu/szerviz-api/reklamok_lista.php"
    Private ReadOnly helyiFajl As String = Path.Combine(Application.StartupPath, "offline_knowledge.json")

    ' 🔒 korrekt SyncLock cél
    Private ReadOnly LogLock As New Object()

    <STAThread>
    Public Sub Main()
        ' 🔒 Egypéldányos futás
        Dim createdNew As Boolean
        Using mtx As New Mutex(initiallyOwned:=True, name:="NAPTEAM_CLIENT_SINGLE_INSTANCE", createdNew:=createdNew)
            If Not createdNew Then
                ' Már fut → kérjük meg a futó példányt, hogy hozza elő a Dashboardot, aztán kilépünk
                Try
                    Dim msgId As UInteger = RegisterWindowMessage(SHOW_MSG_NAME)
                    If msgId <> 0UI Then
                        PostMessage(BROADCAST, msgId, IntPtr.Zero, IntPtr.Zero)
                    End If
                Catch
                End Try
                Return
            End If

            ' Ha ez az első példány → indul a normál futás (a te eredeti kódod)
            RunMainAsync().GetAwaiter().GetResult()
        End Using
    End Sub

    Private Async Function RunMainAsync() As Task
        Try
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)
            AddHandler Application.ThreadException, AddressOf GlobalExceptionHandler
            AddHandler AppDomain.CurrentDomain.UnhandledException, AddressOf GlobalUnhandledExceptionHandler

            ' (opcionális) rövid net-check már az elején
            If Not VanInternetKapcsolat() Then
                MessageBox.Show("A program csak aktív internetkapcsolattal indítható!",
                                "Nincs internet", MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End If

            HangjelzesManager.InitHangjelzes()
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)

            ' 1) Beállítások betöltése – ASYNC, NINCS .Wait()
            Dim ok = Await SettingsService.Betolt()
            Logger.Log("Program indul. Elérési út: " & SettingsService.settingsPath)

            If Not ok OrElse SettingsService.Beallitasok Is Nothing Then
                MessageBox.Show("Nem sikerült betölteni a beállításokat.", "Hiba",
                                MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End If

            ' 2) Feltételek elfogadása (szinkron dialógus az STA UI-szálon)
            If SettingsService.Beallitasok.ElfogadottFeltetelVerzio <> FormElsoInditas.FeltetelVerzio Then
                Using feltetelForm As New FormElsoInditas()
                    If feltetelForm.ShowDialog() = DialogResult.OK AndAlso feltetelForm.Elfogadva Then
                        SettingsService.Beallitasok.ElfogadottFeltetelVerzio = FormElsoInditas.FeltetelVerzio
                        SettingsService.Ments()
                    Else
                        MessageBox.Show("A feltételek elfogadása kötelező.", "Bezárás",
                                        MessageBoxButtons.OK, MessageBoxIcon.Warning)
                        ' ne törjünk le kemény kilépéssel — csak visszatérünk
                        Return
                    End If
                End Using
            End If

            ' 3) Alapadatok (MAC szerinti visszaállítás vagy regisztráció)
            If String.IsNullOrWhiteSpace(SettingsService.Beallitasok.Nev) OrElse
               String.IsNullOrWhiteSpace(SettingsService.Beallitasok.Tipus) OrElse
               String.IsNullOrWhiteSpace(SettingsService.Beallitasok.Azonosito) Then

                Dim mac = NetworkHelper.GetPrimaryMacAddress()
                Logger.Log("MAC cím szerinti lekérdezés: " & mac)
                Dim serverAdat = HttpServicemac.LekerdezClientByMac(mac)

                If serverAdat IsNot Nothing Then
                    SettingsService.Beallitasok = serverAdat
                    SettingsService.Ments()
                    Logger.Log("✔ Sikeres MAC-alapú visszaállítás")
                Else
                    Logger.Log("⚠ Regisztráció szükséges")
                    Using regForm As New FormRegisztracio()
                        If regForm.ShowDialog() = DialogResult.OK Then
                            Dim ujId = $"cli_{Guid.NewGuid():N}"
                            SettingsService.Beallitasok.Azonosito = ujId
                            SettingsService.Beallitasok.Nev = regForm.FelhasznaloNev
                            SettingsService.Beallitasok.Tipus = regForm.Geptipus
                            SettingsService.Ments()
                        Else
                            MessageBox.Show("A használathoz regisztráció szükséges.", "Lezárás",
                                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
                            Return
                        End If
                    End Using
                End If
            End If

            ' 4) Prémium státusz – ASYNC
            Await PrémiumEllenorzo.FrissitsPremiumAdatokatAsync()

            ' (opcionális, nem blokkol): offline tudásbázis frissítése háttérben
            Task.Run(AddressOf FrissitsOfflineJsonAsync)

            ' 5) Alkalmazás indítása (STA üzenet-hurok)
            Application.Run(New TrayApp())

        Catch ex As Exception
            MessageBox.Show("Betöltési hiba: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Logger.Log("❌ Kivétel Main(): " & ex.ToString())
            ' itt se kell kemény Exit — csak visszatérünk
            Return
        End Try
    End Function

    ' --- globális hibakezelők ---
    Sub GlobalUnhandledExceptionHandler(sender As Object, e As UnhandledExceptionEventArgs)
        Dim ex = TryCast(e.ExceptionObject, Exception)
        If ex IsNot Nothing Then
            Logger.Log("❌ Unhandled exception (nem-UI thread): " & ex.ToString())
            HibaBejelento.KulddKritikusHibat("Unhandled exception (nem-UI thread): " & ex.Message)
        End If
    End Sub

    Sub GlobalExceptionHandler(sender As Object, e As Threading.ThreadExceptionEventArgs)
        Logger.Log("❌ Globális kivétel: " & e.Exception.ToString())
        HibaBejelento.KulddKritikusHibat("Globális exception: " & e.Exception.Message)
    End Sub

    Private Sub LogUzenet(szoveg As String)
        Try
            Dim logPath As String = Path.Combine(Application.StartupPath, "debug_log.txt")
            SyncLock LogLock
                Using sw As New StreamWriter(logPath, True, Text.Encoding.UTF8)
                    sw.WriteLine($"{DateTime.Now:u} {szoveg}")
                End Using
            End SyncLock
        Catch
            ' Nem dobunk hibát, ha épp nem írható
        End Try
    End Sub

    Public Async Function FrissitsOfflineJsonAsync() As Task
        Try
            LogUzenet(" → Frissítés elindult")

            Using kliens As New HttpClient()
                ' Szerver fájl utolsó módosításának lekérdezése
                Dim headReq = New HttpRequestMessage(HttpMethod.Head, url)
                Dim headResp = Await kliens.SendAsync(headReq)

                If headResp.IsSuccessStatusCode AndAlso headResp.Content.Headers.LastModified.HasValue Then
                    Dim szerverModIdo = headResp.Content.Headers.LastModified.Value.UtcDateTime

                    Dim kellLetolteni As Boolean = False

                    If Not File.Exists(helyiFajl) Then
                        kellLetolteni = True
                    Else
                        Dim helyiModIdo = File.GetLastWriteTimeUtc(helyiFajl)
                        If szerverModIdo > helyiModIdo Then
                            kellLetolteni = True
                        Else
                            Try
                                Dim tartalom = File.ReadAllText(helyiFajl)
                                JsonConvert.DeserializeObject(Of List(Of Dictionary(Of String, String)))(tartalom)
                            Catch
                                kellLetolteni = True
                            End Try
                        End If
                    End If

                    If kellLetolteni Then
                        LogUzenet(" → Letöltés indítása")
                        Dim tartalom = Await kliens.GetStringAsync(url)
                        File.WriteAllText(helyiFajl, tartalom)
                        File.SetLastWriteTimeUtc(helyiFajl, szerverModIdo)
                        LogUzenet(" → Mentve ide: " & Path.GetFullPath(helyiFajl))
                        LogUzenet(" ✅ Frissítés sikeres volt.")
                    Else
                        LogUzenet(" ℹ️ offline_knowledge.json naprakész.")
                    End If
                End If
            End Using
        Catch ex As Exception
            LogUzenet(" ❌ Hiba: " & ex.Message)
            Logger.Log("❌ Hiba frissítéskor: " & ex.Message)
        End Try
    End Function

    ' --- egyszerű net-ellenőrzés ---
    Private Function VanInternetKapcsolat() As Boolean
        Try
            Using c As New Net.WebClient()
                Using c.OpenRead("http://clients3.google.com/generate_204")
                    Return True
                End Using
            End Using
        Catch
            Return False
        End Try
    End Function

End Module




