Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Security.Principal
Imports System.Threading
Imports System.Threading.Tasks  ' ha még nincs fenn
Imports System.Timers
Imports LhmComputer = LibreHardwareMonitor.Hardware.Computer
Imports LibreHardwareMonitor.Hardware
Imports System.Management
Imports Microsoft.Win32
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports LHM = LibreHardwareMonitor.Hardware

Public Class UpdateVisitor
    Implements IVisitor

    Public Sub VisitComputer(computer As IComputer) Implements IVisitor.VisitComputer
        For Each hw In computer.Hardware
            hw.Accept(Me)
        Next
    End Sub

    Public Sub VisitHardware(hardware As IHardware) Implements IVisitor.VisitHardware
        Try : hardware.Update() : Catch : End Try
        For Each sh In hardware.SubHardware
            sh.Accept(Me)
        Next
    End Sub

    Public Sub VisitSensor(sensor As ISensor) Implements IVisitor.VisitSensor
        ' nincs teendő
    End Sub

    Public Sub VisitParameter(parameter As IParameter) Implements IVisitor.VisitParameter
        ' nincs teendő
    End Sub
End Class
Public Class TrayApp

    Inherits ApplicationContext
    Private ReadOnly _timerNyitva As New System.Windows.Forms.Timer()
    Private _uiCtx As SynchronizationContext
    Private _toolTip As ToolTip
    Private trayIcon As NotifyIcon


    Private dashboardForm As FormDashboard = Nothing



    Private lhmComputer As LhmComputer

    Private pingTimer As System.Windows.Forms.Timer
    Private pingIntervalDefault As Integer = 5 * 60 * 1000 ' 5 perc
    Private pingIntervalMax As Integer = 30 * 60 * 1000 ' 30 perc
    Private currentPingInterval As Integer = pingIntervalDefault

    Private delayedStartTimer As New System.Windows.Forms.Timer()

    Private kapcsolatForm As FormKapcsolatChat = Nothing
    Private temperatureMonitor As TemperatureMonitor

    Private rustDeskMenu As ToolStripMenuItem

    Private diagnosztikaTimer As System.Windows.Forms.Timer
    Private browserCheckTimer As System.Windows.Forms.Timer
    Private lastBalloonShown As DateTime = DateTime.MinValue
    Private WithEvents timerHatterszerviz As System.Windows.Forms.Timer
    ' --- CHAT TIMER ADAPTIVE MEZŐK ---
    Private chatTimer As System.Windows.Forms.Timer
    Private chatBaseInterval As Integer = 60 * 1000          ' 60 mp normál
    Private chatMinInterval As Integer = 10 * 1000           ' 10 mp minimum
    Private chatMaxIntervalNormal As Integer = 5 * 60 * 1000 ' 5 perc max normál
    Private chatMaxIntervalError As Integer = 10 * 60 * 1000 ' 10 perc max hiba esetén
    Private chatCurrentInterval As Integer = chatBaseInterval
    Private chatBackoffFactor As Double = 1.8
    Private chatSuccessCooldown As Integer = 2               ' ennyi sikeres ciklus után vissza a bázisra
    Private chatSuccessStreak As Integer = 0
    Private chatErrorStreak As Integer = 0
    Private chatBurstUntil As DateTime = DateTime.MinValue   ' “gyors mód” végéig
    Private failureCount As Integer = 0
    Private lastSeenAdminMsgId As String = Nothing
    Private baseInterval As Integer = 60 * 1000        ' 60 mp
    Private minInterval As Integer = 30 * 1000        ' terhelésmentes minimum
    Private maxInterval As Integer = 5 * 60 * 1000    ' 5 perc
    Private balloonIntervalMinutes As Integer = 10    ' ballon ritkítás
    Private slowdown As SlowdownDetector
    Private ReadOnly uiInvoker As New Control()
    Private infoForm As Form
    Private rendszerInfo As FormRendszerInfo
    Private gamerWatchTimer As System.Windows.Forms.Timer
    Private lastNotifiedAdminMsgId As String = Nothing
    ' Nehéz/IO-intenzív műveletek közös kapuja (diagnosztika, böngésző-scan)
    Private Shared ReadOnly HeavyOps As New Threading.SemaphoreSlim(1, 1)
    Private ReadOnly browserTickGate As New Object()
    Private ReadOnly chatTickGate As New Object()
    Private lastUserLogShownAt As DateTime = DateTime.MinValue
    Private ReadOnly notifyCooldown As TimeSpan = TimeSpan.FromMinutes(10) ' ballon ritkítás
    Private ReadOnly userLogCooldown As TimeSpan = TimeSpan.FromMinutes(2)
    Private gamerLogDone As Boolean = False
    Private sentProfileOnce As Boolean = False
    Private _msgWindow As SingleInstanceMsgWindow
    Private Shared _bgCheckRunning As Integer = 0
    Private Shared _bgCheckLastUtc As DateTime = Date.MinValue
    Private gamerWatchInitLogged As Boolean = False
    Private contextMenu As ContextMenuStrip
    Private computer As LibreHardwareMonitor.Hardware.Computer
    <DllImport("user32.dll", SetLastError:=True, CharSet:=CharSet.Auto)>
    Private Shared Function RegisterWindowMessage(lpString As String) As UInteger
    End Function

    ' --- User32 / DWM importok ---
    <DllImport("user32.dll")>
    Private Shared Function GetForegroundWindow() As IntPtr
    End Function

    <DllImport("user32.dll")>
    Private Shared Function GetWindowRect(hWnd As IntPtr, ByRef lpRect As RECT) As Boolean
    End Function

    <DllImport("user32.dll", SetLastError:=True)>
    Private Shared Function GetWindowLong(hWnd As IntPtr, nIndex As Integer) As Integer
    End Function

    <DllImport("user32.dll")>
    Private Shared Function MonitorFromWindow(hWnd As IntPtr, dwFlags As UInteger) As IntPtr
    End Function

    <DllImport("user32.dll", CharSet:=CharSet.Auto)>
    Private Shared Function GetMonitorInfo(hMonitor As IntPtr, ByRef lpmi As MONITORINFO) As Boolean
    End Function

    <DllImport("dwmapi.dll")>
    Private Shared Function DwmGetWindowAttribute(hWnd As IntPtr, dwAttribute As Integer, ByRef pvAttribute As RECT, ByVal cbAttribute As Integer) As Integer
    End Function

    Private Const GWL_STYLE As Integer = -16
    Private Const WS_VISIBLE As Integer = &H10000000
    Private Const WS_POPUP As Integer = -2147483648 ' &H80000000 megfelelője signedként

    Private Const MONITOR_DEFAULTTONEAREST As UInteger = 2
    Private Const DWMWA_EXTENDED_FRAME_BOUNDS As Integer = 9

    <StructLayout(LayoutKind.Sequential)>
    Private Structure RECT
        Public Left As Integer : Public Top As Integer : Public Right As Integer : Public Bottom As Integer
    End Structure
    <StructLayout(LayoutKind.Sequential)>
    Private Structure MONITORINFO
        Public cbSize As Integer
        Public rcMonitor As RECT
        Public rcWork As RECT
        Public dwFlags As Integer
    End Structure


    Private Function RectWidth(r As RECT) As Integer
        Return r.Right - r.Left
    End Function
    Private Function RectHeight(r As RECT) As Integer
        Return r.Bottom - r.Top
    End Function
    Private Function IsTaskbarAutoHide() As Boolean
        ' egyszerűsített: ha kell, később SHAppBarMessage-szel pontosítható
        Return False
    End Function
    ' Heurisztika: igaz, ha a fókuszban lévő ablak szinte teljesen kitölti a monitort
    Private Function IsFullscreenForegroundApp(Optional fillThreshold As Double = 0.95) As Boolean
        Dim h = GetForegroundWindow()
        If h = IntPtr.Zero Then Return False

        ' látható-e
        Dim st = GetWindowLong(h, GWL_STYLE)
        If (st And WS_VISIBLE) = 0 Then Return False

        ' monitor téglalap
        Dim mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST)
        Dim mi As New MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(MONITORINFO))}
        If Not GetMonitorInfo(mon, mi) Then Return False
        Dim monRect = mi.rcMonitor

        ' ablak kiterjedés – DWM keretpontos (jobb a borderless esetén)
        Dim winRect As RECT
        Dim hr = DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, winRect, Marshal.SizeOf(GetType(RECT)))
        If hr <> 0 Then
            ' ha DWM nem adja, esünk vissza GetWindowRect-re
            If Not GetWindowRect(h, winRect) Then Return False
        End If

        ' kitöltési arány
        Dim areaWin = CDbl(RectWidth(winRect)) * RectHeight(winRect)
        Dim areaMon = CDbl(RectWidth(monRect)) * RectHeight(monRect)
        If areaMon <= 0 Then Return False

        Dim fill = areaWin / areaMon

        ' Klasszikus fullscreennél gyakori a WS_POPUP; nem követelmény, de plusz jel
        Dim popupLike As Boolean = (st And WS_POPUP) = WS_POPUP

        Return (fill >= fillThreshold) OrElse popupLike
    End Function
    Private Function IsTrueFullscreenCurrent() As Boolean
        Dim hwnd = GetForegroundWindow()
        If hwnd = IntPtr.Zero Then Return False

        Dim wr As RECT
        Dim hr = DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, wr, Marshal.SizeOf(GetType(RECT)))
        If hr <> 0 Then
            If Not GetWindowRect(hwnd, wr) Then Return False
        End If

        Dim hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST)
        If hMon = IntPtr.Zero Then Return False
        Dim mi As New MONITORINFO With {.cbSize = Marshal.SizeOf(GetType(MONITORINFO))}
        If Not GetMonitorInfo(hMon, mi) Then Return False

        Dim tol As Integer = 2
        Dim w As Integer = wr.Right - wr.Left, h As Integer = wr.Bottom - wr.Top
        Dim monW As Integer = mi.rcMonitor.Right - mi.rcMonitor.Left
        Dim monH As Integer = mi.rcMonitor.Bottom - mi.rcMonitor.Top
        Dim workW As Integer = mi.rcWork.Right - mi.rcWork.Left
        Dim workH As Integer = mi.rcWork.Bottom - mi.rcWork.Top

        Dim coversMonitor = (Math.Abs(w - monW) <= tol AndAlso Math.Abs(h - monH) <= tol)
        Dim coversWork = (Math.Abs(w - workW) <= tol AndAlso Math.Abs(h - workH) <= tol)
        Dim acceptWorkAsFullscreen = coversWork AndAlso IsTaskbarAutoHide()

        Return coversMonitor OrElse acceptWorkAsFullscreen
    End Function

    Private Function IsTrueFullscreenCurrent(ByRef outTitle As String) As Boolean
        outTitle = Nothing
        Return IsTrueFullscreenCurrent()
    End Function

    Private Const SHOW_MSG_NAME As String = "NAPTEAM_CLIENT_SHOW_DASHBOARD"
    Public Shared Property Current As TrayApp


    ' Tedd be a TrayApp osztályba
    Private Async Sub FrissitsTavsegitsegGomb()
        ' ha már a menü-s verziót használjuk, ide csak átirányítunk
        FrissitsTavsegitsegMenuAsync()
    End Sub



    Private Sub NyitvatartasValtozott_Handler()
        If _uiCtx IsNot Nothing Then
            _uiCtx.Post(
    Sub(state As Object)
        FrissitsTavsegitsegMenuAsync()
    End Sub,
    Nothing)
        Else
            FrissitsTavsegitsegMenuAsync()
        End If
    End Sub

    Private Sub TimerNyitva_Tick(sender As Object, e As EventArgs)
        FrissitsTavsegitsegMenuAsync()
    End Sub

    Private Async Sub FrissitsTavsegitsegMenuAsync()
        Try


            Dim premium As Boolean = PremiumStatus.IsPremium
            Dim elerheto As Boolean = ModNyitvatartas.ChatElerhetoMost()

            If rustDeskMenu Is Nothing Then Exit Sub

            If Not premium Then
                rustDeskMenu.Enabled = False
                rustDeskMenu.ToolTipText = "A távsegítség csak prémium előfizetéssel érhető el."
                rustDeskMenu.Text = "Távoli segítség (Prémium szükséges)"
                Return
            End If

            If elerheto Then
                rustDeskMenu.Enabled = True
                rustDeskMenu.ToolTipText = "Most: ELÉRHETŐ ✅ " & ModNyitvatartas.EmberiStatusz()
                rustDeskMenu.Text = "Távoli segítség (elérhető)"
            Else
                rustDeskMenu.Enabled = False
                Dim kov = ModNyitvatartas.KovetkezoValtas()
                Dim t As String = If(kov.ido.HasValue AndAlso kov.tipus = "nyitás",
                                 $"Következő nyitás: {kov.ido.Value:yyyy.MM.dd. HH:mm}",
                                 "Jelenleg zárva.")
                rustDeskMenu.ToolTipText = t
                rustDeskMenu.Text = "Távoli segítség (zárva)"
            End If

        Catch ex As Exception
            If rustDeskMenu IsNot Nothing Then
                rustDeskMenu.Enabled = False
                rustDeskMenu.ToolTipText = "Nyitvatartás állapot nem elérhető (API hiba)."
                rustDeskMenu.Text = "Távoli segítség (hiba)"
            End If
            Logger.Log("❌ FrissitsTavsegitsegMenuAsync hiba: " & ex.Message)
        End Try
    End Sub


    Private Async Sub EllenorizdFrissitest()
        Try
            Dim aktualVerzio = System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion

            Dim client As New HttpClient()
            Dim jsonUrl = "https://www.nap-team.hu/szerviz-api/frissites/letoltheto_verzio.json"
            Dim verziostr = Await client.GetStringAsync(jsonUrl)
            Logger.Log($"🔎 Frissítés ellenőrzése: Szerver válasz: {verziostr}")

            Dim verziodata = JObject.Parse(verziostr)
            Dim szerverVerzio = verziodata("latest").ToString()
            Dim letoltesUrl = verziodata("download_url").ToString()
            Dim changelog = verziodata("changelog")?.ToString()

            Logger.Log($"⚙️ Aktuális verzió: {aktualVerzio} | Legújabb elérhető: {szerverVerzio}")

            If Version.Parse(szerverVerzio) > Version.Parse(aktualVerzio) Then
                Logger.Log($"🟢 Új verzió érhető el: {szerverVerzio}")

                Dim updateMsg As String =
                $"Újabb verzió érhető el a NAP-TEAM Ügyfélprogramból!{vbCrLf}{vbCrLf}" &
                $"Jelenlegi verziód: {aktualVerzio}{vbCrLf}" &
                $"Elérhető frissítés: {szerverVerzio}{vbCrLf}{vbCrLf}" &
                $"Fontos újdonságok, stabilitási fejlesztések:" & vbCrLf &
                $"{changelog}{vbCrLf}{vbCrLf}" &
                $"A frissítéssel új funkciókat, fejlettebb stabilitást, " &
                $"és biztonsági javításokat kapsz, hogy a program a lehető leggyorsabb és legmegbízhatóbb legyen!{vbCrLf}{vbCrLf}" &
                $"Szeretnéd most letölteni a legfrissebb verziót?"

                If MessageBox.Show(updateMsg, "Frissítés elérhető!", MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then
                    Logger.Log("🚀 Felhasználó elfogadta a frissítést, elindítjuk a letöltést...")

                    ' 1. Letöltés
                    Dim zipPath = Path.Combine(Application.StartupPath, "NapTeamClient_latest.zip")
                    Try
                        Using wc As New Net.WebClient()
                            Await wc.DownloadFileTaskAsync(letoltesUrl, zipPath)
                        End Using
                        Logger.Log($"🔄 Frissítő ZIP letöltve: {zipPath}")

                        ' 2. Updater.exe indítása
                        Dim updaterExe = Path.Combine(Application.StartupPath, "Updater.exe")
                        If Not File.Exists(updaterExe) Then
                            Logger.Log("❌ Updater.exe nem található!")
                            MessageBox.Show("A frissítő modul (Updater.exe) nem található a program mappában! Kérjük, telepítsd újra a programot.", "Frissítés hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                            Return
                        End If
                        Process.Start(updaterExe, $"""{zipPath}""")
                        Logger.Log("🚀 Updater.exe elindítva, főprogram kilép.")
                        Application.Exit()
                    Catch exDl As Exception
                        Logger.Log($"❌ Frissítés letöltési hiba: {exDl.Message}")
                        MessageBox.Show("Hiba történt a frissítő letöltése közben! Próbáld meg később.", "Letöltési hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                    End Try
                Else
                    Logger.Log("❌ Felhasználó most elutasította a frissítést.")
                End If
            Else
                Logger.Log("✅ A kliens naprakész, nem szükséges frissítés.")
            End If
        Catch ex As Exception
            Logger.Log($"❌ Frissítés ellenőrzési hiba: {ex.Message}")
            HibaBejelento.KulddKritikusHibat("Frissítés ellenőrzési hiba: " & ex.Message)

        End Try
    End Sub


    Private Async Function GetLatestUnreadAdminIdAsync() As Task(Of String)
        If Not PremiumStatus.IsPremium OrElse IsChatOpen() Then Return Nothing

        Dim guid As String = Await ClientConfigModule.GetClientIdAsync()
        Dim uzenetek As List(Of Uzenet) = Await HttpService.LekerdezUzenetek(guid)
        If uzenetek Is Nothing OrElse uzenetek.Count = 0 Then Return Nothing

        For Each u In uzenetek
            If String.Equals(u.kuldo, "admin", StringComparison.OrdinalIgnoreCase) Then
                Dim megtekintetlen As Boolean = False
                Dim s As String = If(u.megtekintett IsNot Nothing, u.megtekintett.ToString(), "")
                Dim val As Integer
                If Integer.TryParse(s, val) Then megtekintetlen = (val = 0)

                If megtekintetlen Then
                    ' --- ID biztonságosan ---
                    Dim id As String = Nothing
                    If Not TryGetPropStr(u, "id", id) Then
                        TryGetPropStr(u, "uzenet_id", id)
                    End If

                    ' --- Fallback hash: dátum + üzenetszöveg ---
                    If String.IsNullOrEmpty(id) Then
                        Dim dt As String = Nothing, txt As String = Nothing
                        TryGetPropStr(u, "datum", dt)
                        If Not TryGetPropStr(u, "szoveg", txt) Then
                            TryGetPropStr(u, "uzenet", txt)
                        End If
                        id = $"adm|{If(dt, "")}|{If(txt, "")}".GetHashCode().ToString()
                    End If

                    Return id
                End If
            End If
        Next

        Return Nothing
    End Function




    Private Sub OnReklamFrissult()
        SafeUI(Async Sub()
                   Try
                       EnsureDashboardReady()
                       If dashboardForm IsNot Nothing Then
                           Await dashboardForm.BetoltReklamok(HttpService.Reklam_GetCachePath())
                       End If
                   Catch ex As Exception
                       Logger.Log("❌ OnReklamFrissult hiba: " & ex.Message)
                   End Try
               End Sub)

    End Sub
    Private Function LoadEmbeddedIconByFileName(fileName As String) As Icon
        Try
            Dim asm = Assembly.GetExecutingAssembly()
            Dim hit = asm.GetManifestResourceNames().
                  FirstOrDefault(Function(n) n.EndsWith("." & fileName, StringComparison.OrdinalIgnoreCase))
            If String.IsNullOrEmpty(hit) Then Return Nothing
            ' Csak .ico-t engedjünk:
            If Not hit.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) Then Return Nothing
            Using s = asm.GetManifestResourceStream(hit)
                Return New Icon(s)
            End Using
        Catch
            Return Nothing
        End Try
    End Function
    ' TrayApp.vb (vagy ahol a tray-ikon / Form.Icon készül)
    Private Function GetAppIconSafe(Optional premium As Boolean = False) As Icon
        Try
            Dim ikonPath As String =
            If(premium,
               IO.Path.Combine(Application.StartupPath, "napteam_icon_gold.ico"),
               IO.Path.Combine(Application.StartupPath, "napteam_icon.ico"))

            If IO.File.Exists(ikonPath) Then
                Using fs As New IO.FileStream(ikonPath, IO.FileMode.Open, IO.FileAccess.Read, IO.FileShare.Read)
                    Return New Icon(fs)
                End Using
            End If
        Catch
            ' lenyeljük, visszaesünk
        End Try
        Return SystemIcons.Application
    End Function

    Private Function GetAppIcon(Optional premium As Boolean = False) As Icon
        Dim ico As Icon = Nothing
        If premium Then ico = LoadEmbeddedIconByFileName("napteam_icon_gold.ico")
        If ico Is Nothing Then ico = LoadEmbeddedIconByFileName("napteam_icon.ico")
        If ico IsNot Nothing Then Return ico

        ' Fájlból csak .ico-t engedünk
        Try
            Dim p = Path.Combine(Application.StartupPath, If(premium, "napteam_icon_gold.ico", "napteam_icon.ico"))
            If Not File.Exists(p) Then p = Path.Combine(Application.StartupPath, "napteam_icon.ico")
            If File.Exists(p) AndAlso Path.GetExtension(p).Equals(".ico", StringComparison.OrdinalIgnoreCase) Then
                Using fs As New FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read)
                    Return New Icon(fs)
                End Using
            End If

        Catch
        End Try

        Return SystemIcons.Application
    End Function


    Public Sub New()
        ' --- TRAY IKON (legelsőként) ---
        Dim safeIcon As Icon = Nothing
        Try
            safeIcon = GetAppIcon(PremiumStatus.IsPremium)
        Catch ex As Exception
            Logger.Log("Icon load error: " & ex.ToString())
            safeIcon = Nothing
        End Try
        If safeIcon Is Nothing Then safeIcon = CType(SystemIcons.Application.Clone(), Icon)
        ' saját példány – ne legyen megosztott példány
        safeIcon = CType(safeIcon.Clone(), Icon)

        ' --- MENÜ (ELŐBB a menü, utána a tray ikon!) ---
        Me.contextMenu = New ContextMenuStrip()
        Dim contextMenu = Me.contextMenu
        contextMenu.Items.Add("Kapcsolatfelvétel", Nothing, AddressOf NyisdKapcsolatAblakot)
        contextMenu.Items.Add("Beállítások", Nothing, AddressOf NyisdBeallitasAblakot)

        rustDeskMenu = New ToolStripMenuItem("Távoli segítség (RustDesk)")
        rustDeskMenu.Enabled = PremiumStatus.IsPremium
        rustDeskMenu.ToolTipText = If(rustDeskMenu.Enabled, "", "Ez a funkció csak prémium ügyfélként elérhető.")
        AddHandler rustDeskMenu.MouseEnter,
        Sub(_s, _e)
            If Not rustDeskMenu.Enabled Then
                trayIcon?.ShowBalloonTip(1500, "Prémium funkció",
                                         "Ez a funkció csak prémium ügyfélként elérhető!", ToolTipIcon.Info)
            End If
        End Sub
        contextMenu.Items.Add(rustDeskMenu)
        contextMenu.Items.Add("Kilépés", Nothing, AddressOf ExitApp)

        ' --- EGYETLEN TRAY ICON ---
        trayIcon = New NotifyIcon()
        With trayIcon
            .Icon = safeIcon
            .Visible = True
            .Text = If(PremiumStatus.IsPremium,
                   "NAP-TEAM Ügyfélprogram (Prémium)",
                   "NAP-TEAM Ügyfélprogram")
            .ContextMenuStrip = contextMenu
        End With
        AddHandler trayIcon.DoubleClick, AddressOf TrayIcon_DoubleClick
        AddHandler trayIcon.BalloonTipClicked, AddressOf BuborekKlikk

        ' --- Induló log + singleton jelzés ---
        Logger.Log("▶ Cache útvonal (gépek/reklám – EXE): " & HttpService.Reklam_GetCachePath())
        Current = Me

        ' --- Egyedi üzenet regisztrálása és rejtett ablak létrehozása ---
        Dim msgId As UInteger = RegisterWindowMessage(SHOW_MSG_NAME)
        _msgWindow = New SingleInstanceMsgWindow(msgId, Sub()
                                                            Try
                                                                SafeUI(Sub()
                                                                           EnsureDashboardReady()
                                                                           If dashboardForm IsNot Nothing Then
                                                                               If dashboardForm.WindowState = FormWindowState.Minimized Then
                                                                                   dashboardForm.WindowState = FormWindowState.Normal
                                                                               End If
                                                                               dashboardForm.Activate()
                                                                               dashboardForm.BringToFront()
                                                                           End If
                                                                       End Sub)
                                                            Catch
                                                            End Try
                                                        End Sub)

        _uiCtx = SynchronizationContext.Current

        ' --- Frissítés ellenőrzése (nem blokkolja az UI-t) ---
        EllenorizdFrissitest()

        ' --- UI-invoker rejtett Control ---
        Me.uiInvoker.CreateControl()

        ' --- REKLÁM LISTA: induláskori cache + auto-refresh + UI esemény ---
        AddHandler HttpService.ReklamFrissult, AddressOf OnReklamFrissult

        ' 1) UI AZONNAL – dashboard példányosítása, akár üres listával is
        SafeUI(Async Sub()
                   EnsureDashboardReady()
                   Try
                       If dashboardForm IsNot Nothing Then
                           Await dashboardForm.BetoltReklamok(HttpService.Reklam_GetCachePath())
                       End If
                   Catch
                   End Try
               End Sub)

        ' 2) háttérben reklám-ensure TIMEOUT-tal (pl. 3 mp)
        Task.Run(Async Function()
                     Try
                         Dim ensureTask = HttpService.Reklam_EnsureAtStartupAsync()
                         Dim done = (Await Task.WhenAny(ensureTask, Task.Delay(3000))) Is ensureTask
                         If Not done Then
                             Logger.Log("⏳ Reklám ensure timeout – UI megy tovább, frissítés később.")
                         End If

                         ' akár volt változás, akár nem: kérjük a cache-t újra kirajzolásra
                         SafeUI(Sub()
                                    Try
                                        EnsureDashboardReady()
                                        dashboardForm?.BetoltReklamok(HttpService.Reklam_GetCachePath())
                                    Catch ex As Exception
                                        Logger.Log("⚠️ BetoltReklamok (ensure után) hiba: " & ex.Message)
                                    End Try
                                End Sub)

                         ' 3) ütemezett automatikus frissítés
                         Try
                             HttpService.Reklam_StartAutoRefresh(30)
                         Catch ex As Exception
                             Logger.Log("⚠️ Reklám auto-refresh indítás hiba: " & ex.Message)
                         End Try
                     Catch ex As Exception
                         Logger.Log("❌ Reklám ensure futtatási hiba: " & ex.Message)
                     End Try
                 End Function)

        ' --- LibreHardwareMonitor inicializálása (lépcsőzetes, WMI-hiba ellenálló) ---
        Try
            Logger.Log("🔧 LHM inicializálás indul")

            ' első kör – teljes készlet (akku nélkül, ha akarod)
            Dim comp = LhmHost.Computer      ' singleton + safe Open() a LhmHost-ban
            Me.computer = comp

            Logger.Log("🟡 Computer.Open() 1. próba...")
            computer.Open()
            Logger.Log("🟢 LHM megnyílt (teljes/szokásos mód).")

        Catch mex As System.Management.ManagementException
            Logger.Log($"⚠️ WMI kivétel: {mex.Message} → Szűkítés CPU+GPU-ra")

            Try : LhmHost.Shutdown() : Catch : End Try   ' óvatosan zárjuk a régi példányt

            Dim slim = New LhmComputer With {.IsCpuEnabled = True, .IsGpuEnabled = True}
            Try
                slim.Open()
                LhmHost.Publish(slim, disposeOld:=True) ' legyen az új a publikus
                Me.computer = slim
                Logger.Log("🟢 LHM megnyílt szűkített módban (CPU+GPU).")
            Catch exOpen As Exception
                Logger.Log("❌ Szűkített Open hiba: " & exOpen.Message)
            End Try

        Catch ex As Exception
            Logger.Log("❌ LHM inicializálási hiba: " & ex.ToString())
        End Try


        ' Ha megnyílt, egyszeri frissítés + kis türelem, majd prewarm és publish
        If computer IsNot Nothing Then
            Try
                Dim visitor As New UpdateVisitor()
                computer.Accept(visitor)
                Threading.Thread.Sleep(150)

                Logger.Log("🔧 LHM headless előmelegítés indul (2s)")
                PrewarmLhmBlocking(computer, 2000)
                Logger.Log("✅ LHM előmelegítés kész")

                LhmHost.Publish(computer)
                lhmComputer = computer   ' ha máshol lhmComputer-re hivatkozol
                Logger.Log("✔ LibreHardwareMonitor inicializálva (prewarm után).")
            Catch ex As Exception
                Logger.Log("⚠️ LHM előmelegítés/publish hiba: " & ex.Message)
            End Try
        Else
            Logger.Log("❌ LHM nincs megnyitva – szenzorok nem elérhetők.")
        End If

        ' --- Akkumulátor detektálás és (ha lehet) bekapcsolás ---
        Task.Run(Sub()
                     Try
                         If DetectBatteryPresence() Then
                             Logger.Log("🔋 Akkumulátor észlelve – LHM újranyitása akku szenzorral.")

                             ' régi példány lezárása
                             Try : computer?.Close() : Catch : End Try

                             ' új példány: akku engedélyezve
                             Dim newComp As New LibreHardwareMonitor.Hardware.Computer() With {
                        .IsCpuEnabled = True,
                        .IsGpuEnabled = True,
                        .IsMotherboardEnabled = True,
                        .IsMemoryEnabled = True,
                        .IsStorageEnabled = True,
                        .IsNetworkEnabled = True,
                        .IsControllerEnabled = False,
                        .IsBatteryEnabled = True
                    }

                             Try
                                 newComp.Open()

                                 ' egyszeri frissítés + előmelegítés
                                 Try
                                     Dim visitor As New UpdateVisitor()
                                     newComp.Accept(visitor)
                                     Threading.Thread.Sleep(150)
                                 Catch
                                 End Try

                                 PrewarmLhmBlocking(newComp, 2000)
                                 Logger.Log("✅ LHM újranyitva (akkuval).")

                                 ' publikusvá tesszük
                                 ' ...
                                 LhmHost.Publish(newComp)
                                 computer = newComp
                                 lhmComputer = newComp

                                 ' ✅ TemperatureMonitor csak EGYSZER, biztonságosan:
                                 Try
                                     If temperatureMonitor IsNot Nothing Then
                                         Try : temperatureMonitor.StopMonitoring() : Catch : End Try
                                     End If
                                     temperatureMonitor = New TemperatureMonitor(computer, trayIcon)
                                     temperatureMonitor.StartMonitoring()
                                     Logger.Log("🌡️ TemperatureMonitor újraindítva (akku szenzorral).")
                                 Catch exTM As Exception
                                     Logger.Log("⚠️ TemperatureMonitor újraindítás hiba: " & exTM.Message)
                                 End Try


                             Catch exOpen As Exception
                                 Logger.Log("❌ Akkuval nyitás sikertelen: " & exOpen.Message)
                                 Try : newComp.Close() : Catch : End Try
                             End Try
                         Else
                             Logger.Log("ℹ️ Akkumulátor nem észlelhető ezen a gépen (vagy WMI hiányos).")
                         End If
                     Catch ex As Exception
                         Logger.Log("❌ DetectBatteryPresence futási hiba: " & ex.Message)
                     End Try
                 End Sub)
        ' --- Hőmérsékletfigyelő ---
        temperatureMonitor = New TemperatureMonitor(computer, trayIcon)
        Try
            temperatureMonitor.StartMonitoring()
            Logger.Log("🌡️ TemperatureMonitor elindítva.")
        Catch ex As Exception
            Logger.Log("❌ TemperatureMonitor StartMonitoring hiba: " & ex.Message)
        End Try

        ' --- Ping timer ---
        pingTimer = New System.Windows.Forms.Timer() With {.Interval = pingIntervalDefault}
        AddHandler pingTimer.Tick, AddressOf pingTimer_Tick
        pingTimer.Start()
        Logger.Log("⏱️ Ping timer elindítva.")

        ' --- Késleltetett Info ablak ---
        delayedStartTimer = New System.Windows.Forms.Timer() With {.Interval = 2000}
        AddHandler delayedStartTimer.Tick, AddressOf DelayedStartTimer_Tick
        delayedStartTimer.Start()
        Logger.Log("▶ delayedStartTimer elindítva (2 mp).")

        ' --- Első ping azonnal ---
        Try : ElsoPingInditas() : Catch : End Try

        ' --- Dinamikus háttér CPU figyelő + Gamer mód őr csak egyszer ---
        If gamerWatchTimer Is Nothing Then
            gamerWatchTimer = New System.Windows.Forms.Timer() With {.Interval = 15000}
            AddHandler gamerWatchTimer.Tick, AddressOf GamerWatchTimer_Tick
            gamerWatchTimer.Start()
            Logger.Log("🎮 Gamer mód őr + dinamikus CPU figyelő elindítva (15s).")

            If Not gamerWatchInitLogged Then
                gamerWatchInitLogged = True
                SafeUI(Sub()
                           UserLogService.Update("🎮 Gamer mód figyelése aktív – teljes képernyős játék érzékelés indul.", Color.LightGray)
                       End Sub)
            End If
        End If

        ' --- Diagnosztika init (a futó computer példánnyal) ---
        DiagnosticsRunner.Init(
        comp:=computer,
        pauseTemp:=Sub()
                       Try
                           TempMon?.StopMonitoring()
                       Catch
                       End Try
                   End Sub,
        resumeTemp:=Sub()
                        Try
                            TempMon?.StartMonitoring()
                        Catch
                        End Try
                    End Sub
    )

        ' --- Automatikus indítás ---
        RegisterAutostart()

        ' --- Aktiválás + prémium státusz lekérés (nem blokkoljuk az UI-t) ---
        Task.Run(Async Function()
                     Try
                         UserLogService.Update("🔍 Felhasználó azonosítása folyamatban...", Color.LightGray)

                         Dim ok = Await InitClientByMacOrPromptUserAsync()
                         If Not ok Then
                             UserLogService.Update("❌ Azonosítás sikertelen – a program bezár.", Color.IndianRed)
                             SafeUI(Sub() Application.Exit())
                             Return
                         End If

                         UserLogService.Update("🔄 Prémium státusz ellenőrzése...", Color.LightGray)
                         Await FrissitsPremiumAdatokatAsync()
                         ' ➜ Induláskori egyszeri feltöltés (időzítő nélkül)
                         KickOffSystemProfileSendOnce(force:=True)

                         SafeUI(Sub()
                                    If trayIcon IsNot Nothing Then
                                        trayIcon.Text = If(PremiumStatus.IsPremium,
                                                       "NAP-TEAM Ügyfélprogram (Prémium)",
                                                       "NAP-TEAM Ügyfélprogram")
                                    End If

                                    FrissitsRustDeskMenu()

                                    If PremiumStatus.IsPremium Then
                                        UserLogService.Update("✅ Prémium funkciók aktiválva", Color.LightGreen)

                                        If timerHatterszerviz Is Nothing Then
                                            timerHatterszerviz = New System.Windows.Forms.Timer() With {.Interval = 10 * 60 * 1000}
                                            AddHandler timerHatterszerviz.Tick, AddressOf FuttassHatterszervizEllenorzest
                                            timerHatterszerviz.Start()
                                            Logger.Log("🛠️ Háttérszerviz-ellenőrzés prémiumként elindítva.")
                                        End If

                                        If diagnosztikaTimer Is Nothing Then
                                            diagnosztikaTimer = New System.Windows.Forms.Timer() With {.Interval = 10 * 60 * 1000}
                                            AddHandler diagnosztikaTimer.Tick, AddressOf DiagnosztikaTimer_Tick
                                            diagnosztikaTimer.Start()
                                            Logger.Log("🔎 Diagnosztika timer prémiumként elindítva.")
                                        End If

                                        If browserCheckTimer Is Nothing Then
                                            browserCheckTimer = New System.Windows.Forms.Timer() With {.Interval = 15 * 60 * 1000}
                                            AddHandler browserCheckTimer.Tick, AddressOf BrowserCheckTimer_Tick
                                            browserCheckTimer.Start()
                                            Logger.Log("🌐 Böngészőfigyelés timer prémiumként elindítva.")
                                        End If

                                        If chatTimer Is Nothing Then
                                            chatTimer = New System.Windows.Forms.Timer() With {.Interval = 60 * 1000}
                                            AddHandler chatTimer.Tick, AddressOf chatTimer_Tick
                                            chatTimer.Start()
                                            Logger.Log("💬 Chat timer elindítva – admin üzenetek figyelése (prémium).")
                                        End If
                                    Else
                                        UserLogService.Update("ℹ️ Alapfunkciós verzió fut – prémium opciók nem érhetők el", Color.Gray)
                                        Logger.Log("ℹ️ Alap ügyfél – prémium timerek nem indulnak.")
                                    End If
                                End Sub)
                     Catch ex As Exception
                         Logger.Log("❌ Aktiválás/prémium init hiba: " & ex.Message)
                         UserLogService.Update("❌ Indítás közbeni hiba – a program leáll", Color.Red)
                         SafeUI(Sub() Application.Exit())
                     End Try
                 End Function)

        ' --- Lassulás detektor ---
        slowdown = New SlowdownDetector()
        AddHandler slowdown.OnSlowdownDetected,
        Async Sub(reason As String, details As String)
            Try
                Logger.Log($"⚠️ {reason} – {details}")
                ShowBalloon("Rendszer lassulást észleltünk", details, ToolTipIcon.Warning)
                SafeUI(Sub()
                           Try
                               UpdateDashboardWarning("Figyelmeztetés: " & details, False)
                           Catch
                           End Try
                       End Sub)

                If PremiumStatus.IsPremium Then
                    Dim cpuNow As Single = 0
                    Try : cpuNow = GetCurrentCpuUsage() : Catch : End Try

                    If cpuNow < 20 AndAlso Not HardwareSync.IsDiagRunning() Then
                        Logger.Log($"🧪 Automatikus diagnosztika indul (CPU {cpuNow:0.0}%)")
                        Try
                            Await DiagnosticsRunner.RunAsync("slowdown-auto")
                        Catch ex As Exception
                            Logger.Log("❌ Auto diag hiba: " & ex.Message)
                        End Try
                    Else
                        Logger.Log($"⏸ Diagnosztika halasztva (CPU {cpuNow:0.0}% vagy diag fut).")
                    End If
                End If

                Try
                    Dim mac = NetworkHelper.GetPrimaryMacAddress()
                    ModDiagnosztika.MentsKritikusHibakatSzerverre(
                        New List(Of String) From {$"Lassulás: {details}"}, mac)
                Catch
                End Try

            Catch ex As Exception
                Logger.Log("❌ Slowdown handler hiba: " & ex.Message)
            End Try
        End Sub

        slowdown.Start()
        Logger.Log("🟢 SlowdownDetector elindítva.")

        ' Nyitvatartás esemény
        AddHandler ModNyitvatartas.NyitvatartasValtozott, AddressOf NyitvatartasValtozott_Handler

        ' 5 percenkénti frissítés
        _timerNyitva.Interval = 5 * 60 * 1000
        AddHandler _timerNyitva.Tick, AddressOf TimerNyitva_Tick
        _timerNyitva.Start()

        ' Első állapotfrissítés
        FrissitsTavsegitsegMenuAsync()
    End Sub
    Private Function DetectBatteryPresence() As Boolean
        ' 1) Gyors UI API (nem dob WMI hibát)
        Try
            Dim s = System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus

            If (s And BatteryChargeStatus.NoSystemBattery) = 0 Then
                ' van rendszer szerinti akku
                Return True
            End If
        Catch
            ' semmi
        End Try

        ' 2) WMI próba – ez néha dobhat Invalid class-t asztali gépen
        Try
            Using searcher As New ManagementObjectSearcher("root\CIMV2", "SELECT * FROM Win32_Battery")
                Using results = searcher.Get()
                    If results IsNot Nothing AndAlso results.Count > 0 Then
                        Return True
                    End If
                End Using
            End Using
        Catch mex As ManagementException
            Logger.Log("⚠️ WMI (Win32_Battery) kivétel: " & mex.Message)
            ' Invalid class → hagyjuk false-on
        Catch
            ' egyéb hiba: hagyjuk false-on
        End Try

        Return False
    End Function

    Private Sub UpdateAllSensors(comp As LhmComputer)
        For Each hw In comp.Hardware
            UpdateHwRecursive(hw)
        Next
    End Sub

    Private Sub UpdateHwRecursive(hw As IHardware)
        Try : hw.Update() : Catch : End Try
        For Each sh In hw.SubHardware
            UpdateHwRecursive(sh)
        Next
    End Sub
    Private Sub DumpCpuTempsOnce(comp As LhmComputer)
        For Each hw In comp.Hardware
            If hw.HardwareType = HardwareType.Cpu Then
                hw.Update()
                For Each s In hw.Sensors
                    If s.SensorType = SensorType.Temperature AndAlso s.Value.HasValue Then
                        Logger.Log($"CPU szenzor: {s.Name} = {s.Value:0.0} °C")
                    End If
                Next
            End If
        Next
    End Sub



    Private Sub DumpCpuTempSensorsOnce(comp As LibreHardwareMonitor.Hardware.Computer)
        Static done As Boolean
        If done OrElse comp Is Nothing Then Exit Sub
        done = True

        Try
            For Each hw In comp.Hardware
                If hw.HardwareType = LibreHardwareMonitor.Hardware.HardwareType.Cpu Then
                    Try : hw.Update() : Catch : End Try
                    For Each s In hw.Sensors
                        If s.SensorType = LibreHardwareMonitor.Hardware.SensorType.Temperature Then
                            Logger.Log($"[CPU TEMP SENSOR] {hw.Name} / {s.Name}: " &
                                   If(s.Value.HasValue, s.Value.Value.ToString("0.0") & " °C", "n/a"))
                        End If
                    Next
                End If
            Next
        Catch ex As Exception
            Logger.Log("⚠ DumpCpuTempSensorsOnce hiba: " & ex.Message)
        End Try
    End Sub

    Private Sub DelayedStartTimer_Tick(sender As Object, e As EventArgs)
        Dim t As System.Windows.Forms.Timer = TryCast(sender, System.Windows.Forms.Timer)
        If t IsNot Nothing Then t.Stop() : t.Dispose()

        ' Nem blokkoljuk az UI-t
        Task.Run(Async Function() As Task
                     Try
                         Logger.Log("⏳ InditasUtanAsync start (bg)")
                         Await InditasUtanAsync().ConfigureAwait(False)
                         Logger.Log("✅ InditasUtanAsync end (bg)")
                     Catch ex As Exception
                         Logger.Log("❌ InditasUtanAsync hiba: " & ex.Message)
                     End Try
                 End Function)
    End Sub


    Private Sub KickOffSystemProfileSendOnce(Optional force As Boolean = False)
        If Not force Then
            If sentProfileOnce Then Exit Sub
            sentProfileOnce = True
        End If

        Task.Run(Sub()
                     Try
                         ' Ha van saját net-check függvényed, hívd meg (különben el is hagyható)
                         If Not VanInternetKapcsolat() Then
                             Logger.Log("ℹ SystemProfile: nincs internet, kihagyva.")
                             Exit Sub
                         End If

                         ' LHM kapu (ha van nálad ilyen szinkronizáció)
                         If HardwareSync.TryEnterLhmGate(3000) Then
                             Try
                                 Logger.Log("▶ SystemProfile küldés indul…")
                                 Dim ok = ModSystemProfile.TrySendSystemProfile(computer).GetAwaiter().GetResult()
                                 Logger.Log(If(ok, "✔ SystemProfile elküldve (startup).", "⚠ Nem sikerült SystemProfile-t küldeni (startup)."))
                             Finally
                                 HardwareSync.ExitLhmGate()
                             End Try
                         Else
                             Logger.Log("⚠ SystemProfile: LHM gate foglalt, kihagyva.")
                         End If
                     Catch ex As Exception
                         Logger.Log("❌ SystemProfile hiba: " & ex.Message)
                     End Try
                 End Sub)
    End Sub






    Private Sub SafeUI(action As System.Windows.Forms.MethodInvoker)
        Try
            If uiInvoker IsNot Nothing AndAlso Not uiInvoker.IsHandleCreated Then
                uiInvoker.CreateControl()
            End If
            If uiInvoker IsNot Nothing AndAlso uiInvoker.IsHandleCreated Then
                uiInvoker.BeginInvoke(action)
            End If
        Catch ex As Exception
            Logger.Log("❌ SafeUI hiba: " & ex.Message)
        End Try
    End Sub
    Public ReadOnly Property TempMon As TemperatureMonitor
        Get
            Return temperatureMonitor
        End Get
    End Property
    Private Sub SetChatTimerInterval(ms As Integer, Optional reason As String = "")
        Dim rnd As New Random()
        Dim jitter As Double = 0.9 + (rnd.NextDouble() * 0.2) ' ±10%
        chatCurrentInterval = CInt(Math.Max(chatMinInterval, Math.Min(ms, chatMaxIntervalError)) * jitter)
        If chatTimer IsNot Nothing Then chatTimer.Interval = chatCurrentInterval
        If Not String.IsNullOrEmpty(reason) Then
            Logger.Log($"💬 Chat timer új intervallum: {chatCurrentInterval} ms ({reason})")
        End If
    End Sub
    Private Async Sub ElsoPingInditas()
        Try
            Logger.Log("🚀 Azonnali első ping indul")
            Await pingTimer_Tick(Nothing, Nothing)
        Catch ex As Exception
            Logger.Log("❌ ElsoPingInditas hiba: " & ex.Message)
        End Try
    End Sub


    Public Sub EllenorizdIndulaskor()
        ' 🌐 Internetkapcsolat
        If Not VanInternetKapcsolat() Then
            Logger.LogSync("❌ Nincs internetkapcsolat – a program leáll.")
            MessageBox.Show("A program csak aktív internetkapcsolattal indítható!",
                        "Nincs internetkapcsolat", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Application.Exit()
            Exit Sub
        Else
            Logger.LogSync("✅ Internetkapcsolat rendben – indulás folytatódik.")
        End If

        ' Aktiváltság ellenőrzése (MAC alapján)
        Dim checkTask = InitClientByMacOrPromptUserAsync()
        checkTask.Wait()
        If Not checkTask.Result Then
            MessageBox.Show("A gép még nincs aktiválva. Kérjük, próbálja újra később!",
                        "Aktiválás szükséges", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Logger.LogSync("❌ Aktiválás nem sikerült – kilépés.")
            Application.Exit()
            Exit Sub
        End If
    End Sub

    Private Async Function InditasUtanAsync() As Task
        ' 1) UI csak SafeUI-ban
        SafeUI(Sub()
                   Try
                       infoForm = New FormRendszerInfo(lhmComputer) With {
                       .Opacity = 0.0R, .ShowInTaskbar = False, .StartPosition = FormStartPosition.Manual
                   }
                       infoForm.Show()    ' NEM modal!
                   Catch ex As Exception
                       Logger.Log("❌ InfoForm show: " & ex.Message)
                   End Try
               End Sub)

        ' 2) várakozás UI-blokkolás nélkül
        Await Task.Delay(3000).ConfigureAwait(False)

        ' 3) bezárás UI-n
        SafeUI(Sub()
                   Try
                       If infoForm IsNot Nothing AndAlso Not infoForm.IsDisposed Then
                           infoForm.Close()
                           infoForm.Dispose()
                       End If
                       infoForm = Nothing
                   Catch ex As Exception
                       Logger.Log("❌ InfoForm close: " & ex.Message)
                   End Try
               End Sub)
    End Function
    Public Shared Async Sub FuttassHatterszervizEllenorzest(sender As Object, e As EventArgs)
        ' reentrancia/cooldown
        If Interlocked.Exchange(_bgCheckRunning, 1) = 1 Then Exit Sub
        If DateTime.UtcNow - _bgCheckLastUtc < TimeSpan.FromSeconds(30) Then
            Interlocked.Exchange(_bgCheckRunning, 0)
            Exit Sub
        End If
        _bgCheckLastUtc = DateTime.UtcNow
        Try
            UserLogService.Update("🛠️ Háttérkarbantartás ellenőrzése elindult...", Color.Orange)

            ' Ha diagnosztika fut, ezt most kihagyjuk (ütközés elkerülése)
            If HardwareSync.IsDiagRunning() Then
                Logger.Log("🟡 [Háttér] Diagnosztika fut – ellenőrzés kihagyva.")
                UserLogService.Update("⏸ Diagnosztika éppen fut – ellenőrzés elhalasztva.", Color.Gray)
                Return
            End If

            ' --- Segédfüggvény ballon értesítéshez ---
            Dim ShowBall As Action(Of String, String, ToolTipIcon) =
            Sub(title As String, text As String, icon As ToolTipIcon)
                Dim ta = TrayApp.Current
                If ta IsNot Nothing Then
                    ta.ShowBalloon(title, text, icon)
                Else
                    Logger.Log($"🔔 (Nincs tray) {title} - {text}")
                End If
            End Sub

            Dim figyeltAdatok As New List(Of String)
            Dim isPremium As Boolean = PremiumStatus.IsPremium
            Dim azonosito As String = Await ClientConfigModule.GetClientIdAsync()

            Dim comp As LhmComputer = LhmHost.Computer
            If comp Is Nothing Then
                Logger.Log("⚠ [Háttér] LHM még nincs inicializálva (LhmHost.Current = Nothing).")
                UserLogService.Update("⚠ Nincs elérhető hardverfigyelő – háttérvizsgálat kihagyva.", Color.DarkGray)
                Return
            End If

            ' Lokális gyűjtők
            Dim cpuTemps As New List(Of Double)()
            Dim storageTemps As New List(Of Tuple(Of String, Double))()
            Dim premiumLevels As New List(Of Tuple(Of String, String, Double))()

            ' LOCK és értékek lekérése
            Dim readOk As Boolean = HardwareSync.TryWithLhmLock(
            Sub()
                If comp.Hardware Is Nothing OrElse comp.Hardware.Count = 0 Then Exit Sub

                For Each hw In comp.Hardware
                    If hw Is Nothing Then Continue For
                    Try : hw.Update() : Catch : Continue For : End Try
                    If hw.Sensors Is Nothing Then Continue For

                    For Each s In hw.Sensors
                        If s Is Nothing Then Continue For
                        Dim hasVal As Boolean = False
                        Try : hasVal = s.Value.HasValue : Catch : hasVal = False : End Try
                        If Not hasVal Then Continue For

                        Dim v As Double
                        Try : v = s.Value.Value : Catch : Continue For : End Try

                        ' --- Értékgyűjtés ---
                        If s.SensorType = SensorType.Temperature Then
                            If hw.HardwareType = HardwareType.Cpu Then
                                cpuTemps.Add(v)
                            ElseIf hw.HardwareType = HardwareType.Storage Then
                                storageTemps.Add(Tuple.Create(hw.Name, v))
                            End If
                        End If

                        ' --- Prémium extra szenzorok ---
                        If isPremium Then
                            Dim sname = s.Name.ToLowerInvariant()
                            If sname.Contains("wear") OrElse sname.Contains("remaining") OrElse
                               sname.Contains("reallocated") OrElse sname.Contains("uncorrectable") Then
                                premiumLevels.Add(Tuple.Create(hw.Name, s.Name, v))
                            End If
                        End If
                    Next

                    ' Al-hardware bejárás (ha van)
                    If hw.SubHardware IsNot Nothing Then
                        For Each sh In hw.SubHardware
                            If sh Is Nothing Then Continue For
                            SafeUpdateHwRecursive(sh) ' nem módosít listát
                        Next
                    End If
                Next
            End Sub, 1500)

            If Not readOk Then
                Logger.Log("🟡 [Háttér] LHM foglalt – ellenőrzés most kihagyva.")
                UserLogService.Update("⏸ Hardverfigyelő foglalt – háttérvizsgálat kihagyva.", Color.Gray)
                Return
            End If

            ' Értékelés
            For Each t In cpuTemps
                figyeltAdatok.Add($"CPU hőmérséklet: {t:0} °C")
                If t >= 80 Then
                    Dim uzenet = $"CPU túlmelegedés: {t:0} °C"
                    Logger.Log("⚠ [Háttér] " & uzenet)
                    ShowBall("⚠ CPU túlmelegedés", $"A processzor elérte a {t:0} °C-ot!", ToolTipIcon.Warning)
                    HangjelzesManager.JatszdLeHangjelzest(True)
                    ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {uzenet}, azonosito)
                End If
            Next

            For Each st In storageTemps
                figyeltAdatok.Add($"Tároló ({st.Item1}) hőmérséklet: {st.Item2:0} °C")
                If st.Item2 >= 55 Then
                    Dim uzenet = $"Tároló túlmelegedés: {st.Item1} = {st.Item2:0} °C"
                    Logger.Log("⚠ [Háttér] " & uzenet)
                    ShowBall("⚠ Tároló túlmelegedés", uzenet, ToolTipIcon.Warning)
                    HangjelzesManager.JatszdLeHangjelzest(True)
                    ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {uzenet}, azonosito)
                End If
            Next

            If isPremium Then
                For Each lvl In premiumLevels
                    Dim hwName = lvl.Item1
                    Dim sName = lvl.Item2
                    Dim val = lvl.Item3
                    Dim adat = $"{hwName} – {sName}: {val}"
                    figyeltAdatok.Add(adat)

                    Dim nl = sName.ToLowerInvariant()
                    If (nl.Contains("wear") OrElse nl.Contains("remaining")) AndAlso val < 20 Then
                        Dim uzenet = $"SSD elhasználódás: {adat}"
                        Logger.Log("⚠ [Prémium] " & uzenet)
                        ShowBall("⚠ SSD elhasználódás", adat, ToolTipIcon.Warning)
                        HangjelzesManager.JatszdLeHangjelzest(True)
                        ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {uzenet}, azonosito)
                    End If
                    If (nl.Contains("reallocated") OrElse nl.Contains("uncorrectable")) AndAlso val > 0 Then
                        Dim uzenet = $"SMART hiba: {adat}"
                        Logger.Log("⚠ [Prémium] " & uzenet)
                        ShowBall("⚠ SMART hiba", adat, ToolTipIcon.Error)
                        HangjelzesManager.JatszdLeHangjelzest(True)
                        ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {uzenet}, azonosito)
                    End If
                Next
            End If

            ' DriveInfo
            For Each d In DriveInfo.GetDrives()
                If d.IsReady AndAlso d.DriveType = DriveType.Fixed Then
                    Dim szabad As Double = d.AvailableFreeSpace / d.TotalSize * 100.0
                    figyeltAdatok.Add($"Meghajtó {d.Name} – Szabad hely: {szabad:0.0}%")
                    If szabad < 10 Then
                        Dim uzenet = $"Kevés tárhely: {d.Name} – {szabad:0.0}%"
                        Logger.Log("⚠ [Háttér] " & uzenet)
                        ShowBall("⚠ Kevés tárhely", uzenet, ToolTipIcon.Warning)
                        HangjelzesManager.JatszdLeHangjelzest(True)
                        ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {uzenet}, azonosito)
                    End If
                End If
            Next

            ' Összegzés
            If figyeltAdatok.Count > 0 Then
                Logger.Log("ℹ [Háttér] Ellenőrzés futott. Adatok: " & String.Join(" | ", figyeltAdatok))

                Dim homerseklet = cpuTemps.DefaultIfEmpty(0).Max()
                Dim ssdOk = (premiumLevels.Count = 0).ToString()
                UserLogService.Update($"🌡 CPU: {homerseklet:0.0} °C  |  SSD: {(If(ssdOk = "True", "OK", "⚠️ Ellenőrizendő"))}", Color.LightGreen)
            Else
                Logger.Log("ℹ [Háttér] Ellenőrzés futott. (Nem álltak rendelkezésre szenzoradatok vagy az LHM foglalt volt.)")
                UserLogService.Update("ℹ️ Háttérkarbantartás lefutott, de nem volt érdemi adat.", Color.Gray)
            End If

        Catch ex As Exception
            Logger.Log("❌ [Háttér] Hiba háttérellenőrzés közben: " & ex.Message)
            UserLogService.Update("❌ Hiba a háttérkarbantartás közben!", Color.IndianRed)
        End Try

    End Sub



    ' TrayApp osztályban (NEM Shared), pl. a többi segédfüggvény mellé:

    Private Async Function LhmPrewarmAsync(comp As LhmComputer, Optional passes As Integer = 3) As Task
        If comp Is Nothing Then Return

        ' több átmenet: néhányszor végigmegyünk rajta, rövid szünettel
        For i = 1 To passes
            Dim ok = HardwareSync.TryWithLhmLock(
            Sub()
                Try
                    SafeUpdateHwRecursive(comp.Hardware)
                Catch ex As Exception
                    Logger.Log($"⚠️ LHM prewarm pass#{i} exception: {ex.Message}")
                End Try
            End Sub, 3000)
            If Not ok Then
                Logger.Log($"🟡 LHM prewarm pass#{i}: LHM foglalt (timeout)")
            End If
            Await Task.Delay(250).ConfigureAwait(False)
        Next

        Logger.Log("✅ LHM headless előmelegítés kész")
    End Function

    ' Bejárjuk az egész hardverfát, Update + érzékeny Value olvasás
    Private Sub SafeUpdateHwRecursive(hwList As IEnumerable(Of IHardware))
        If hwList Is Nothing Then Exit Sub
        For Each hw In hwList
            If hw Is Nothing Then Continue For

            Try
                hw.Update()
            Catch ex As Exception
                Logger.Log($"❌ LHM update hiba: {ex.Message} | {hw.Name} ({hw.HardwareType})")
            End Try

            ' Szenzorok „megérintése” – NRE-k ignorálása
            If hw.Sensors IsNot Nothing Then
                For Each s In hw.Sensors
                    Try
                        If s Is Nothing Then Continue For
                        Dim hasVal As Boolean = False
                        Try
                            hasVal = s.Value.HasValue
                        Catch
                            ' néhány provider itt dob – hagyjuk
                        End Try

                        If hasVal Then
                            ' VB-ben ne használj „Dim _ = …”-t → "Identifier expected"!
                            ' csak „megérintjük” az értéket:
                            Dim dummy As Double = s.Value.Value
                        End If
                    Catch
                        ' szenzor-specifikus hiba – lépjünk tovább
                    End Try
                Next
            End If

            ' Al-hardverek rekurzívan
            If hw.SubHardware IsNot Nothing AndAlso hw.SubHardware.Length > 0 Then
                SafeUpdateHwRecursive(hw.SubHardware)
            End If
        Next
    End Sub






    Private Async Sub BrowserCheckTimer_Tick(sender As Object, e As EventArgs)
        If Not Threading.Monitor.TryEnter(browserTickGate) Then Return
        Try
            ' ha gép terhelt: finoman kihagyjuk
            If GépTerhelt() Then Return

            ' egyszerre csak egy „heavy” művelet fusson
            If Not Await HeavyOps.WaitAsync(0) Then
                Logger.Log("🟡 Böngésző-scan kihagyva: HeavyOps foglalt.")
                Return
            End If

            Try
                If Await BrowserCheckModule.VanGyanusBovitmenyVagyReklamAsync() Then
                    Logger.Log("🕒 Böngésző ellenőrzés fut: " & DateTime.Now)
                    ShowBalloon("Böngésző figyelmeztetés",
                            "Gyanús böngésző bővítményt vagy reklámot észleltünk. Kattints ide, ha szeretnél szerviz segítséget!",
                            ToolTipIcon.Warning)
                    UserLogService.UserWarn("Gyanús böngésző-bővítményt észleltünk – javasolt ellenőrzés.")
                End If
            Finally
                HeavyOps.Release()
            End Try

        Catch ex As Exception
            Logger.Log("❌ BrowserCheckTimer_Tick hiba: " & ex.Message)
        Finally
            Threading.Monitor.Exit(browserTickGate)
        End Try
    End Sub


    Private Async Sub DiagnosztikaTimer_Tick(sender As Object, e As EventArgs)
        Try
            ' opcionális: prémium guard (a timer csak prémiumban indul, de nem árt)
            If Not PremiumStatus.IsPremium Then
                Logger.Log("🔕 Diagnosztika timer kihagyva (nem prémium).")
                UserLogService.Update("🔕 Diagnosztika nem elérhető – nem prémium verzió.", Color.Gray)
                Return
            End If

            Select Case SettingsService.Beallitasok.ReszletesHardverDiagnosztika
                Case 0 ' KI
                    Logger.Log("🔕 Diagnosztika nem fut (Ki)")
                    UserLogService.Update("🔕 Részletes diagnosztika kikapcsolva.", Color.Gray)
                    Return

                Case 1 ' BE
                    Logger.Log("✅ Diagnosztika indul (Be)")
                    UserLogService.Update("🔎 Részletes rendszerdiagnosztika indul...", Color.LightSkyBlue)
                    Await DiagnosticsRunner.RunAsync("timer-be")
                    UserLogService.Update("✅ Diagnosztika befejezve.", Color.LightGreen)

                Case 2 ' AUTO
                    Logger.Log("🟡 Diagnosztika AUTO mód: terheltség vizsgálata...")
                    UserLogService.Update("🕒 Diagnosztika AUTO mód – CPU ellenőrzése...", Color.Silver)

                    Dim cpu As Single
                    Try
                        cpu = GetCurrentCpuUsage()
                    Catch
                        cpu = 0
                    End Try

                    If cpu < 20 Then
                        Logger.Log($"✅ Diagnosztika fut (AUTO, CPU: {cpu:0.0}%)")
                        UserLogService.Update($"🔎 Diagnosztika indul (AUTO mód, CPU: {cpu:0.0}%)", Color.LightSkyBlue)
                        Await DiagnosticsRunner.RunAsync("timer-auto")
                        UserLogService.Update("✅ Diagnosztika befejezve.", Color.LightGreen)
                    Else
                        Logger.Log($"⏸ Diagnosztika halasztva, mert gép terhelt (CPU: {cpu:0.0}%)")
                        UserLogService.Update($"⏸ Diagnosztika elhalasztva (CPU túlterhelt: {cpu:0.0}%)", Color.Orange)
                    End If
            End Select

        Catch ex As Exception
            Logger.Log("❌ DiagnosztikaTimer_Tick hiba: " & ex.Message)
            UserLogService.Update("❌ Diagnosztika közben hiba történt!", Color.IndianRed)
            HibaBejelento.KulddKritikusHibat("DiagnosztikaTimer_Tick Exception: " & ex.Message)
        End Try
    End Sub


    Private Sub FuttassDiagnosztikatHaLehet()
        Dim mac = ModDiagnosztika.TryGetMacAddress()
        Dim pauseAll As Action =
    Sub()
        Try : TrayApp.Current?.TempMon?.StopMonitoring() : Catch : End Try
    End Sub

        Dim resumeAll As Action =
    Sub()
        Try : TrayApp.Current?.TempMon?.StartMonitoring() : Catch : End Try
    End Sub

        Dim eredmeny = ModDiagnosztika.FuttassDiagnosztikat(
    comp:=lhmComputer,
    mac:=mac,
    pauseTemp:=pauseAll,
    resumeTemp:=resumeAll
)


        ' Itt jön a ballon logika!
        If eredmeny IsNot Nothing AndAlso eredmeny.Hibak IsNot Nothing AndAlso eredmeny.Hibak.Count > 0 Then
            ShowBalloon("Kritikus hiba!", "Azonnali szerviz ajánlott. Kattintson a részletekért.", ToolTipIcon.Error)
            Logger.Log("🔔 Kritikus hiba, ballon megjelenítve.")
        End If
        If eredmeny IsNot Nothing Then
            If eredmeny.Hibak.Count > 0 Then
                UpdateDashboardWarning("Kritikus hiba: " & eredmeny.Hibak.First(), True)
            ElseIf eredmeny.Figyelmeztetesek.Count > 0 Then
                UpdateDashboardWarning("Figyelmeztetés: " & eredmeny.Figyelmeztetesek.First(), False)
            Else
                UpdateDashboardWarning("A rendszer rendben működik.", False)
            End If
        End If
    End Sub


    Public Function GetCurrentCpuUsage() As Single
        Try
            Using cpuCounter As New PerformanceCounter("Processor", "% Processor Time", "_Total")
                cpuCounter.NextValue()
                Threading.Thread.Sleep(1000) ' mindig várj 1 másodpercet!
                Dim value = cpuCounter.NextValue()
                Return value
            End Using
        Catch ex As Exception
            Logger.Log($"⚠️ CPU mérés hiba: {ex.Message}")
            ' Ballon + jelentés
            ShowBalloon("CPU mérési hiba!", "Nem sikerült lekérdezni a processzor terheltségét.", ToolTipIcon.Error)
            Dim mac = NetworkHelper.GetPrimaryMacAddress()
            Dim hiba = $"CPU mérési hiba: {ex.Message}"
            ModDiagnosztika.MentsKritikusHibakatSzerverre(New List(Of String) From {hiba}, mac)
            Return 0
        End Try
    End Function



    Private Function GépTerhelt() As Boolean
        Try
            Using cpuCounter As New PerformanceCounter("Processor", "% Processor Time", "_Total")
                cpuCounter.NextValue() ' Első hívás mindig 0
                Threading.Thread.Sleep(1000) ' Várj 1 másodpercet!
                Dim cpuLoad As Single = cpuCounter.NextValue()
                Return cpuLoad > 20 ' 20% felett terheltnek vesszük
            End Using
        Catch
            Return False ' Ha nem tudja lekérdezni, inkább ne legyen akadály
        End Try
    End Function


    Public Sub ShowBalloon(title As String, text As String, icon As ToolTipIcon)
        SafeUI(Sub()
                   Try
                       trayIcon.BalloonTipTitle = title
                       trayIcon.BalloonTipText = text
                       trayIcon.BalloonTipIcon = icon
                       trayIcon.ShowBalloonTip(10000)

                       Dim notify As New NotifyForm($"{title}{Environment.NewLine}{text}")
                       AddHandler notify.Kattintas, AddressOf BuborekKlikk
                       notify.ShowNotification()
                   Catch ex As Exception
                       Logger.Log("❌ ShowBalloon hiba: " & ex.Message)
                   End Try
               End Sub)
    End Sub
    Private Sub LogGdi(ex As Exception, where As String)
        Try
            Dim tid = Threading.Thread.CurrentThread.ManagedThreadId
            Logger.Log(
            $"[GDI-EX] {where} | TID={tid} | UIloop={Application.MessageLoop} | " &
            $"Type={ex.GetType().FullName} | HResult=0x{ex.HResult:X8} | Source={ex.Source} | Target={ex.TargetSite} | " &
            $"Msg={ex.Message}" & Environment.NewLine &
            ex.StackTrace)
            If ex.InnerException IsNot Nothing Then
                Logger.Log("[GDI-EX][INNER] " & ex.InnerException.ToString())
            End If
        Catch
        End Try
    End Sub

    Public Sub FrissitsRustDeskMenu()
        If rustDeskMenu IsNot Nothing Then
            rustDeskMenu.Enabled = PremiumStatus.IsPremium
            rustDeskMenu.ToolTipText = If(rustDeskMenu.Enabled, "", "Ez a funkció csak prémium ügyfélként elérhető.")
        End If
    End Sub
    Private Async Function pingTimer_Tick(sender As Object, e As EventArgs) As Task
        Try
            Logger.Log("🔁 pingTimer_Tick meghívva")

            Dim gepAzonosito As String = Await ClientConfigModule.GetClientIdAsync()
            Dim success As Boolean = Await HttpService.SendPingAsync(gepAzonosito)

            If success Then
                If currentPingInterval <> pingIntervalDefault Then
                    currentPingInterval = pingIntervalDefault
                    pingTimer.Interval = currentPingInterval
                    Logger.Log($"✅ Ping sikeres, időköz visszaállítva: {currentPingInterval / 60000} perc")
                End If
            Else
                currentPingInterval = Math.Min(currentPingInterval + (5 * 60 * 1000), pingIntervalMax)
                pingTimer.Interval = currentPingInterval
                Logger.Log($"⚠️ Ping sikertelen, időköz növelve: {currentPingInterval / 60000} perc")
                ' --- IDE!
                HibaBejelento.KulddKritikusHibat("Ping sikertelen, a kliens nem éri el a szervert.")
            End If
        Catch ex As Exception
            Logger.LogSync("❌ pingTimer_Tick kivétel: " & ex.ToString())
            ' --- IDE!
            HibaBejelento.KulddKritikusHibat("PingTimer Tick Exception: " & ex.Message)
        End Try
    End Function




    Public Async Function InitClientByMacOrPromptUserAsync() As Task(Of Boolean)
        Try
            ' --- korábbi állapot a naplózáshoz
            Dim regiPremium As Boolean = PremiumStatus.PremiumUgyfel
            Dim regiLejaratStr As String = PremiumStatus.GetLejarDatumDisplay()

            Dim iniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                   "NapTeamClient", "settings.json")
            Logger.Log("[InitClientByMacOrPromptUserAsync] Indítás")

            ' ============ 1) VAN settings.json → előbb ellenőrizzük, hogy a szerver ismeri-e az ID-t ============
            If File.Exists(iniPath) Then
                Logger.Log("[Settings] settings.json létezik, olvasás kezdete.")
                Dim azonosito = Await ClientConfigModule.GetClientIdAsync()
                Logger.Log($"[Settings] Azonosító: {azonosito}")

                ' szerver oldali létezés-ellenőrzés
                Dim idCheck = Await HttpService.GetClientByIdAsync(azonosito)
                Dim notFound As Boolean = (idCheck Is Nothing) OrElse
                                      (idCheck("status")?.ToString()?.Trim().ToLower() = "not_found")

                If notFound Then
                    Logger.Log("[Settings-ID] A szerver NEM ismeri ezt az azonosítót → regisztráció kell.")

                    Dim regForm As New FormRegisztracio()
                    If regForm.ShowDialog() = DialogResult.OK Then

                        ' ── Alapadatok
                        Dim ujId As String = azonosito                       ' megtartjuk a meglévő kliens-azonosítót
                        Dim nev As String = regForm.FelhasznaloNev
                        Dim tipus As String = regForm.Geptipus

                        ' ── MAC normalizálás (kisbetű + ':')
                        Dim macNormalized As String = HttpService.NormalizeMac(NetworkHelper.GetPrimaryMacAddress())
                        Logger.Log($"[MAC] Lekérdezett MAC (normált): {macNormalized}")

                        ' (Opcionális) Előellenőrzés MAC alapján — hasznos a naplóban
                        Dim macLookup = Await HttpService.GetClientByMacAsync(macNormalized)
                        Logger.Log($"[Reg(Settings)] MAC-lookup válasz: {If(macLookup Is Nothing, "NULL", macLookup.ToString())}")

                        Logger.Log($"[Reg(Settings)] Regisztráció indul a meglévő ID-vel: {ujId} | MAC={macNormalized}")

                        ' ── Lokális beállítások mentése (előbb mentsünk, hogy legyen settings.json)
                        Await ClientConfigModule.SaveClientSettingsAsync(ujId, nev, tipus)
                        SettingsService.Beallitasok.Azonosito = ujId
                        SettingsService.Beallitasok.Nev = nev
                        SettingsService.Beallitasok.Tipus = tipus
                        SettingsService.Ments()

                        ' ── 1) Normál regisztrációs hívás (a Register belül is normált MAC-et küld)
                        Await HttpService.Register(ujId, nev, tipus)

                        ' ── 2) Ellenőrzés: létrejött-e a szerveren?
                        Dim checkAfter = Await HttpService.GetClientByIdAsync(ujId)
                        Dim stillMissing As Boolean =
            (checkAfter Is Nothing) OrElse
            String.Equals(checkAfter("status")?.ToString()?.Trim(), "not_found", StringComparison.OrdinalIgnoreCase)

                        ' ── 3) Fallback: közvetlen POST normalizált MAC-cel, ha még mindig nem látszik
                        If stillMissing Then
                            Logger.Log("⚠ Register után sem látszik a kliens a szerveren → fallback JSON POST normalizált MAC-cel.")
                            Try
                                Dim url As String = HttpService.apiUrl & "register.php"
                                Dim payload As New Dictionary(Of String, String) From {
                    {"token", "SzuPeRTitK0s123!"},
                    {"gep_azonosito", ujId},
                    {"mac_address", macNormalized}, ' *** normált MAC ***
                    {"nev", nev},
                    {"tipus", tipus},
                    {"rendszer_info", Environment.OSVersion.ToString()},
                    {"verzio", FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion}
                }
                                Dim res = Await HttpService.HttpPostJsonAsync(url, payload)
                                Logger.Log("▶ Fallback register válasz: " & If(res Is Nothing, "NULL", res.ToString()))
                            Catch ex As Exception
                                Logger.Log("❌ Fallback register kivétel: " & ex.Message)
                            End Try
                        End If

                        MessageBox.Show(
                        "Regisztráció elküldve – az admin aktiválása után lesz használható.",
                        "Regisztráció folyamatban",
                        MessageBoxButtons.OK, MessageBoxIcon.Information
                    )
                        Application.Exit()
                        Return False
                    Else
                        Logger.Log("[Reg(Settings)] Felhasználó megszakította a regisztrációt.")
                        Return False
                    End If
                End If

                ' ide akkor jutunk, ha az ID létezik a szerveren → licenc/aktiv státusz lekérése
                Dim lic = Await HttpService.GetLicenseInfoAsync(azonosito)
                Logger.Log($"[Aktiváltság] Aktív: {lic.Active}, Prémium: {lic.Premium}, Lejár: {lic.PremiumUntil}")

                If Not lic.Active Then
                    Logger.Log("❌ Ez a gép még nincs aktiválva (de létezik).")
                    MessageBox.Show("Ez a gép létezik a rendszerben, de még nincs aktiválva. Kérjük, várd meg az admin aktiválását.",
                                "Aktiválás folyamatban", MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Return False
                End If

                ' prémium státusz memóriában
                If lic.Premium AndAlso lic.PremiumUntil.HasValue AndAlso lic.PremiumUntil.Value > DateTime.Now Then
                    PremiumStatus.SetLejarDatum(lic.PremiumUntil.Value.ToString("o"))
                    Logger.Log($"[Státusz] Prémium aktív – lejár: {lic.PremiumUntil.Value:yyyy-MM-dd}")
                Else
                    PremiumStatus.SetLejarDatum("")
                    Logger.Log("[Státusz] Nem prémium vagy lejárat hiányzik/lejárt – alap státusz.")
                End If

                ' változásnapló
                Dim ujPremium As Boolean = PremiumStatus.PremiumUgyfel
                Dim ujLejaratStr As String = PremiumStatus.GetLejarDatumDisplay()
                If regiPremium <> ujPremium Then Await NaplozzStatuszValtozastAsync(azonosito, "PremiumUgyfel", ujPremium.ToString())
                If regiLejaratStr <> ujLejaratStr Then Await NaplozzStatuszValtozastAsync(azonosito, "EloFizetesErvenyesEddig",
                                                                                       If(String.IsNullOrEmpty(ujLejaratStr), "null", ujLejaratStr))
                SettingsService.Ments()
                Return True
            End If

            ' ============ 2) NINCS settings.json → próbáljuk MAC alapján beazonosítani ============
            Dim macLekert = NetworkHelper.GetPrimaryMacAddress()
            Dim macNorm = HttpService.NormalizeMac(macLekert)   ' <-- KISBETŰ + ":" formátum
            Logger.Log($"[MAC] Lekérdezett MAC (normált): {macNorm}")

            Dim macResponse = Await HttpService.GetClientByMacAsync(macNorm)
            Logger.Log($"[MAC] Válasz: {If(macResponse Is Nothing, "NULL", macResponse.ToString())}")

            If macResponse IsNot Nothing AndAlso macResponse("status")?.ToString()?.Trim().ToLower() = "ok" Then
                Dim id = macResponse("gep_azonosito")?.ToString()
                Dim nev = macResponse("nev")?.ToString()
                Dim tipus = macResponse("tipus")?.ToString()

                If Not String.IsNullOrEmpty(id) Then
                    Logger.Log($"[MAC] Azonosító megtalálva: {id}, név: {nev}, típus: {tipus}")
                    Await ClientConfigModule.SaveClientSettingsAsync(id, nev, tipus)
                    Logger.Log("[MAC] settings.json újraépítve.")

                    Dim lic = Await HttpService.GetLicenseInfoAsync(id)
                    Logger.Log($"[MAC-Aktív] Aktív: {lic.Active}, Prémium: {lic.Premium}, Lejár: {lic.PremiumUntil}")

                    If Not lic.Active Then
                        Logger.Log("❌ A gép deaktiválva MAC alapján! Kilépés.")
                        MessageBox.Show("Ez a gép deaktiválva van. Kérjük, vedd fel a kapcsolatot a szervizzel.",
                            "Hozzáférés megtagadva", MessageBoxButtons.OK, MessageBoxIcon.Stop)
                        Return False
                    End If

                    If lic.Premium AndAlso lic.PremiumUntil.HasValue AndAlso lic.PremiumUntil.Value > DateTime.Now Then
                        PremiumStatus.SetLejarDatum(lic.PremiumUntil.Value.ToString("o"))
                        Logger.Log($"[Státusz] Prémium aktív – lejár: {lic.PremiumUntil.Value:yyyy-MM-dd}")
                    Else
                        PremiumStatus.SetLejarDatum("")
                        Logger.Log("[Státusz] Nem prémium vagy lejárat hiányzik/lejárt – alap státusz.")
                    End If

                    SettingsService.Ments()
                    Return True
                End If

            Else
                Logger.Log("❌ MAC alapján nem találtunk azonosítót.")

                ' --- ÚJ: Automatikus regisztráció, ha MAC-re nincs találat ---
                Try
                    Dim ujId = $"cli_{Guid.NewGuid():N}"
                    Dim nev = If(SettingsService.Beallitasok?.Nev, Environment.UserName)
                    Dim tipus = If(SettingsService.Beallitasok?.Tipus, Environment.MachineName)

                    Logger.Log($"[AutoReg] Próbálkozás automatikus regisztrációval. Új ID: {ujId}, Név: {nev}, Típus: {tipus}")
                    ' Előbb mentsük le lokálisan az új ID-t
                    Await ClientConfigModule.SaveClientSettingsAsync(ujId, nev, tipus)

                    ' Küldjük fel a regisztrációt (a Register belül is normál MAC-et használ)
                    Await HttpService.Register(ujId, nev, tipus)

                    ' Visszaellenőrzés MAC alapján
                    Dim check = Await HttpService.GetClientByMacAsync(macNorm)
                    Logger.Log($"[AutoReg] Regisztráció utáni ellenőrzés: {If(check Is Nothing, "NULL", check.ToString())}")

                    If check IsNot Nothing AndAlso check("status")?.ToString()?.ToLower() = "ok" Then
                        Dim id = check("gep_azonosito")?.ToString()
                        Dim nev2 = check("nev")?.ToString()
                        Dim tipus2 = check("tipus")?.ToString()

                        If Not String.IsNullOrEmpty(id) Then
                            Logger.Log($"[AutoReg] Siker: {id} ({nev2}, {tipus2}) – settings.json frissítése")
                            Await ClientConfigModule.SaveClientSettingsAsync(id, If(nev2, nev), If(tipus2, tipus))

                            Dim lic = Await HttpService.GetLicenseInfoAsync(id)
                            Logger.Log($"[AutoReg] Aktív: {lic.Active}, Prémium: {lic.Premium}, Lejár: {lic.PremiumUntil}")

                            If Not lic.Active Then
                                Logger.Log("❌ A gép regisztrált, de deaktivált! Kilépés.")
                                MessageBox.Show("Ez a gép deaktiválva van. Kérjük, vedd fel a kapcsolatot a szervizzel.",
                                    "Hozzáférés megtagadva", MessageBoxButtons.OK, MessageBoxIcon.Stop)
                                Return False
                            End If

                            If lic.Premium AndAlso lic.PremiumUntil.HasValue AndAlso lic.PremiumUntil.Value > DateTime.Now Then
                                PremiumStatus.SetLejarDatum(lic.PremiumUntil.Value.ToString("o"))
                            Else
                                PremiumStatus.SetLejarDatum("")
                            End If

                            SettingsService.Beallitasok.Azonosito = id
                            SettingsService.Beallitasok.Nev = If(nev2, nev)
                            SettingsService.Beallitasok.Tipus = If(tipus2, tipus)
                            SettingsService.Ments()

                            Return True
                        End If
                    End If
                Catch ex As Exception
                    Logger.Log($"[AutoReg] Hiba: {ex.Message}")
                End Try
                ' --- /ÚJ ---
            End If


            ' ============ 3) ÚJ REGISZTRÁCIÓ ============
            Logger.Log("[Regisztráció] Új regisztráció szükséges (nincs settings.json, MAC-re sincs találat).")
            Dim regForm2 As New FormRegisztracio()
            If regForm2.ShowDialog() = DialogResult.OK Then
                Dim ujId = $"cli_{Guid.NewGuid():N}"
                Dim nev = regForm2.FelhasznaloNev
                Dim tipus = regForm2.Geptipus
                Dim macNorm2 = NetworkHelper.GetPrimaryMacAddress().Replace(":", "-").ToLowerInvariant()

                Logger.Log($"[Reg] Új azonosító: {ujId}, név: {nev}, típus: {tipus}, MAC={macNorm2}")

                Await ClientConfigModule.SaveClientSettingsAsync(ujId, nev, tipus)
                SettingsService.Beallitasok.Azonosito = ujId
                SettingsService.Beallitasok.Nev = nev
                SettingsService.Beallitasok.Tipus = tipus
                SettingsService.Ments()

                ' 1) beépített register
                Await HttpService.Register(ujId, nev, tipus)

                ' 2) ellenőrzés; ha kell, fallback normalizált MAC-cel
                Dim checkNew = Await HttpService.GetClientByIdAsync(ujId)
                Dim missingNew As Boolean = (checkNew Is Nothing) OrElse
                                        (checkNew("status")?.ToString()?.Trim().ToLower() = "not_found")
                If missingNew Then
                    Logger.Log("⚠ Új regisztráció után sem található a kliens → fallback POST normalizált MAC-cel.")
                    Try
                        Dim url As String = HttpService.apiUrl & "register.php"
                        Dim payload As New Dictionary(Of String, String) From {
                        {"token", "SzuPeRTitK0s123!"},
                        {"gep_azonosito", ujId},
                        {"mac_address", macNorm2}, ' *** normált MAC ***
                        {"nev", nev},
                        {"tipus", tipus},
                        {"rendszer_info", Environment.OSVersion.ToString()},
                        {"verzio", System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion}
                    }
                        Dim res = Await HttpService.HttpPostJsonAsync(url, payload)
                        Logger.Log("▶ Fallback register válasz: " & If(res Is Nothing, "NULL", res.ToString()))
                    Catch ex As Exception
                        Logger.Log("❌ Fallback register kivétel: " & ex.Message)
                    End Try
                End If

                MessageBox.Show(
                "Köszönjük a regisztrációt!" & vbCrLf & vbCrLf &
                "A program használatához adminisztrátori aktiválás szükséges, " &
                "amely általában 24 órán belül megtörténik." & vbCrLf & vbCrLf &
                "Kérjük, próbálja meg később újra elindítani a programot." & vbCrLf &
                "Amennyiben 24 órán belül nem történik meg az aktiválás, kérjük, vegye fel velünk a kapcsolatot: szerviz@nap-team.hu",
                "Regisztráció sikeres – aktiválás folyamatban",
                MessageBoxButtons.OK, MessageBoxIcon.Information
            )
                Application.Exit()
                Return False
            End If

            Logger.Log("[InitClientByMacOrPromptUserAsync] Vége – nem sikerült azonosítani.")
            Return False

        Catch ex As Exception
            Logger.Log("❌ InitClientByMacOrPromptUserAsync kivétel: " & ex.ToString())
            Return False
        End Try
    End Function
















    Private Async Sub chatTimer_Tick(sender As Object, e As EventArgs)
        Try
            ' 0) csak prémium – legelőre!
            If Not PremiumStatus.IsPremium Then
                chatTimer?.Stop()
                Logger.Log("💬 Chat timer leállítva (nem prémium).")
                Exit Sub
            End If

            ' 1) nyitvatartás guard – ha zárva, ritkítunk és kilépünk
            If Not ModNyitvatartas.ChatElerhetoMost() Then
                SetChatTimerInterval(chatMaxIntervalNormal, "nyitvatartás: zárva → ritkítás")
                UserLogService.DevTrace("💬 Chat zárva – polling ritkítva.")
                Exit Sub
            End If

            ' 2) ha a chat ablak NYITVA, menjünk gyorsan
            If IsChatOpen() Then
                SetChatTimerInterval(10 * 1000, "chat nyitva → gyors mód")
            ElseIf GépTerhelt() Then
                ' 3) ha terhelt a gép, kíméljünk
                Dim nextMs As Integer = CInt(Math.Min(chatCurrentInterval * chatBackoffFactor, chatMaxIntervalNormal))
                SetChatTimerInterval(nextMs, "terhelés → backoff")
            Else
                ' 4) stabil állapotban közelítsünk vissza a bázishoz
                If chatCurrentInterval > chatBaseInterval Then
                    chatSuccessStreak += 1
                    If chatSuccessStreak >= chatSuccessCooldown Then
                        SetChatTimerInterval(chatBaseInterval, "stabil → vissza bázisra")
                        chatSuccessStreak = 0
                    End If
                ElseIf chatCurrentInterval < chatBaseInterval AndAlso DateTime.Now > chatBurstUntil Then
                    SetChatTimerInterval(chatBaseInterval, "burst vége → bázis")
                End If
            End If

            ' 5) lekérés + dedup értesítés
            Logger.Log($"{DateTime.Now:u} 🔁 chatTimer_Tick (interval={chatCurrentInterval} ms)")

            Dim latestUnreadId As String = Nothing
            Try
                Dim timeoutMs As Integer = 5000
                Dim getTask = GetLatestUnreadAdminIdAsync()
                Dim delayTask = Task.Delay(timeoutMs)
                Dim completed = Await Task.WhenAny(getTask, delayTask)

                If completed Is getTask Then
                    latestUnreadId = Await getTask
                Else
                    Logger.Log("⚠️ GetLatestUnreadAdminIdAsync TIMEOUT")
                End If
            Catch ex As Exception
                Logger.Log("❌ GetLatestUnreadAdminIdAsync kivétel: " & ex.Message)
            End Try

            If String.IsNullOrEmpty(latestUnreadId) Then
                UserLogService.DevTrace("💬 Admin üzenetek ellenőrzése – nincs új.")
                Return
            End If

            Dim isNewForUs As Boolean = (latestUnreadId <> lastNotifiedAdminMsgId)

            ' --- USERLOG (kímélve) ---
            If isNewForUs OrElse (DateTime.Now - lastUserLogShownAt) >= userLogCooldown Then
                SafeUI(Sub() UserLogService.UserInfo("📩 Új üzenet érkezett a szerviztől – kattints a megnyitáshoz.", force:=True))
                lastUserLogShownAt = DateTime.Now
            Else
                UserLogService.DevTrace("💬 Új admin üzenet van, de UserLog ritkítás miatt most nem jelezzük.")
            End If

            ' --- BALLON (dedup + ritkítás) ---
            If isNewForUs OrElse (DateTime.Now - lastBalloonShown) >= notifyCooldown Then
                ShowBalloon("Új szervizüzenet", "Új üzenet érkezett a szerviztől. Kattints a megnyitáshoz!", ToolTipIcon.Info)
                lastBalloonShown = DateTime.Now
                lastNotifiedAdminMsgId = latestUnreadId
            Else
                Logger.Log("🔕 Ballon kihagyva (dedup/ritkítás).")
            End If

            ' --- burst mód, ha új ---
            If isNewForUs Then
                chatErrorStreak = 0
                chatSuccessStreak = 0
                chatBurstUntil = DateTime.Now.AddMinutes(2)
                SetChatTimerInterval(15 * 1000, "új üzenet → burst")
            End If

        Catch ex As Exception
            chatErrorStreak += 1
            Dim nextMs As Integer = CInt(Math.Min(chatCurrentInterval * chatBackoffFactor, chatMaxIntervalError))
            SetChatTimerInterval(nextMs, $"hiba #{chatErrorStreak} → backoff")
            Logger.LogSync("❌ chatTimer_Tick kivétel: " & ex.ToString())
        End Try
    End Sub







    Private Sub EnsureDashboardReady()
        If dashboardForm Is Nothing OrElse dashboardForm.IsDisposed Then
            dashboardForm = New FormDashboard(LhmHost.Computer) ' ← kész, nem kell .Instance
        End If
    End Sub
    Private Function IsChatOpen() As Boolean
        Return Application.OpenForms().OfType(Of FormKapcsolatChat)().
        Any(Function(f) Not f.IsDisposed AndAlso f.Visible)
    End Function
    Private Sub Kilepes(sender As Object, e As EventArgs)
        Try : temperatureMonitor?.StopMonitoring() : Catch : End Try
        trayIcon.Visible = False
        trayIcon.Dispose()
        Application.Exit()
    End Sub




    ' >>> Ez marad aszinkron függvényként:
    Private Async Function EllenorizUjUzenetet() As Task(Of Boolean)
        ' 🔒 Csak prémium ügyfélnek van chat
        If Not PremiumStatus.IsPremium Then
            Return False
        End If

        Try
            ' 🧠 Ha nyitva van a chat → ne kérjünk le
            If IsChatOpen() Then
                If chatTimer IsNot Nothing Then chatTimer.Interval = baseInterval
                lastBalloonShown = DateTime.MinValue
                Return False
            End If

            ' 🧮 CPU-terhelés
            Dim cpu As Single = 0
            Try : cpu = GetCurrentCpuUsage() : Catch : cpu = 0 : End Try

            ' 🌐 Üzenetek lekérése
            Dim guid = Await ClientConfigModule.GetClientIdAsync()
            Dim uzenetek As List(Of Uzenet) = Await HttpService.LekerdezUzenetek(guid)

            failureCount = 0 ' siker → hibaszámláló reset

            ' 📨 Csak az admin üzenetek számítanak, ha nincs megtekintve
            Dim vanOlvasatlanAdmin As Boolean = False
            For Each u In uzenetek
                If String.Equals(u.kuldo, "admin", StringComparison.OrdinalIgnoreCase) Then
                    Dim megtekintetlen As Boolean = False
                    Dim s As String = If(u.megtekintett IsNot Nothing, u.megtekintett.ToString(), "")
                    Dim val As Integer
                    If Integer.TryParse(s, val) Then
                        megtekintetlen = (val = 0)
                    End If
                    If megtekintetlen Then
                        vanOlvasatlanAdmin = True
                        Exit For ' nem kell tovább nézni, már találtunk ilyet
                    End If
                End If
            Next

            ' 🛎️ Értesítés 10 percenként max 1 ballon
            If vanOlvasatlanAdmin Then
                Dim eltelt = (DateTime.Now - lastBalloonShown).TotalMinutes
                If eltelt >= balloonIntervalMinutes Then
                    ShowNotification("Új üzenet érkezett a szerviztől. Kattints ide, vagy a 'Kapcsolat' gombra a megtekintéshez.")
                    lastBalloonShown = DateTime.Now
                End If
            Else
                lastBalloonShown = DateTime.MinValue
            End If

            ' ⏱️ ChatTimer adaptív frissítése CPU alapján
            If chatTimer IsNot Nothing Then
                Dim target As Integer = baseInterval
                If cpu >= 60 Then
                    target = Math.Min(maxInterval, 2 * baseInterval)
                ElseIf cpu >= 30 Then
                    target = Math.Min(maxInterval, CInt(1.5 * baseInterval))
                ElseIf cpu <= 5 Then
                    target = Math.Max(minInterval, CInt(baseInterval * 0.75))
                End If

                If chatTimer.Interval <> target Then
                    chatTimer.Interval = target
                    Logger.Log($"💬 Chat timer újraszabva CPU alapján: {chatTimer.Interval \ 1000}s (CPU ~ {cpu:0.#}%)")
                End If
            End If

            Logger.Log("✅ EllenorizUjUzenetet lefutott")
            Return vanOlvasatlanAdmin

        Catch ex As Exception
            failureCount += 1
            If chatTimer IsNot Nothing Then
                Dim backoff = CInt(Math.Min(maxInterval, baseInterval * Math.Pow(2, Math.Min(failureCount, 4))))
                chatTimer.Interval = backoff
                Logger.Log($"⚠️ Chat-lekérdezés hiba: {ex.Message}. Backoff: {chatTimer.Interval \ 1000}s (fail#{failureCount})")
            Else
                Logger.Log($"⚠️ Chat-lekérdezés hiba (nincs timer): {ex.Message}")
            End If
            Return False
        End Try
    End Function















    Private Sub TrayIcon_DoubleClick(sender As Object, e As EventArgs)
        ShowDashboard()
    End Sub

    Private Sub ShowDashboard()
        ' 1) Legyen biztosan példány
        EnsureDashboardReady()
        If dashboardForm Is Nothing OrElse dashboardForm.IsDisposed Then
            dashboardForm = New FormDashboard(LhmHost.Computer)  ' ← NINCS .Instance
        End If

        Dim f = dashboardForm
        If f Is Nothing OrElse f.IsDisposed Then Return

        ' 2) UI-szálra terelés
        If f.InvokeRequired Then
            f.BeginInvoke(New Action(AddressOf ShowDashboard))
            Return
        End If

        ' 3) Ha RustDesk fut, csak fókusz
        If f.RustDeskFut Then
            If f.Visible Then f.Activate()
            Return
        End If

        ' 4) Mutatás / előrehozás
        Try
            If Not f.Visible Then f.Show()
            If f.WindowState = FormWindowState.Minimized Then f.WindowState = FormWindowState.Normal
            f.TopMost = True
            f.BringToFront()
            f.Activate()
        Catch ex As ObjectDisposedException
            ' ha közben eldőlt, hozzuk létre újra
            f = New FormDashboard(LhmHost.Computer)
            dashboardForm = f
            f.Show()
            f.Activate()
        Finally
            If Not f.IsDisposed Then f.TopMost = False
        End Try
    End Sub









    Private Sub RegisterAutostart()
        Try
            Dim exePath As String = Application.ExecutablePath
            Using key = Registry.CurrentUser.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Run", True)
                key.SetValue("NapTeamClient", exePath)
            End Using
        Catch ex As Exception
            File.AppendAllText("response_log.txt", $"{DateTime.Now} - Autostart hiba: {ex.Message}{vbCrLf}")
        End Try
    End Sub

    ' NE legyen Async Sub – kilépésnél ne maradjanak lógó feladatok
    Private Sub ExitApp(sender As Object, e As EventArgs)
        ' 1) Események leiratkozása
        Try : RemoveHandler HttpService.ReklamFrissult, AddressOf OnReklamFrissult : Catch : End Try

        ' 2) Minden formos timer megállítása és eldobása
        Dim timers = New System.Windows.Forms.Timer() {pingTimer, delayedStartTimer, timerHatterszerviz, diagnosztikaTimer, browserCheckTimer, chatTimer}
        For Each t In timers
            Try
                If t IsNot Nothing Then
                    t.Stop()
                    t.Dispose()
                End If
            Catch
            End Try
        Next

        ' 3) Hőmérsékletfigyelő leállítása (ha van)
        Try : TrayApp.Current?.TempMon?.StopMonitoring() : Catch : End Try

        ' 4) LHM bezárása
        Try : LhmHost.Shutdown() : Catch : End Try          ' ← Clear() helyett
        Try : lhmComputer?.Close() : Catch : End Try        ' (ha saját példányod is van)

        ' 5) Tálcaikon rendes takarítása
        Try
            If trayIcon IsNot Nothing Then
                trayIcon.Visible = False
                trayIcon.Dispose()
            End If
            If contextMenu IsNot Nothing Then contextMenu.Dispose()
        Catch
        End Try

        ' 6) Kilépés
        Application.Exit()
    End Sub




    Private Sub UpdateDashboardWarning(text As String, severe As Boolean)
        Try
            EnsureDashboardReady() ' ez példányosítja a dashboardForm-ot, ha még nincs

            If dashboardForm Is Nothing OrElse dashboardForm.IsDisposed Then Return
            If dashboardForm.InvokeRequired Then
                dashboardForm.Invoke(Sub() UpdateDashboardWarning(text, severe))
                Return
            End If

            If severe Then
                dashboardForm.FrissitsdAllapotSavat(text, "error")
            ElseIf text.ToLower().Contains("magas") OrElse text.ToLower().Contains("túlmelegedés") OrElse text.ToLower().Contains("figyelmeztetés") Then
                dashboardForm.FrissitsdAllapotSavat(text, "warning")
            Else
                dashboardForm.FrissitsdAllapotSavat(text, "info")
            End If
        Catch ex As Exception
            Logger.Log("❌ UpdateDashboardWarning kivétel: " & ex.Message)
        End Try
    End Sub



    Public Sub ShowNotification(message As String)
        Try
            Dim notify As New NotifyForm(message)
            AddHandler notify.Kattintas, AddressOf BuborekKlikk
            notify.ShowNotification()
        Catch ex As Exception

        End Try
    End Sub


    Public Sub NyisdKapcsolatAblakot(sender As Object, e As EventArgs)
        If Not ModNyitvatartas.ChatElerhetoMost() Then
            If MessageBox.Show("Jelenleg zárva (Budapest idő szerint). Megnyitod üzenethagyáshoz?",
                           "Chat zárva", MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.No Then
                Exit Sub
            End If
        End If
        If kapcsolatForm Is Nothing OrElse kapcsolatForm.IsDisposed Then
            kapcsolatForm = New FormKapcsolatChat()
            AddHandler kapcsolatForm.FormClosed, Sub() kapcsolatForm = Nothing
            kapcsolatForm.Show()

            ' ✅ Üzenetek megjelölése megtekintettként CSAK ILYENKOR!
            Task.Run(Async Function()
                         Try
                             Dim guid = Await ClientConfigModule.GetClientIdAsync()
                             Await HttpService.JelolUzeneteketMegtekintettkentAsync(guid)
                         Catch ex As Exception
                             Logger.Log(DateTime.Now.ToString("u") & " ❌ Hiba üzenetek megjelölésekor: " & ex.Message & vbCrLf)
                         End Try
                     End Function)
        Else
            If kapcsolatForm.WindowState = FormWindowState.Minimized Then
                kapcsolatForm.WindowState = FormWindowState.Normal
            End If
            kapcsolatForm.BringToFront()
            kapcsolatForm.Focus()
        End If
    End Sub


    Private Sub BuborekKlikk(sender As Object, e As EventArgs)
        ' Megnyitjuk a chat ablakot
        NyisdKapcsolatAblakot(Nothing, Nothing)

        ' ✅ Kliens státuszt frissítünk a szerveren

    End Sub
    Private Sub NyisdBeallitasAblakot(sender As Object, e As EventArgs)

        If SettingsService.Beallitasok Is Nothing Then
            Dim betoltve = SettingsService.Betolt().Result
            If Not betoltve Then
                MessageBox.Show("A beállítások betöltése sikertelen. Kérlek, próbáld újra.", "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End If
        End If
        ' Főablak elrejtése (ha van példány)
        If dashboardForm IsNot Nothing AndAlso Not dashboardForm.IsDisposed Then
            dashboardForm.Hide()
        End If

        Dim frm As New FormBeallitasok()
        AddHandler frm.BeallitasokMentve, Sub(sender2, args)
                                              If dashboardForm IsNot Nothing AndAlso Not dashboardForm.IsDisposed Then
                                                  dashboardForm.ApplyTheme()
                                                  dashboardForm.Refresh()
                                              End If
                                          End Sub
        frm.ShowDialog()

        ' Beállítások ablak bezárása után főablak visszahozása
        If dashboardForm IsNot Nothing AndAlso Not dashboardForm.IsDisposed Then
            If Not dashboardForm.RustDeskFut Then
                dashboardForm.Show()
            End If
        End If
    End Sub


    ' ✅ Kérdés naplózása (pl. felhasználói interakció logolása)
    Public Async Function LogKerdesAsync(clientId As String, kerdes As String) As Task(Of Boolean)
        Try
            Dim url As String = apiUrl & "log-question.php"
            Dim payload As New Dictionary(Of String, String) From {
            {"azonosito", clientId},
{"kerdes", kerdes}
}

            Dim result As JObject = Await HttpService.HttpPostJsonAsync(url, payload)
            Return result IsNot Nothing AndAlso result("status")?.ToString() = "ok"
        Catch ex As Exception
            Logger.Log("❌ Hiba a kérdés naplózásakor: " & ex.Message)
            Return False
        End Try
    End Function
    ' Ha kell a tetejére:
    ' Imports LibreHardwareMonitor.Hardware

    Private Sub ElomelegitesLibreHardwareMonitor()
        Logger.LogSync("🔧 LHM előmelegítés indul (bg, timeout)")

        Try
            ' 1) Ne blokkolja az UI-t – külön szálon előmelegítjük
            Task.Run(Sub()
                         Dim comp As LhmComputer = Nothing
                         Try
                             comp = New LhmComputer() With {
                             .IsCpuEnabled = True,
                             .IsGpuEnabled = True,
                             .IsMemoryEnabled = True,
                             .IsMotherboardEnabled = True,
                             .IsStorageEnabled = True,
                             .IsNetworkEnabled = True,
                             .IsControllerEnabled = False
                         }

                             Logger.Log("🟡 Computer.Open() előtt...")
                             comp.Open()
                             Logger.Log("🟢 Computer.Open() sikerült")

                             PrewarmLhmBlocking(comp, 4000)
                             Logger.Log("✅ Előmelegítés teljes")

                         Catch ex As Exception
                             Logger.Log($"❌ Előmelegítés hiba: {ex.Message}")
                         Finally
                             Try : comp?.Close() : Catch : End Try
                         End Try
                     End Sub)

            ' 2) Gyors CPU-only „ping”, megvárható
            Dim initComp As New LhmComputer() With {.IsCpuEnabled = True}
            Dim th As New Thread(
            Sub()
                Try
                    initComp.Open()
                    Logger.LogSync("🟢 Computer.Open OK (prewarm)")
                    For Each hw In initComp.Hardware
                        If hw IsNot Nothing AndAlso hw.HardwareType = LHM.HardwareType.Cpu Then
                            Try : hw.Update() : Catch : End Try
                        End If
                    Next
                Catch ex As Exception
                    Logger.LogSync("❌ CPU-only prewarm hiba: " & ex.Message)
                Finally
                    Try : initComp.Close() : Catch : End Try
                End Try
            End Sub
        ) With {.IsBackground = True}

            th.Start()
            If Not th.Join(2000) Then
                Try : th.Interrupt() : Catch : End Try
                Logger.LogSync("🟡 LHM előmelegítés időkorlát miatt kihagyva")
            Else
                Logger.LogSync("✅ LHM előmelegítés kész")
            End If

        Catch ex As Exception
            Logger.LogSync("❌ LHM előmelegítés hiba: " & ex.ToString())
        End Try
    End Sub



    ' --- LHM headless előmelegítés (UI nélkül) -------------------------------

    Private Sub PrewarmLhmBlocking(comp As LhmComputer, millis As Integer)
        If comp Is Nothing Then Exit Sub
        Dim sw As New Stopwatch()
        sw.Start()

        Try
            Do
                Try
                    ' végigjárjuk a teljes fa-struktúrát
                    For Each hw In comp.Hardware
                        If hw Is Nothing Then Continue For
                        SafeUpdateHwRecursive(hw)
                    Next
                Catch
                    ' itt NRE-t / driverek dobásait lenyeljük – cél a bemelegítés
                End Try

                Thread.Sleep(100)
            Loop While sw.ElapsedMilliseconds < millis

            Logger.Log("🟢 LHM headless előmelegítés kész")
        Catch ex As Exception
            Logger.Log("❌ LHM headless előmelegítés hiba: " & ex.Message)
        End Try
    End Sub

    Private Shared Sub SafeUpdateHwRecursive(hw As IHardware)
        Try
            hw.Update()
        Catch ex As Exception
            Logger.Log($"❌ LHM update hiba: {ex.Message} | {hw.Name} ({hw.HardwareType})")
        End Try

        If hw.Sensors IsNot Nothing Then
            For Each s In hw.Sensors
                Try
                    If s Is Nothing Then Continue For
                    Dim hasVal As Boolean = False
                    Try : hasVal = s.Value.HasValue : Catch : hasVal = False : End Try
                    If hasVal Then
                        Dim _unused As Double = s.Value.Value
                    End If
                Catch
                    ' nyeljük le – előmelegítés közben lehetnek átmeneti hibák
                End Try
            Next
        End If

        If hw.SubHardware IsNot Nothing Then
            For Each sh In hw.SubHardware
                If sh Is Nothing Then Continue For
                SafeUpdateHwRecursive(sh)   ' rekurzív hívás
            Next
        End If
    End Sub
    Private gamerHeadroomActive As Boolean = False   ' épp gamer küszöb fut-e
    Private gamerSince As DateTime? = Nothing        ' mióta észlelünk fullscreen-t
    Private Sub GamerWatchTimer_Tick(sender As Object, e As EventArgs)
        ' 1) CPU terhelés alapján kérjünk adaptív ciklust a TemperatureMonitortól (ha van ilyen publikus metódusod)
        Try
            Dim cpuNow As Single = GetCurrentCpuUsage()
            ' Opcionális: állítsd át a monitor belső várakozását (ha van API-ja),
            ' különben csak a saját időzítőnket szabjuk át, hogy ritkábban fusson, ha nyugi van:
            Dim newInt As Integer = If(cpuNow >= 70, 5000, If(cpuNow >= 40, 8000, 15000))
            If gamerWatchTimer.Interval <> newInt Then
                gamerWatchTimer.Interval = newInt
                Logger.Log($"🌡️ Hőfigyelő tick intervallum átállítva: {newInt} ms (CPU: {cpuNow:0.0}%)")
            End If
        Catch
        End Try

        ' 2) Gamer mód logika (ha automata – pl. AppSettings.GamerMod = 2)
        ' 2) Gamer mód logika (AUTO = 2)
        ' Aktív ablak tényleg teljes képernyő? (tálcát is takarja)
        Dim dummy As String = Nothing
        Dim isFs As Boolean = IsTrueFullscreenCurrent(dummy)

        If isFs Then
            If Not gamerSince.HasValue Then gamerSince = DateTime.Now

            ' kis „debounce”: csak akkor kapcsoljunk, ha legalább 8 mp-ig fullscreen
            If (DateTime.Now - gamerSince.Value).TotalSeconds >= 8 Then
                If Not gamerHeadroomActive Then
                    temperatureMonitor?.SetGamerThermalHeadroom(True)  ' -> 98°C küszöb
                    gamerHeadroomActive = True
                    Logger.Log("🎮 Gamer mód AUTO: fullscreen stabil → gamer ON (98°C küszöb).")
                End If
            End If
        Else
            gamerSince = Nothing
            If gamerHeadroomActive Then
                temperatureMonitor?.SetGamerThermalHeadroom(False)     ' -> normál küszöbök
                gamerHeadroomActive = False
                Logger.Log("🎮 Gamer mód AUTO: fullscreen vége → gamer OFF (normál küszöbök).")
            End If
        End If
    End Sub
    ' Segéd: biztonságos property-olvasás kivétel nélkül
    Private Function TryGetPropStr(obj As Object, prop As String, ByRef value As String) As Boolean
        If obj Is Nothing Then Return False
        Try
            Dim t = obj.GetType()
            Dim pi = t.GetProperty(prop, Reflection.BindingFlags.Public Or Reflection.BindingFlags.Instance Or Reflection.BindingFlags.IgnoreCase)
            If pi Is Nothing Then Return False
            Dim v = pi.GetValue(obj)
            value = If(v IsNot Nothing, v.ToString(), Nothing)
            Return True
        Catch
            Return False
        End Try
    End Function
    ' Rejtett üzenetfogó ablak, ami a Broadcast üzenetre reagál
    Private NotInheritable Class SingleInstanceMsgWindow
        Inherits NativeWindow
        Implements IDisposable

        Private ReadOnly _msgId As UInteger
        Private ReadOnly _onShow As Action

        Public Sub New(msgId As UInteger, onShow As Action)
            _msgId = msgId
            _onShow = onShow

            Dim cp As New CreateParams()
            cp.Caption = "NapTeam_SingleInstance_MsgWin"
            cp.X = 0
            cp.Y = 0
            cp.Height = 0
            cp.Width = 0
            cp.Style = 0 ' láthatatlan
            Me.CreateHandle(cp)
        End Sub

        Protected Overrides Sub WndProc(ByRef m As Message)
            If m.Msg = _msgId Then
                Try
                    _onShow?.Invoke()
                Catch
                End Try
            End If
            MyBase.WndProc(m)
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            Try
                If Me.Handle <> IntPtr.Zero Then
                    Me.DestroyHandle()
                End If
            Catch
            End Try
        End Sub
    End Class

    Public Function GetComputer() As LhmComputer
        Return lhmComputer
    End Function
End Class

