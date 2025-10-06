Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports System.Numerics
Imports System.Text
Imports System.Windows.Forms
Imports Guna.UI2.WinForms
Imports Lhm = LibreHardwareMonitor.Hardware
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports SkiaSharp
Imports System.Diagnostics
Imports System.Reflection
Imports LhmComputer = LibreHardwareMonitor.Hardware.Computer
Public Class FormDashboard
    Inherits Form

    ' -- Osztályszintű mezők
    Private bg As PictureBox ' <-- ez osztályszintű legyen!
    Public RustDeskFut As Boolean = False
    Public lblPremium As Label
    Public lblAllapot As Label
    Public lblFigyelmeztetes As Label
    Private PictureBoxRobot As PictureBox
    Private btnGepeInfo As Button
    Private btnChat As Button
    Private btnKapcsolat As Button
    Private btnDiagnosztika As Button
    Private btnOptimalizalas As Button
    Private diagForm As FormDiagnosztika = Nothing
    Private szervizFlow As FlowLayoutPanel
    Private tipp As ToolTip
    Private lblHomersekletAdat As Label
    Private reklamPanel As Panel
    Private reklams As New List(Of Termek)
    Private kevertLista As New List(Of Tuple(Of Object, Boolean)) ' (Elem, IsReklamKep)
    Private currentIndex As Integer = 0
    Private _computerLibre As LibreHardwareMonitor.Hardware.Computer
    Private megnyitottChatAblak As FormChat = Nothing
    Private kapcsolatForm As FormKapcsolatChat = Nothing
    Private rendszerForm As FormRendszerInfo = Nothing
    Private checkTimer As Timer
    Private reviewPanel As FlowLayoutPanel
    Private gombPanel As FlowLayoutPanel
    Private WithEvents optimalizalasTimer As Timer
    Private currentStatusType As String = "info"    ' lehet "info", "warning", "error"
    Private currentStatusText As String = "Állapot: Rendben"
    Private statusPanel As Panel
    Private currentStatusColor As Color = Color.SteelBlue
    Private Const API_KEY As String = "SzuPeRTitK0s123!"  ' A PHP-ban lévő kulcs legyen!
    Private szervizElPanel As Panel
    Private WithEvents buborek As TippBuborek
    Private lblVerzio As Label
    Private WithEvents diagnosztikaTimer As New Timer() With {.Interval = 600000} ' 10 perc
    Private WithEvents homersekletTimer As New System.Windows.Forms.Timer()
    Private homersekletCounter As Integer = 0
    Private lastTempLogUtc As DateTime = DateTime.MinValue
    Private DetailedTempLogging As Boolean = False ' ha True, engedélyezed a szenzoronkénti sorokat
    Private ReadOnly compRef As LibreHardwareMonitor.Hardware.Computer
    Friend panelMain As Panel
    Friend panelReklam As Panel
    Private alertsPanel As Panel
    Private logRow As Panel
    Private logLabel As Control
    Private mlStatus As MarqueeLabel
    Private szervizScroll As ThinScroll
    Private reklamNev As Label
    Private _logInitDone As Boolean
    Private _tipsInitDone As Boolean
    Private trayIcon As NotifyIcon
    Private contextMenu As ContextMenuStrip
    Private rustDeskMenu As ToolStripMenuItem
    Private ReadOnly _lhmLock As New Object()
    Private _robotGif As Image
    Private _robotGifStream As MemoryStream
    Private ReadOnly _robotLock As New Object()
    Private _robotTimer As New Timer() With {.Interval = 80}
    Private _robotPaintHandler As PaintEventHandler
    Private _robotTickHandler As EventHandler
    Private _lhmOpened As Boolean                 ' LHM állapot
    Private logoImage As Image                    ' Ha használod valahol, maradjon
    Private closeTimer As System.Windows.Forms.Timer



    Dim reklamLapozTimer As New System.Windows.Forms.Timer() With {.Interval = 6000}
    Dim lejartTimer As New System.Windows.Forms.Timer() With {.Interval = 2000}
    Dim pozTimer As New System.Windows.Forms.Timer() With {.Interval = 50}
    Dim premiumTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Dim inditoTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
    Dim theme = ThemeManager.GetCurrentTheme()

    ' ----- Termék/adatstruktúra -----
    Public Class Termek
        Public Property nev As String
        Public Property link As String
        Public Property rovid_leiras As String
        Public Property ar As String
        Public Property kep As String
        Public Property cpu As String
        Public Property ram As String
        Public Property ssd As String
        Public Property hdd As String
        Public Property vga As String
        Public Property kijelzo As String
    End Class
    <System.Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function ShowScrollBar(hWnd As IntPtr, wBar As Integer, bShow As Boolean) As Boolean
    End Function
    Private Const SB_HORZ As Integer = 0

    ' --- Szervizelőzmények UI elemei osztályszinten ---

    Private lblKarbantartasok As Label
    Private gunaScroll As Guna.UI2.WinForms.Guna2VScrollBar


    Private Sub LoadRobotFromEmbedded()
        Dim resName = "NapTeamClient.robot_integet.gif"

        Dim asm = Assembly.GetExecutingAssembly()
        Using s = asm.GetManifestResourceStream(resName)
            If s Is Nothing Then Throw New FileNotFoundException("Hiányzó embedded: " & resName)
            Dim bytes(CInt(s.Length) - 1) As Byte
            s.Read(bytes, 0, bytes.Length)
            _robotGifStream = New MemoryStream(bytes, writable:=False)
            _robotGif = Image.FromStream(_robotGifStream)
        End Using

        ' nevezett handlerek, hogy később RemoveHandler menjen
        _robotPaintHandler = AddressOf Robot_Paint
        AddHandler PictureBoxRobot.Paint, _robotPaintHandler

        _robotTickHandler = AddressOf Robot_Tick
        AddHandler _robotTimer.Tick, _robotTickHandler
        _robotTimer.Start()
    End Sub

    Private Sub Robot_Paint(sender As Object, e As PaintEventArgs)
        SyncLock _robotLock
            If _robotGif IsNot Nothing Then
                ImageAnimator.UpdateFrames(_robotGif)     ' UI szálon
                e.Graphics.DrawImage(_robotGif, PictureBoxRobot.ClientRectangle)
            End If
        End SyncLock
    End Sub

    Private Sub Robot_Tick(sender As Object, e As EventArgs)
        PictureBoxRobot.Invalidate()
    End Sub


    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        Try
            ' a saját cuccaid...
            closeTimer?.Stop()
            closeTimer?.Dispose()
            logoImage?.Dispose()

            ' ROBOT: időzítő és handlerek
            If _robotTimer IsNot Nothing Then
                Try
                    If _robotTickHandler IsNot Nothing Then
                        RemoveHandler _robotTimer.Tick, _robotTickHandler
                    End If
                Catch
                End Try
                _robotTimer.Stop()
                _robotTimer.Dispose()
                _robotTimer = Nothing
            End If

            If PictureBoxRobot IsNot Nothing Then
                Try
                    If _robotPaintHandler IsNot Nothing Then
                        RemoveHandler PictureBoxRobot.Paint, _robotPaintHandler
                    End If
                Catch
                End Try
                PictureBoxRobot.Image = Nothing ' ne tartson fogva GDI erőforrást
            End If

            SyncLock _robotLock
                If _robotGif IsNot Nothing Then
                    _robotGif.Dispose()
                    _robotGif = Nothing
                End If
                If _robotGifStream IsNot Nothing Then
                    _robotGifStream.Dispose() ' single-file publishnél is fontos
                    _robotGifStream = Nothing
                End If
            End SyncLock
        Finally
            MyBase.OnFormClosed(e)
        End Try
    End Sub



    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            If _robotGif IsNot Nothing Then

                _robotGif.Dispose()
                _robotGif = Nothing
            End If
            _robotGifStream?.Dispose()
            _robotGifStream = Nothing
        End If
        MyBase.Dispose(disposing)
    End Sub

    Private Sub EnsureLhmOpen()
        SyncLock _lhmLock
            If Not _lhmOpened Then
                Try
                    _computerLibre.Open()
                    _lhmOpened = True
                Catch
                    ' ha nem sikerül, marad false – a hívó majd lekezeli
                End Try
            End If
        End SyncLock
    End Sub
    Public Sub New(comp As LhmComputer)
        If comp IsNot Nothing Then
            _computerLibre = comp
        Else
            _computerLibre = New LhmComputer() With {.IsCpuEnabled = True}
            _computerLibre.Open()
            _lhmOpened = True ' <-- itt jelezzük, hogy megnyitottuk
        End If
        compRef = _computerLibre  ' <-- EZ HIÁNYZOTT
        InitDashboard()
        AddHandler Me.Resize, AddressOf Ujrapozicionalas
        ApplyTheme()
    End Sub

    Private Function ShouldLogTemps(Optional seconds As Integer = 10) As Boolean
        Dim nowUtc = DateTime.UtcNow
        If (nowUtc - lastTempLogUtc).TotalSeconds >= seconds Then
            lastTempLogUtc = nowUtc
            Return True
        End If
        Return False
    End Function
    Public Async Function ApplyTheme() As Task
        If Parent?.Tag?.ToString() = "no-theme" Then Return

        Dim theme = ThemeManager.GetCurrentTheme()
        Me.BackColor = theme.BackColor
        Me.ForeColor = theme.ForeColor

        ' 1) Felső státuszsor (állapotsáv) - mindig explicit!
        If statusPanel IsNot Nothing Then
            lblPremium.Tag = "no-theme"
            statusPanel.BackColor = currentStatusColor
            lblAllapot.BackColor = currentStatusColor
            If lblPremium?.Tag?.ToString() <> "no-theme" Then
                lblPremium.BackColor = currentStatusColor
            End If

        End If

        ' 2) Háttérkép kezelése (ha PictureBox)
        If bg IsNot Nothing Then
            If theme.BackColor.GetBrightness() < 0.5 Then
                bg.BackColor = theme.BackColor
                bg.Image = Nothing
            Else
                bg.Image = LoadEmbeddedImage("NapTeamClient.gradient_background.png")
                bg.BackColor = Color.Transparent
            End If
        End If

        ' 3) Rekurzívan minden vezérlőre
        For Each ctrl As Control In Me.Controls
            ApplyThemeToControl(ctrl, theme)
        Next

        UpdateStatusBarColors()
        FrissitsdAllapotSavat(currentStatusText, currentStatusType)
        Await Task.Delay(500) ' Biztosítsuk, hogy ApplyTheme már lefutott
        Await FrissitsPremiumFeliratAsync(PremiumStatus.IsPremium, PremiumStatus.GetLejarDatumDisplay())


        ' FIGYELEM: Prémium státuszt külön async metódus hív le!
        ' Hívd meg például így: Await FrissitsPremiumFeliratAsync() a Form_Shown eseményben
    End Function



    Private Sub ApplyThemeToControl(ctrl As Control, theme As ThemeManager.ThemeColors)
        ' ⛔️ Prémium label teljes kizárása – saját maga és gyermekként is
        If ctrl Is lblPremium OrElse ctrl.Tag?.ToString() = "no-theme" Then
            Logger.Log("⚠️ lblPremium témázás kihagyva")
            Return
        End If

        If TypeOf ctrl Is Panel Or TypeOf ctrl Is FlowLayoutPanel Or TypeOf ctrl Is TableLayoutPanel Then
            ctrl.BackColor = theme.PanelBackColor
            ctrl.ForeColor = theme.ForeColor

        ElseIf TypeOf ctrl Is Button Then
            ctrl.BackColor = theme.ButtonBackColor
            ctrl.ForeColor = theme.ForeColor

        ElseIf TypeOf ctrl Is Label Then
            ' ⚠️ Állapotsáv címke külön kezelése
            If ctrl Is lblAllapot Then
                ctrl.BackColor = theme.AccentColor
                ctrl.ForeColor = theme.ForeColor
                ctrl.Font = New Font("Segoe UI", 11, FontStyle.Bold)
            Else
                ctrl.ForeColor = theme.ForeColor
                ctrl.BackColor = theme.PanelBackColor
            End If

        ElseIf TypeOf ctrl Is LinkLabel Then
            Dim ll As LinkLabel = CType(ctrl, LinkLabel)
            If theme.BackColor.GetBrightness() < 0.5 Then
                ll.LinkColor = Color.FromArgb(66, 103, 178)
                ll.ActiveLinkColor = Color.LightSkyBlue
                ll.VisitedLinkColor = Color.MediumSlateBlue
                ll.ForeColor = Color.FromArgb(66, 103, 178)
            Else
                ll.LinkColor = theme.AccentColor
                ll.ActiveLinkColor = theme.AccentColor
                ll.VisitedLinkColor = theme.AccentColor
                ll.ForeColor = theme.AccentColor
            End If
            ll.BackColor = theme.PanelBackColor

        ElseIf TypeOf ctrl Is PictureBox Then
            ctrl.BackColor = theme.PanelBackColor

        ElseIf TypeOf ctrl Is TextBox Or TypeOf ctrl Is RichTextBox Then
            ctrl.BackColor = theme.BackColor
            ctrl.ForeColor = theme.ForeColor

        ElseIf TypeOf ctrl Is ComboBox Then
            ctrl.BackColor = theme.BackColor
            ctrl.ForeColor = theme.ForeColor

        ElseIf TypeOf ctrl Is TriSwitch Then
            CType(ctrl, TriSwitch).ApplyTheme(theme)
        End If

        ' ⛔️ Ne rekurzáljunk le, ha ez a prémium label (ha pl. panelen van benne)
        For Each child As Control In ctrl.Controls
            If child IsNot lblPremium AndAlso child.Tag?.ToString() <> "no-theme" Then
                ApplyThemeToControl(child, theme)
            End If
        Next
    End Sub




    Public Async Function FrissitsPremiumFeliratAsync(premium As Boolean, lejar As String) As Task
        If premium AndAlso String.IsNullOrWhiteSpace(lejar) Then Return
        If lblPremium Is Nothing Then Return

        If lblPremium.InvokeRequired Then
            lblPremium.Invoke(Async Sub() Await FrissitsPremiumFeliratAsync(premium, lejar))
            Return
        End If

        Dim lejaratSzoveg = ""
        Dim dt As DateTime
        If Not String.IsNullOrWhiteSpace(lejar) AndAlso DateTime.TryParse(lejar, dt) Then
            lejaratSzoveg = $" ({dt:yyyy.MM.dd}-ig)"
        End If

        Dim ujSzoveg As String = If(premium, "🌟 Prémium ügyfél" & lejaratSzoveg, "Alap ügyfél – Próbálja ki a Prémiumot!")

        If lblPremium.Text = ujSzoveg Then Return

        lblPremium.Text = ujSzoveg

        If premium Then
            lblPremium.Font = New Font("Segoe UI", 13, FontStyle.Bold)
            lblPremium.ForeColor = Color.FromArgb(255, 215, 0)
            lblPremium.BackColor = Color.Transparent
        Else
            lblPremium.Font = New Font("Segoe UI", 11, FontStyle.Regular)
            lblPremium.ForeColor = ThemeManager.GetCurrentTheme().ForeColor
            lblPremium.BackColor = ThemeManager.GetCurrentTheme().AccentColor
        End If

        RemoveHandler lblPremium.Click, AddressOf lblPremium_Click
        AddHandler lblPremium.Click, AddressOf lblPremium_Click
        lblPremium.Cursor = Cursors.Hand
    End Function






    ' 👉 Külön eljárás a kattintásra
    Private Async Sub lblPremium_Click(sender As Object, e As EventArgs)
        Logger.Log("🟢 a prémium likre kattintott.")
        Await HttpService.KulddKattintasLogot("lblPremium link")
        Try
            Dim azonosito As String = SettingsService.Beallitasok.Azonosito
            If String.IsNullOrWhiteSpace(azonosito) Then Exit Sub

            Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            Logger.Log("❌ Hiba prémium fizetési oldal megnyitásakor: " & ex.ToString())
        End Try
    End Sub






    Private Async Function ToltsdBeSzervizElozmenyekAsync() As Task
        Dim sw As New Stopwatch()
        sw.Start()

        ' ---- Safe user log helper ----
        Dim SafeUserLog As Action(Of String) =
        Sub(msg As String)
            Try
                If Me IsNot Nothing AndAlso Me.GetType().GetMethod("UserLog") IsNot Nothing Then
                    Me.GetType().GetMethod("UserLog").Invoke(Me, New Object() {msg})
                End If
            Catch
            End Try
        End Sub

        Logger.Log("🧲 Szervizelőzmények betöltése indult...")
        SafeUserLog("🧲 Szervizelőzmények betöltése...")

        Dim theme = ThemeManager.GetCurrentTheme()

        ' ---- HOST ellenőrzés ----
        If szervizElPanel Is Nothing OrElse szervizElPanel.IsDisposed Then
            Logger.Log("❌ szervizElPanel nincs inicializálva.")
            SafeUserLog("❌ szervizElPanel nincs inicializálva.")
            Throw New InvalidOperationException("szervizElPanel nincs inicializálva.")
        End If
        szervizElPanel.AutoScroll = False

        ' ---- CONTENT létrehozása / újrakonfigurálása (FONTOS: előbb hozzuk létre, utána állítunk) ----
        If szervizFlow Is Nothing OrElse szervizFlow.IsDisposed Then
            szervizFlow = New FlowLayoutPanel With {
        .Dock = DockStyle.None,                 ' <-- NEM dokkoljuk
        .Location = New Point(0, 0),
        .AutoSize = True,
        .AutoSizeMode = AutoSizeMode.GrowAndShrink,
        .FlowDirection = FlowDirection.TopDown,
        .WrapContents = False,
        .AutoScroll = False,                    ' natív scroll NE legyen
        .BackColor = Color.Transparent,
        .Padding = New Padding(6),
        .Margin = New Padding(0),
        .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
    }
            szervizElPanel.Controls.Add(szervizFlow)

            ' !!! Ezt TÖRÖLD: a ThinScroll kezeli a görgőt
            'AddHandler szervizFlow.MouseWheel, ...
        Else
            szervizFlow.AutoScroll = False
            szervizFlow.Dock = DockStyle.None
            szervizFlow.Location = New Point(0, 0)
            szervizFlow.AutoSize = True
            szervizFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink
            szervizFlow.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
            szervizFlow.FlowDirection = FlowDirection.TopDown
            szervizFlow.WrapContents = False
            szervizFlow.Padding = New Padding(6)
        End If


        ' ---- Tartalom újratöltése ----
        szervizFlow.SuspendLayout()
        szervizFlow.Controls.Clear()

        Dim lblCim As New Label With {
        .Text = "🔧 Szervizelőzmények",
        .Font = New Font("Segoe UI", 12, FontStyle.Bold),
        .ForeColor = theme.ForeColor,
        .AutoSize = True,
        .Margin = New Padding(10, 14, 10, 4)
    }
        szervizFlow.Controls.Add(lblCim)

        ' ---- Adatlekérés ----
        Dim szervizList As List(Of SzervizEl) = Nothing
        Dim root As JObject = Nothing
        Dim figyDict As New Dictionary(Of String, Integer) ' típus_norm -> napok

        Dim NormalizeKey As Func(Of String, String) =
        Function(s As String) As String
            If String.IsNullOrWhiteSpace(s) Then Return ""
            Dim t = s.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            t = New String((From c In t
                            Where Globalization.CharUnicodeInfo.GetUnicodeCategory(c) <>
                                  Globalization.UnicodeCategory.NonSpacingMark).ToArray())
            t = t.Replace(" ", "_")
            Return t
        End Function
        Try
            Dim azonosito As String = Trim(SettingsService.Beallitasok.Azonosito)

            ' --- védőellenőrzés: ha nincs azonosító, ne kérjünk le semmit ---
            If String.IsNullOrWhiteSpace(azonosito) Then
                Logger.Log("❌ Azonosító hiányzik – nem kérünk le szervizelőzményeket.")
                SafeUserLog("❌ Nincs beállított gépazonosító.")
                szervizList = New List(Of SzervizEl)()
            Else
                Dim baseUrl As String = "https://www.nap-team.hu/szerviz-api/get_szervizelozmeny.php"
                Dim url As String = baseUrl & "?gep_azonosito=" & Uri.EscapeDataString(azonosito) & "&key=" & API_KEY


                SafeUserLog("🌐 Szerver megkérdezése...")

                Using cli As New HttpClient() With {.Timeout = TimeSpan.FromSeconds(12)}
                    Dim json = Await cli.GetStringAsync(url)
                    root = JObject.Parse(json)

                    Dim statusVal = root("status")?.ToString()
                    Logger.Log($"✅ Szerver státusz: {statusVal}")

                    If statusVal = "error" Then
                        Dim msg = root("message")?.ToString()
                        Logger.Log("⚠️ Szerver hiba: " & msg)
                        SafeUserLog("⚠️ Szerver hiba az előzmények letöltése közben.")
                        MessageBox.Show("Szerver hiba: " & msg, "Szervizelőzmények", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                        szervizList = New List(Of SzervizEl)()
                    Else
                        If root.ContainsKey("elozmenyek") AndAlso root("elozmenyek").Type = JTokenType.Array Then
                            szervizList = root("elozmenyek").ToObject(Of List(Of SzervizEl))()
                        Else
                            szervizList = New List(Of SzervizEl)()
                        End If

                        Logger.Log($"📦 Előzmények darabszám: {szervizList.Count}")

                        ' --- figyelmeztetés-szabályok beolvasása változatlanul ---
                        ' --- Figyelmeztetések feldolgozása ---
                        figyDict.Clear()
                        If root IsNot Nothing AndAlso root.ContainsKey("figyelmeztetesek") Then
                            Dim raw = root("figyelmeztetesek").ToObject(Of Dictionary(Of String, Integer))()
                            For Each kvp In raw
                                Dim norm = NormalizeKey(kvp.Key)
                                If String.IsNullOrWhiteSpace(norm) Then Continue For
                                If Not figyDict.ContainsKey(norm) Then
                                    figyDict(norm) = kvp.Value
                                End If
                            Next
                            Logger.Log($"🔔 Figyelmeztetés-típusok: {figyDict.Count}")
                        End If

                    End If
                End Using

                ' --- CSAK SAJÁT GÉP REKORDJAI maradjanak ---
                Try
                    Dim meAzo As String = azonosito
                    szervizList = szervizList.
                        Where(Function(el)
                                  If el Is Nothing Then Return False
                                  Dim rec As String = Nothing
                                  Try : rec = CStr(CallByName(el, "gep_azonosito", CallType.Get)) : Catch : End Try
                                  If String.IsNullOrWhiteSpace(rec) Then
                                      Try : rec = CStr(CallByName(el, "Azonosito", CallType.Get)) : Catch : End Try
                                  End If
                                  If String.IsNullOrWhiteSpace(rec) Then
                                      Try : rec = CStr(CallByName(el, "azonosito", CallType.Get)) : Catch : End Try
                                  End If
                                  If String.IsNullOrWhiteSpace(rec) Then Return True ' ha nincs mező, engedjük
                                  Return String.Equals(rec.Trim(), meAzo, StringComparison.OrdinalIgnoreCase)
                              End Function).
                        ToList()
                    Logger.Log($"✅ Saját rekordok: {szervizList.Count}")
                Catch exFilt As Exception
                    Logger.Log("⚠️ Azonosítóra szűrés hiba: " & exFilt.Message)
                End Try
            End If


            Logger.Log($"🔔 Figyelmeztetés-típusok: {figyDict.Count}")


        Catch ex As Exception
            Logger.Log("💥 Letöltési hiba: " & ex.Message)
            SafeUserLog("💥 Nem sikerült letölteni az előzményeket.")
            MessageBox.Show("Nem sikerült letölteni az előzményeket: " & ex.Message,
                        "Szervizelőzmények", MessageBoxButtons.OK, MessageBoxIcon.Error)
            szervizList = New List(Of SzervizEl)
            figyDict.Clear()
        End Try

        Dim vanElozmeny As Boolean = (szervizList IsNot Nothing AndAlso szervizList.Count > 0)

        ' ---- Figyelmeztetések ----
        Dim esedekesDb As Integer = 0
        If vanElozmeny Then
            Dim tipusUtolsok As New Dictionary(Of String, Date)(StringComparer.OrdinalIgnoreCase)
            For Each el In szervizList
                Dim tipusNorm = NormalizeKey(If(el.tipus, ""))
                If String.IsNullOrWhiteSpace(tipusNorm) Then Continue For
                If Not figyDict.ContainsKey(tipusNorm) Then Continue For
                If Not tipusUtolsok.ContainsKey(tipusNorm) OrElse el.datum > tipusUtolsok(tipusNorm) Then
                    tipusUtolsok(tipusNorm) = el.datum
                End If
            Next

            Dim figySzovegek As New List(Of String)
            For Each kvp In tipusUtolsok
                Dim tipusNorm = kvp.Key
                Dim utolso = kvp.Value
                Dim napok = figyDict(tipusNorm)
                Dim kov = utolso.AddDays(napok)
                Dim hatralevo = (kov - Date.Today).Days

                Dim pretty = tipusNorm.Replace("_", " ")
                Dim sor = $"🔧 {Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(pretty)} – {kov:yyyy.MM.dd} (Még {hatralevo} a következő ajánlott szervizig)"
                If hatralevo <= 0 Then
                    sor &= " ⚠️ Esedékes!"
                    esedekesDb += 1
                End If
                figySzovegek.Add(sor)
            Next

            For Each sor In figySzovegek
                Dim w As Integer = Math.Max(240, szervizFlow.ClientSize.Width - 12)

                Dim lbl As New Label With {
    .Text = sor,
    .Font = New Font("Segoe UI", 10),
    .ForeColor = If(sor.Contains("Esedékes"), Color.OrangeRed, theme.ForeColor),
    .AutoSize = True,                  ' ← hagyja a szöveget teljes hosszban
    .MaximumSize = New Size(0, 0),     ' ← ne tördeljen sorba
    .Margin = New Padding(6, 2, 6, 2),
    .TextAlign = ContentAlignment.MiddleLeft,
    .Tag = "warn-line"
}
                szervizFlow.Controls.Add(lbl)
            Next
            ' <<< IDE jön >>>
            Dim text = String.Join(Environment.NewLine, figySzovegek)
            If text <> "" Then
                Dim w As Integer = Math.Max(240, szervizFlow.ClientSize.Width - 12) 'kártya-szélesség képlete
                lblKarbantartasok.MaximumSize = New Size(w, 0)
                lblKarbantartasok.Text = text
                lblKarbantartasok.Visible = True
            Else
                lblKarbantartasok.Visible = False
            End If
            If esedekesDb > 0 Then
                Dim trayApp = TryCast(Application.OpenForms.OfType(Of TrayApp)().FirstOrDefault(), TrayApp)
                If trayApp IsNot Nothing Then
                    trayApp.ShowNotification("🔧 Ajánlott karbantartás! Egy vagy több karbantartás esedékes. Nézze meg a szervizelőzmények alatt!")
                End If
                SafeUserLog($"⚠️ {esedekesDb} karbantartás esedékes.")
            End If
        Else
            Logger.Log("ℹ️ Nincs szervizelőzmény ehhez az azonosítóhoz — figyelmeztetések elrejtve.")
        End If

        ' ---- Kártyák ----
        Dim kartyaDb As Integer = 0
        Dim ContentW As Func(Of Integer) =
    Function() Math.Max(240, szervizElPanel.ClientSize.Width - 24)

        For Each e In szervizList
            Dim kartya As New Panel With {
        .Width = ContentW(),
        .Height = 64,
        .MinimumSize = New Size(240, 60),
        .Margin = New Padding(6, 4, 6, 6),
        .BackColor = If(theme.BackColor.GetBrightness() < 0.5, Color.FromArgb(36, 36, 36), Color.White),
        .BorderStyle = BorderStyle.FixedSingle
    }
            ' --- dátum címke: 1 sor, nem tördel, nincs "..." ---
            Dim lblDatum As New Label With {
    .Text = e.datum.ToString("yyyy.MM.dd"),
    .Font = New Font("Segoe UI", 10, FontStyle.Bold),
    .ForeColor = theme.ForeColor,
    .Dock = DockStyle.Top,
    .AutoSize = False,               ' fontos: ne méretezze magát
    .AutoEllipsis = False,           ' tiltsuk az ellipszist
    .UseMnemonic = False,            ' ne kezeljen &-t
    .Height = 22,                    ' fix, egysoros magasság
    .TextAlign = ContentAlignment.MiddleLeft,
    .Padding = New Padding(10, 0, 10, 0),
    .Margin = New Padding(0)
}
            kartya.Controls.Add(lblDatum)

            Dim lblLeiras As New Label With {
        .Text = If(e.leiras, ""),
        .Font = New Font("Segoe UI", 10),
        .ForeColor = theme.ForeColor,
        .AutoSize = True,
        .MaximumSize = New Size(kartya.Width - 20, 0),
        .Padding = New Padding(10, 0, 10, 0)
    }
            lblLeiras.Location = New Point(0, lblDatum.Bottom + 2)
            kartya.Controls.Add(lblLeiras)

            Dim lblJobb As New Label With {
        .Text = $"{e.osszeg} Ft – {e.statusz}",
        .Font = New Font("Segoe UI", 10, FontStyle.Bold),
        .ForeColor = If(If(e.statusz, "").ToLower().Contains("fizetve"), Color.ForestGreen, Color.Goldenrod),
        .BackColor = kartya.BackColor,
        .AutoSize = True
    }
            lblJobb.Tag = "no-theme"
            kartya.Controls.Add(lblJobb)

            AddHandler kartya.SizeChanged,
        Sub()
            lblLeiras.MaximumSize = New Size(kartya.Width - 20, 0)
            lblLeiras.Location = New Point(0, lblDatum.Bottom + 2)
            lblJobb.Location = New Point(kartya.Width - lblJobb.Width - 12,
                                         Math.Max(lblLeiras.Bottom, lblDatum.Bottom) + 8)
            kartya.Height = Math.Max(lblLeiras.Bottom, lblJobb.Bottom) + 8
        End Sub

            szervizFlow.Controls.Add(kartya)
            kartyaDb += 1
        Next
        Logger.Log($"🗂 Kártyák kirakva: {kartyaDb} db")
        Dim ReflowCards As Action =
    Sub()
        Dim W = Math.Max(240, szervizElPanel.ClientSize.Width - 24)
        For Each p As Control In szervizFlow.Controls
            If TypeOf p Is Panel Then p.Width = W
        Next
        szervizFlow.PerformLayout()
    End Sub

        ReflowCards()
        AddHandler szervizElPanel.Resize, Sub() ReflowCards()

        If (szervizList Is Nothing OrElse szervizList.Count = 0) Then
            Dim lblUres As New Label With {
            .Text = "Nincs még szervizelőzmény ezen az eszközön.",
            .Font = New Font("Segoe UI", 10, FontStyle.Italic),
            .ForeColor = Color.Gray,
            .AutoSize = True,
            .Margin = New Padding(10, 6, 10, 6)
        }
            szervizFlow.Controls.Add(lblUres)
            Logger.Log("ℹ️ Nincsenek előzmények – üres állapot megjelenítve.")
        End If

        szervizFlow.ResumeLayout()
        szervizFlow.PerformLayout() ' AutoSize/PreferredSize frissítése

        ' ---- szélességigazító helper (kártyák + karbantartás label) ----
        Dim FixW As Action =
    Sub()
        Dim w = Math.Max(240, szervizFlow.ClientSize.Width - 12)
        ' karbantartás szöveg tördelési szélessége a kártyákhoz igazítva
        If lblKarbantartasok IsNot Nothing Then
            lblKarbantartasok.MaximumSize = New Size(w, 0)
        End If
        ' kártyák és bennük lévő tördelhető label-ek igazítása
        For Each p In szervizFlow.Controls.OfType(Of Panel)()
            p.Width = w
            For Each lab In p.Controls.OfType(Of Label)()
                If lab.MaximumSize.Width > 0 Then lab.MaximumSize = New Size(p.Width - 20, 0)
            Next
        Next
    End Sub

        ' ... itt már lefutott: szervizFlow.ResumeLayout() : szervizFlow.PerformLayout()

        FixW()                                     ' <- MOST hívd először
        AddHandler szervizElPanel.Resize, Sub() FixW()

        ' ---- THIN SCROLL bekötés (egyszer) ----
        If szervizScroll Is Nothing Then
            szervizScroll = ThinScroll.Attach(szervizElPanel, szervizFlow, thickness:=4)
            AddHandler szervizFlow.ControlAdded, Sub() FixW()   ' <- PerformLayout helyett FixW
            AddHandler szervizFlow.ControlRemoved, Sub() FixW() ' <- PerformLayout helyett FixW
        Else
            FixW() ' ha már volt attach, akkor is igazítsunk
        End If


        sw.Stop()
        Logger.Log($"✅ Szervizelőzmények betöltve. Idő: {sw.ElapsedMilliseconds} ms")
        SafeUserLog("✅ Szervizelőzmények betöltve.")
    End Function





    Private Sub KillHorizontalScroll(p As ScrollableControl)
        ' VB WinForms trükk: nullázzuk a HScroll maximumát és tüntessük el
        p.HorizontalScroll.Maximum = 0
        p.HorizontalScroll.Visible = False
        p.HorizontalScroll.Enabled = False
        ' Biztos ami biztos: ne legyen vízszintes minimumméret sem
        Dim cur = p.AutoScrollMinSize
        p.AutoScrollMinSize = New Size(0, cur.Height)
    End Sub
    Private Sub PozicionaldRobotot()
        If PictureBoxRobot Is Nothing OrElse PictureBoxRobot.IsDisposed Then Return
        If panelMain Is Nothing OrElse panelMain.IsDisposed Then Return
        If szervizElPanel Is Nothing OrElse szervizElPanel.IsDisposed Then Return

        ' Robot a panelMain-en, a szervizElPanel melletti sáv közepére
        Dim bal As Integer = szervizElPanel.Right
        Dim jobb As Integer = panelMain.ClientSize.Width
        Dim x As Integer = bal + ((jobb - bal - PictureBoxRobot.Width) \ 2)

        Dim extra As Integer = 8 ' ennyivel lejjebb
        Dim y As Integer = szervizElPanel.Top + ((szervizElPanel.Height - PictureBoxRobot.Height) \ 2) + extra
        Dim minTop As Integer = If(alertsPanel IsNot Nothing, alertsPanel.Bottom + 6, 6)
        y = Math.Max(minTop, y)
        PictureBoxRobot.Location = New Point(Math.Max(bal, x), y)
        PictureBoxRobot.BringToFront()

    End Sub
    ' Beágyazott PNG betöltése fájlnév alapján (pl. "help_icon_32.png")
    Private Function LoadEmbeddedImageByFileName(fileName As String) As Image
        Dim asm = Assembly.GetExecutingAssembly()
        Dim hit = asm.GetManifestResourceNames().
              FirstOrDefault(Function(n) n.EndsWith("." & fileName, StringComparison.OrdinalIgnoreCase))
        If String.IsNullOrEmpty(hit) Then Return Nothing
        Using s = asm.GetManifestResourceStream(hit)
            Using ms As New MemoryStream()
                s.CopyTo(ms) : ms.Position = 0
                Using tmp As Image = Image.FromStream(ms)
                    Return CType(tmp.Clone(), Image)   ' ← KLÓNOZÁS!
                End Using
            End Using
        End Using
    End Function

    Private Async Sub InitDashboard()
        FrissitsdAllapotSavat("⏳ Adatok betöltése...", "warning")




        ' --- Fő ablak paraméterek
        Me.Text = "NAP-TEAM Szervizfigyelő"
        Me.FormBorderStyle = FormBorderStyle.FixedSingle
        Me.MaximizeBox = False
        Me.Size = New Size(820, 700)
        Me.MinimumSize = New Size(720, 640)
        Me.BackColor = ThemeManager.GetCurrentTheme().BackColor
        Me.DoubleBuffered = True

        Dim theme = ThemeManager.GetCurrentTheme()

        ' Háttér – mindenképp legalul
        bg = New PictureBox() With {.Dock = DockStyle.Fill, .SizeMode = PictureBoxSizeMode.StretchImage}
        tipp = New ToolTip()
        If theme.BackColor.GetBrightness() < 0.5 Then
            bg.BackColor = theme.BackColor : bg.Image = Nothing
        Else
            bg.Image = LoadEmbeddedImage("NapTeamClient.gradient_background.png")
            bg.BackColor = Color.Transparent
        End If
        Me.Controls.Add(bg)
        bg.SendToBack()


        ' --- Állapot + Prémium státusz egy blokkban ---
        ' -- statusPanel
        statusPanel = New Panel With {
    .Dock = DockStyle.Top,
    .Height = 40,
    .BackColor = currentStatusColor,
    .Padding = New Padding(0),
    .Margin = New Padding(0)
}

        lblAllapot = New Label With {
    .Name = "lblAllapot",
    .AutoSize = False,
    .Dock = DockStyle.Left,
    .Width = 340,
    .TextAlign = ContentAlignment.MiddleLeft,
    .Font = New Font("Segoe UI", 11, FontStyle.Bold),
    .BackColor = currentStatusColor,
    .ForeColor = theme.ForeColor,
    .Text = "✔ Állapot: Rendben",
    .Padding = New Padding(15, 0, 0, 0)
}

        lblPremium = New Label With {
    .Name = "lblPremium",
    .AutoSize = True,
    .Dock = DockStyle.Right,
    .Width = 170,
    .TextAlign = ContentAlignment.MiddleRight,
    .Font = New Font("Segoe UI", 13, FontStyle.Bold),
    .BackColor = currentStatusColor,
    .Visible = True,
    .Padding = New Padding(0, 0, 15, 0)
}




        statusPanel.Controls.Add(lblAllapot)
        statusPanel.Controls.Add(lblPremium)
        Me.Controls.Add(statusPanel)

        ' --- Marquee sáv a státuszsávban (indító üzenethez) ---
        mlStatus = New MarqueeLabel With {
    .Dock = DockStyle.Fill,
    .HighlightEnabled = False,         ' egyszínű háttér a statusPanelé
    .CenterWhenFits = True,
    .BandPadding = 12,
    .TextColor = ThemeManager.GetCurrentTheme().ForeColor
}
        statusPanel.Controls.Add(mlStatus)
        mlStatus.BringToFront()

        ' Amíg a log feláll, rejtsük a fix címkét, és mutassunk indító szöveget
        lblAllapot.Visible = False
        mlStatus.StartLoading("⏳ Napló betöltése")



        panelMain = New Panel With {.Dock = DockStyle.Fill, .BackColor = Color.Transparent}
        Me.Controls.Add(panelMain)

        alertsPanel = New Panel With {
    .Dock = DockStyle.Top,
    .AutoSize = True,
    .AutoSizeMode = AutoSizeMode.GrowAndShrink,
    .BackColor = Color.Transparent
}
        panelMain.Controls.Add(alertsPanel)

        lblHomersekletAdat = New Label With {
    .Text = "",
    .Visible = False,
    .Font = New Font("Segoe UI", 10),
    .Dock = DockStyle.Top,
    .Height = 20,
    .ForeColor = If(theme.BackColor.GetBrightness() < 0.5, Color.WhiteSmoke, Color.Black)
}
        alertsPanel.Controls.Add(lblHomersekletAdat)

        ' Figyelmeztetés és hőmérséklet adat
        lblFigyelmeztetes = New Label With {
    .Text = "Túlmelegedés gyanúja – ajánlott szerviz!",
    .Font = New Font("Segoe UI", 10, FontStyle.Bold),
    .ForeColor = theme.ForeColor,
    .BackColor = Color.OrangeRed,
    .Height = 35,
    .Dock = DockStyle.Top,
    .TextAlign = ContentAlignment.MiddleLeft,
    .Padding = New Padding(15, 0, 0, 0),
    .Visible = False
}
        alertsPanel.Controls.Add(lblFigyelmeztetes)





        PictureBoxRobot = New PictureBox() With {
    .Size = New Size(130, 130),
    .SizeMode = PictureBoxSizeMode.Zoom,
    .BackColor = Color.Transparent,
    .Anchor = AnchorStyles.Top Or AnchorStyles.Right
}

        panelMain.Controls.Add(PictureBoxRobot)

        PictureBoxRobot.BringToFront()

        ' --- Fő gombok (EGYSZER, csak gombPanel!) ---
        btnGepeInfo = CreateStyledButton("Információk", LoadEmbeddedImage("NapTeamClient.diagram.png"))
        btnDiagnosztika = CreateStyledButton("Diagnosztika", LoadEmbeddedImage("NapTeamClient.diagnosztika.png"))
        btnOptimalizalas = CreateStyledButton("Optimalizálás", LoadEmbeddedImage("NapTeamClient.optmalize.png"))
        btnChat = CreateStyledButton("Távsegítség", LoadEmbeddedImage("NapTeamClient.chat.png"))
        btnKapcsolat = CreateStyledButton("Kapcsolat", LoadEmbeddedImage("NapTeamClient.mail.png"))

        ' Diagnosztika gomb (engedélyezés + handler)
        btnDiagnosztika.Enabled = True
        btnDiagnosztika.BackColor = If(PremiumStatus.IsPremium, theme.ButtonBackColor, Color.Gainsboro)
        btnDiagnosztika.ForeColor = If(PremiumStatus.IsPremium, theme.ForeColor, Color.Gray)
        AddHandler btnDiagnosztika.Click, AddressOf DiagnosztikaKattintasHandler

        ' Optimalizálás gomb (tooltip + handler)
        btnOptimalizalas.Enabled = True
        btnOptimalizalas.BackColor = If(PremiumStatus.IsPremium, theme.ButtonBackColor, Color.Gainsboro)
        btnOptimalizalas.ForeColor = If(PremiumStatus.IsPremium, theme.ForeColor, Color.Gray)
        tipp.SetToolTip(btnOptimalizalas, "Gyors szoftveres tisztítás, csak prémium ügyfeleknek! Nem helyettesíti a szervizt!")
        AddHandler btnOptimalizalas.Click, AddressOf BtnOptimalizalasKattintasHandler

        Dim sugoIkon As Image = If(Me.DeviceDpi > 120,
                           LoadEmbeddedImageByFileName("help_icon_48.png"),
                           LoadEmbeddedImageByFileName("help_icon_32.png"))
        Dim btnSugo As Button = CreateStyledButton("Súgó", sugoIkon)
        AddHandler btnSugo.Click, Sub() OpenHelpForm()


        ' --- FlowLayoutPanel a főgomboknak ---
        gombPanel = New FlowLayoutPanel With {
    .FlowDirection = FlowDirection.LeftToRight,
    .AutoSize = True,
    .AutoSizeMode = AutoSizeMode.GrowAndShrink,
    .BackColor = theme.PanelBackColor,
    .Padding = New Padding(0),
    .Margin = New Padding(0)
}

        ' --- Gombok sorrendje ---
        gombPanel.Controls.Add(btnGepeInfo)
        gombPanel.Controls.Add(btnDiagnosztika)
        gombPanel.Controls.Add(btnOptimalizalas)
        gombPanel.Controls.Add(btnChat)
        gombPanel.Controls.Add(btnKapcsolat)
        gombPanel.Controls.Add(btnSugo) ' ← Kapcsolat után, csak ikon

        panelMain.Controls.Add(gombPanel)



        ' Előző reviewPanel helyett:
        ' --- SZERVIZ ELŐZMÉNYEK PANEL (fejléc + karb. + kártyák) ---
        szervizElPanel = New Panel() With {
    .Left = 16,
    .Top = 8,
    .Width = PictureBoxRobot.Left - 16,
    .Height = 180,
    .BackColor = theme.PanelBackColor
}
        panelMain.Controls.Add(szervizElPanel)

        ' 1) KÁRTYÁK FLOW – EZ LEGYEN ELŐSZÖR!
        If szervizFlow Is Nothing OrElse szervizFlow.IsDisposed Then
            szervizFlow = New FlowLayoutPanel With {
        .Dock = DockStyle.Fill,
        .FlowDirection = FlowDirection.TopDown,
        .WrapContents = False,
        .AutoScroll = True,
        .BackColor = Color.Transparent,
        .Padding = New Padding(6, 14, 6, 6)
    }
        End If
        szervizElPanel.Controls.Add(szervizFlow)

        ' 2) KÖVETKEZŐ KARBANTARTÁSOK – a FLOW BELSEJÉBEN
        lblKarbantartasok = New Label With {
    .AutoSize = False,
    .Dock = DockStyle.Top,
    .Height = 60,
    .Visible = False,
    .Font = New Font("Segoe UI", 10, FontStyle.Bold),
    .ForeColor = theme.ForeColor,
    .BackColor = Color.Transparent,
    .Padding = New Padding(10, 0, 10, 0),
    .TextAlign = ContentAlignment.TopLeft
}
        ' a kártyák aktuális szélességére húzzuk
        Dim usableW As Integer = Math.Max(240, szervizFlow.ClientSize.Width - 12)
        lblKarbantartasok.MaximumSize = New Size(usableW, 0)

        ' fontos: a FLOW-ba add!
        szervizFlow.Controls.Add(lblKarbantartasok)

        ' 3) Átméretezéskor igazítsuk a szélességet (label + kártyák)
        AddHandler szervizElPanel.Resize,
    Sub()
        ' számított kártyaszélesség
        Dim w = Math.Max(240, szervizFlow.ClientSize.Width - 12)

        ' karbantartás label szélessége is ugyanekkora legyen
        lblKarbantartasok.MaximumSize = New Size(w, 0)
        lblKarbantartasok.Width = w

        ' minden kártya is ennyire széles
        For Each p In szervizFlow.Controls.OfType(Of Panel)()
            p.Width = w
            For Each lab In p.Controls.OfType(Of Label)()
                If lab.MaximumSize.Width > 0 Then
                    lab.MaximumSize = New Size(p.Width - 20, 0)
                End If
            Next
        Next
    End Sub



        PictureBoxRobot.BringToFront()

        ' TippBuborek példányosítása egyszer, a form szintjén!
        buborek = New TippBuborek()
        buborek.TippSzoveg = "Ez a szöveg a robot bal alsó sarkánál!"
        buborek.Width = 180
        buborek.Height = 60
        buborek.Visible = False ' <-- csak ekkor jelenjen meg, ha kéred

        ' ...pozícionálás...
        Me.Controls.Add(buborek)
        buborek.BringToFront()




        ' --- Reklám/gép ajánlatok betöltése ---

        kevertLista = BuildMixedList()
        Logger.Log($"🧩 Kevert lista elkészült: {kevertLista.Count} elem")


        ' --- Reklám panel setup ---
        reklamPanel = New Panel With {
            .BackColor = theme.PanelBackColor,
            .BorderStyle = BorderStyle.FixedSingle
        }

        panelMain.Controls.Add(reklamPanel)


        ' 1. Kis sáv Google/Facebook értékelésekhez, közvetlenül a reklámPanel alatt

        reviewPanel = New FlowLayoutPanel With {
    .AutoSize = True,
    .BackColor = Color.Transparent,
    .WrapContents = True,
    .FlowDirection = FlowDirection.LeftToRight,
    .Padding = New Padding(0, 2, 0, 6),
     .Tag = "no-theme"   ' <<< ThemeManager ne nyúljon hozzá
}
        panelMain.Controls.Add(reviewPanel)


        ' --- Mini állapotsor stílusú értékelési sáv ---
        Dim isDark = theme.BackColor.GetBrightness() < 0.5
        Dim bandBack = Color.FromArgb(230, 242, 255)  ' halványkék fix háttér
        Dim bandFore = Color.FromArgb(20, 40, 60)     ' sötétkék szöveg
        Dim bandBorder = Color.FromArgb(190, 210, 235) ' világosabb keret

        reviewPanel.FlowDirection = FlowDirection.LeftToRight
        reviewPanel.WrapContents = True
        reviewPanel.Padding = New Padding(10, 6, 10, 6)
        reviewPanel.Margin = New Padding(0, 8, 0, 0)
        reviewPanel.BackColor = bandBack
        reviewPanel.BorderStyle = BorderStyle.FixedSingle

        ' Kis „ikon”/kiemelő – egyszerű és témafüggetlen
        Dim lblLike As New Label With {
    .Text = "👍",
    .AutoSize = True,
    .Font = New Font("Segoe UI Emoji", 16, FontStyle.Regular),
    .ForeColor = Color.Goldenrod,   ' szép sárga/aranystílus
    .Margin = New Padding(0, 0, 8, 0),
    .BackColor = Color.Transparent
}

        Dim lblCallout As New Label With {
    .Text = "Tetszik a program? Értékelje itt:",
    .AutoSize = True,
    .Font = New Font("Segoe UI", 10, FontStyle.Bold),
    .ForeColor = bandFore,
    .BackColor = Color.Transparent,
    .Margin = New Padding(0, 2, 12, 0)
}

        ' Nagyobb méretű ikonok, „gombhatás”
        Dim picGoogle As New PictureBox With {
    .Image = LoadEmbeddedImage("NapTeamClient.google.png"),
    .Size = New Size(28, 28),
    .SizeMode = PictureBoxSizeMode.Zoom,
    .Cursor = Cursors.Hand,
    .BackColor = Color.Transparent,
    .Margin = New Padding(0, 0, 6, 0)
}
        AddHandler picGoogle.Click, AddressOf PicGoogleKattintasHandler

        Dim lblGoogle As New LinkLabel With {
    .Text = "Google értékelés",
    .AutoSize = True,
    .Font = New Font("Segoe UI", 10, FontStyle.Underline),
    .LinkColor = theme.AccentColor,
    .ActiveLinkColor = theme.AccentColor,
    .VisitedLinkColor = theme.AccentColor,
    .ForeColor = bandFore,
    .BackColor = Color.Transparent,
    .Margin = New Padding(0, 4, 16, 0)
}
        AddHandler lblGoogle.Click, AddressOf GoogleErtekelesKattintasHandler

        Dim picFb As New PictureBox With {
    .Image = LoadEmbeddedImage("NapTeamClient.facebook.png"),
    .Size = New Size(28, 28),
    .SizeMode = PictureBoxSizeMode.Zoom,
    .Cursor = Cursors.Hand,
    .BackColor = Color.Transparent,
    .Margin = New Padding(0, 0, 6, 0)
}
        AddHandler picFb.Click, AddressOf PicFacebookKattintasHandler

        Dim lblFb As New LinkLabel With {
    .Text = "Facebook értékelés",
    .AutoSize = True,
    .Font = New Font("Segoe UI", 10, FontStyle.Underline),
    .LinkColor = theme.AccentColor,
    .ActiveLinkColor = theme.AccentColor,
    .VisitedLinkColor = theme.AccentColor,
    .ForeColor = bandFore,
    .BackColor = Color.Transparent,
    .Margin = New Padding(0, 4, 0, 0)
}
        AddHandler lblFb.Click, AddressOf LabelFacebookKattintasHandler

        ' Sorrend: ikon → szöveg → Google ikon+link → Facebook ikon+link
        ' --- Értékelési panel (halványkék kerettel) ---
        reviewPanel.Controls.Clear()
        reviewPanel.Controls.Add(lblLike)
        reviewPanel.Controls.Add(lblCallout)
        reviewPanel.Controls.Add(picGoogle)
        reviewPanel.Controls.Add(lblGoogle)
        reviewPanel.Controls.Add(picFb)
        reviewPanel.Controls.Add(lblFb)





        ' --- Reklám cím/címke ---
        reklamNev = New Label With {
    .Dock = DockStyle.Top,
    .Height = 42,
    .TextAlign = ContentAlignment.MiddleCenter,
    .Font = New Font("Segoe UI", 10, FontStyle.Bold),
    .AutoEllipsis = True,
    .BackColor = theme.PanelBackColor,
    .Name = "reklamNev"
}
        reklamPanel.Controls.Add(reklamNev)
        reklamNev.BringToFront()

        ' Alsó sáv – lapozó gombok középre
        Dim alsoSav As New FlowLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .FlowDirection = FlowDirection.LeftToRight,
            .AutoSize = True,
            .Padding = New Padding(0, 4, 0, 4),
            .BackColor = theme.PanelBackColor
        }
        Dim btnPrev As New Button With {.Text = "←", .Size = New Size(32, 26)}
        Dim btnNext As New Button With {.Text = "→", .Size = New Size(32, 26)}
        alsoSav.Controls.Add(btnPrev)
        alsoSav.Controls.Add(btnNext)
        reklamPanel.Controls.Add(alsoSav)
        ThemeManager.ApplyThemeToAllControls(Me, ThemeManager.GetCurrentTheme())
        UpdateStatusBarColors() ' <-- minden ApplyTheme/ThemeManager után!
        Ujrapozicionalas(Nothing, Nothing)
        ' ----- Dinamikus tartalom (lapozás, frissítés) -----




        AddHandler btnPrev.Click, Async Sub(sender As Object, e As EventArgs)
                                      Try
                                          If kevertLista Is Nothing OrElse kevertLista.Count = 0 Then
                                              Logger.Log("ℹ️ Lapozás kihagyva – üres a kevert lista.")
                                              Return
                                          End If
                                          currentIndex = (currentIndex - 1 + kevertLista.Count) Mod kevertLista.Count
                                          Await ShowPromoReklamAsync()
                                      Catch ex As Exception
                                          Logger.Log($"❌ Prev click hiba: {ex.Message}")
                                      End Try
                                  End Sub

        AddHandler btnNext.Click, Async Sub(sender As Object, e As EventArgs)
                                      Try
                                          If kevertLista Is Nothing OrElse kevertLista.Count = 0 Then
                                              Logger.Log("ℹ️ Lapozás kihagyva – üres a kevert lista.")
                                              Return
                                          End If
                                          currentIndex = (currentIndex + 1) Mod kevertLista.Count
                                          Await ShowPromoReklamAsync()
                                      Catch ex As Exception
                                          Logger.Log($"❌ Next click hiba: {ex.Message}")
                                      End Try
                                  End Sub

        AddHandler reklamLapozTimer.Tick, Async Sub(sender As Object, e As EventArgs)
                                              If kevertLista Is Nothing OrElse kevertLista.Count = 0 Then Return
                                              currentIndex = (currentIndex + 1) Mod kevertLista.Count
                                              Await ShowPromoReklamAsync()
                                          End Sub

        reklamLapozTimer.Start()
        Await ShowPromoReklamAsync()
        bg.SendToBack()



        ' Sárga (warning) sáv teszt
        'UpdateTemperatureUI(98)

        ' Piros (error) sáv teszt
        ' UpdateTemperatureUI(100, True)

        ' Kék (rendben) sáv teszt
        '  UpdateTemperatureUI(45)
        ' Chat gomb
        AddHandler btnChat.Click, AddressOf ChatKattintasHandler






        ' Kapcsolat gomb
        AddHandler btnKapcsolat.Click, AddressOf BtnKapcsolat_Click

        ' Gépinformáció gomb
        ' Handler:
        AddHandler btnGepeInfo.Click, AddressOf GepeInfoKattintasHandler








        Await FrissitsPremiumFeliratAsync(PremiumStatus.IsPremium, SettingsService.Beallitasok.EloFizetesErvenyesEddig)



        ' --- Sötét mód extra: ---  
        If theme.BackColor.GetBrightness() < 0.5 Then
            Me.ForeColor = Color.WhiteSmoke
            lblAllapot.ForeColor = Color.White
            lblPremium.ForeColor = If(PremiumStatus.IsPremium, Color.Gold, Color.White)
            lblPremium.BackColor = Color.FromArgb(24, 24, 24)
            lblFigyelmeztetes.ForeColor = Color.White
            btnGepeInfo.ForeColor = Color.White
            btnDiagnosztika.ForeColor = If(PremiumStatus.IsPremium, Color.White, Color.DarkGray)
            btnChat.ForeColor = Color.White
            btnKapcsolat.ForeColor = Color.White
            gombPanel.BackColor = Color.Transparent

            reklamPanel.BackColor = Color.FromArgb(24, 24, 24)
        End If

        SetStatusColor(Color.SteelBlue)
        Ujrapozicionalas(Nothing, Nothing)
        PozicionaldRobotot()
        AddHandler Me.Resize, Sub() PozicionaldRobotot()
        AddHandler szervizElPanel.Resize, Sub() PozicionaldRobotot()

        ' -- Lejárt előfizetés buborék, időzítve 2 másodperccel, ne legyen tolakodó --
        Dim lejartTimer As New Timer With {.Interval = 2000} ' 2 másodperc
        AddHandler lejartTimer.Tick, Sub()
                                         lejartTimer.Stop()
                                         UgyfelStatuszModule.MutassLejartElőfizetesTippet(PictureBoxRobot, buborek, AddressOf FrissitsdAllapotSavat)
                                     End Sub
        lejartTimer.Start()

        ' --- Verziószám bal alsó sarokban ---
        lblVerzio = New Label With {
    .Text = "Verzió: " & System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion, ' vagy: "v1.2.3"
    .Font = New Font("Segoe UI", 8, FontStyle.Italic),
    .ForeColor = Color.DimGray,
    .BackColor = Color.Transparent,
    .AutoSize = True
}
        Me.Controls.Add(lblVerzio)
        lblVerzio.BringToFront()
        Ujrapozicionalas(Nothing, Nothing) ' Frissítsd a helyét

        ' Tooltip eventek minden gombra és a robotra
        AddHandler btnGepeInfo.MouseEnter, Sub() MutatTippet("Nézze meg a gépe adatait!", btnGepeInfo, 10, 0)
        AddHandler btnGepeInfo.MouseLeave, Sub() ElrejtTippet()

        AddHandler btnDiagnosztika.MouseEnter, Sub() MutatTippet("Hardverdiagnosztika indítása.", btnDiagnosztika, 10, 0)
        AddHandler btnDiagnosztika.MouseLeave, Sub() ElrejtTippet()

        AddHandler btnOptimalizalas.MouseEnter, Sub() MutatTippet("Gyors optimalizálás (prémium).", btnOptimalizalas, 10, 0)
        AddHandler btnOptimalizalas.MouseLeave, Sub() ElrejtTippet()

        AddHandler btnChat.MouseEnter, Sub() MutatTippet("Távoli segítség (prémium).", btnChat, 10, 0)
        AddHandler btnChat.MouseLeave, Sub() ElrejtTippet()

        AddHandler btnKapcsolat.MouseEnter, Sub() MutatTippet("Kapcsolatfelvétel, üzenet a szerviznek.", btnKapcsolat, 10, 0)
        AddHandler btnKapcsolat.MouseLeave, Sub() ElrejtTippet()
        AddHandler PictureBoxRobot.Click, AddressOf RobotKlikk
        ' Robot asszisztensre is
        AddHandler PictureBoxRobot.MouseEnter, Sub() MutatTippet("Ő a NAP-TEAM robotasszisztens! Éberen figyeli a rendszerét!", PictureBoxRobot, 0, 20)
        AddHandler PictureBoxRobot.MouseLeave, Sub() ElrejtTippet()
        UgyfelStatuszModule.MutassLejartElőfizetesTippet(PictureBoxRobot, buborek, AddressOf FrissitsdAllapotSavat)

        ' A legvégén (vagy InitDashboard végén)

        AddHandler pozTimer.Tick, Sub()
                                      pozTimer.Stop()
                                      PozicionaldRobotot()
                                  End Sub
        pozTimer.Start()


        AddHandler premiumTimer.Tick, Async Sub()
                                          premiumTimer.Stop()
                                          Await FrissitsPremiumFeliratAsync(PremiumStatus.IsPremium, SettingsService.Beallitasok.EloFizetesErvenyesEddig)

                                      End Sub
        premiumTimer.Start()
        ' -- Diagnosztika indítása után azonnali állapotfrissítés (ha minden rendben)
        FrissitsdAllapotSavat("✔ Minden rendben", "info")



        AddHandler inditoTimer.Tick, Sub()
                                         inditoTimer.Stop()
                                         diagnosztikaTimer.Start()
                                     End Sub
        inditoTimer.Start()
        LoadRobotFromEmbedded()


    End Sub

    Private Sub OpenHelpForm()
        Try
            Me.WindowState = FormWindowState.Minimized
            Dim f As New FormHelp(Me)
            f.Show()
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a súgót: " & ex.Message)
        End Try
    End Sub


    Private Async Function ShowPromoReklamAsync() As Task
        If reklamNev Is Nothing OrElse reklamNev.IsDisposed Then
            Dim theme = ThemeManager.GetCurrentTheme()
            reklamNev = New Label With {
        .Dock = DockStyle.Top,
        .Height = 42,
        .TextAlign = ContentAlignment.MiddleCenter,
        .Font = New Font("Segoe UI", 10, FontStyle.Bold),
        .AutoEllipsis = True,
        .BackColor = theme.PanelBackColor,
        .Name = "reklamNev"
    }
            reklamPanel.Controls.Add(reklamNev)
            reklamNev.BringToFront()
        End If
        reklamPanel.SuspendLayout()
        ' --- Régi dinamikus tartalom törlése ---
        For Each ctrl As Control In reklamPanel.Controls.OfType(Of TableLayoutPanel).ToList()
            reklamPanel.Controls.Remove(ctrl)
            ctrl.Dispose()
        Next
        For Each ctrl As Control In reklamPanel.Controls.OfType(Of PictureBox).ToList()
            reklamPanel.Controls.Remove(ctrl)
            ctrl.Dispose()
        Next
        For Each ctrl As Control In reklamPanel.Controls.OfType(Of FlowLayoutPanel).ToList()
            reklamPanel.Controls.Remove(ctrl)
            ctrl.Dispose()
        Next

        If kevertLista.Count = 0 Then
            reklamNev.Text = "Jelenleg nincs kiemelt ajánlat!"
            reklamNev.Visible = True
            reklamPanel.ResumeLayout()
            Return
        End If



        Dim elem = kevertLista(currentIndex)
        If elem.Item2 Then
            ' --- REKLÁMKÉP ---
            reklamNev.Text = "Szerviz ajánlat – nézze meg!"
            reklamNev.Visible = True

            Dim reklamKep As New PictureBox With {
    .Dock = DockStyle.Fill,
    .SizeMode = PictureBoxSizeMode.Zoom,
    .BackColor = Color.Transparent
}

            Dim reklamKeret As New Panel With {
    .Dock = DockStyle.Fill,
    .Padding = New Padding(20, 10, 20, 10),
    .BackColor = Color.Transparent
}
            reklamKeret.Controls.Add(reklamKep)
            reklamPanel.Controls.Add(reklamKeret)


            Try
                reklamKep.Image = Image.FromFile(DirectCast(elem.Item1, String))
            Catch
                reklamKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
            End Try
            reklamPanel.Controls.Add(reklamKep)
            reklamKep.BringToFront()
        Else
            ' --- GÉP AJÁNLAT vagy FACEBOOK POSZT ---
            Dim t As Termek = TryCast(elem.Item1, Termek)

            If t Is Nothing Then
                reklamNev.Text = "Ismeretlen tartalom"
                reklamNev.Visible = True
                reklamPanel.ResumeLayout()
                Return
            End If

            If String.Equals(t.nev, "Facebook poszt", StringComparison.OrdinalIgnoreCase) Then
                reklamNev.Visible = False ' ne jelenjen meg a régi címke

                ' --- Fejléc linkkel ---
                Dim fejlecPanel As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 36,
            .BackColor = Color.Transparent,
            .AutoSize = True,
            .Padding = New Padding(0, 5, 0, 0),
            .FlowDirection = FlowDirection.LeftToRight
        }
                Dim lblFejlec As New Label With {
            .Text = "Olvassa el Facebookon is a híreket",
            .Font = New Font("Segoe UI", 11, FontStyle.Bold),
            .ForeColor = theme.ForeColor,
            .AutoSize = True,
            .Padding = New Padding(0, 0, 10, 0)
        }
                fejlecPanel.Controls.Add(lblFejlec)

                Dim fbUrl As String = If(String.IsNullOrWhiteSpace(t.link),
                                 "https://www.facebook.com/napteamszerviz/?locale=hu_HU",
                                 t.link)

                Dim fbLink As New LinkLabel With {
            .Text = "→ Facebook",
            .Font = New Font("Segoe UI", 11, FontStyle.Underline),
            .AutoSize = True
        }
                ThemeManager.ApplyThemeToAllControls(Me, ThemeManager.GetCurrentTheme())
                UpdateStatusBarColors() ' <-- minden ApplyTheme/ThemeManager után!

                ' --- Facebook link színe sötét témában is jól látható ---
                If theme.BackColor.GetBrightness() < 0.5 Then
                    fbLink.LinkColor = Color.LightSkyBlue
                    fbLink.ActiveLinkColor = Color.Cyan
                    fbLink.VisitedLinkColor = Color.MediumPurple
                    fbLink.ForeColor = Color.LightSkyBlue
                Else
                    fbLink.LinkColor = theme.AccentColor
                    fbLink.ActiveLinkColor = theme.AccentColor
                    fbLink.VisitedLinkColor = theme.AccentColor
                    fbLink.ForeColor = theme.AccentColor
                End If
                AddHandler fbLink.Click, AddressOf FacebookLinkKattintasHandler

                fejlecPanel.Controls.Add(fbLink)
                reklamPanel.Controls.Add(fejlecPanel)
                fejlecPanel.BringToFront()

                ' --- Tartalom (kép + szöveg) ---
                Dim fbPanel As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .RowCount = 1,
            .BackColor = reklamPanel.BackColor
        }
                fbPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 240))
                fbPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))

                ' Bal: kép
                Dim fbKep As New PictureBox With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .Margin = New Padding(10),
            .MaximumSize = New Size(240, 200)
        }
                Try
                    If Not String.IsNullOrEmpty(t.kep) Then
                        If t.kep.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                            Using cli As New Net.WebClient()
                                Dim bytes = cli.DownloadData(t.kep)
                                Using ms As New MemoryStream(bytes, writable:=False)
                                    Using tmp As Image = Image.FromStream(ms, useEmbeddedColorManagement:=False, validateImageData:=False)
                                        fbKep.Image = New Bitmap(tmp)   ' ← KLÓN, nem függ a streamtől
                                    End Using
                                End Using
                            End Using
                        Else
                            Dim helyiPath = Path.Combine(Application.StartupPath, "reklamok", t.kep)
                            fbKep.Image = If(File.Exists(helyiPath), LoadImageSmart(helyiPath), LoadEmbeddedImage("NapTeamClient.nincs_kep.png"))
                        End If
                    Else
                        fbKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                    End If
                Catch
                    fbKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                End Try

                fbPanel.Controls.Add(fbKep, 0, 0)

                ' Jobb: görgethető panel RichTextBox
                Dim scrollPanel As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = Color.Transparent,
            .Padding = New Padding(12)
        }
                Dim fbSzovegBox As New RichTextBox With {
            .Text = t.rovid_leiras,
            .Font = New Font("Segoe UI", 11, FontStyle.Regular),
            .ReadOnly = True,
            .BackColor = theme.PanelBackColor,
            .BorderStyle = BorderStyle.None,
            .Dock = DockStyle.Fill,
            .ScrollBars = RichTextBoxScrollBars.Vertical,
            .DetectUrls = True
        }
                fbSzovegBox.Margin = New Padding(10)
                fbSzovegBox.ForeColor = theme.ForeColor
                fbSzovegBox.SelectAll()
                fbSzovegBox.SelectionAlignment = HorizontalAlignment.Left
                fbSzovegBox.DeselectAll()

                AddHandler fbSzovegBox.LinkClicked, Sub(senderObj, args)
                                                        Try
                                                            Process.Start(New ProcessStartInfo(args.LinkText) With {.UseShellExecute = True})
                                                        Catch
                                                        End Try
                                                    End Sub
                AddHandler fbSzovegBox.MouseEnter, Sub() reklamLapozTimer.Stop()
                AddHandler fbSzovegBox.MouseLeave, Sub() reklamLapozTimer.Start()

                scrollPanel.Controls.Add(fbSzovegBox)
                fbPanel.Controls.Add(scrollPanel, 1, 0)

                reklamPanel.Controls.Add(fbPanel)
                fbPanel.BringToFront()

            Else
                ' --- GÉP AJÁNLAT ---
                reklamNev.Text = System.Net.WebUtility.HtmlDecode(t.nev)
                reklamNev.Visible = True

                Dim tartalomPanel As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .Dock = DockStyle.Fill,
            .ColumnCount = 2,
            .RowCount = 1,
            .BackColor = theme.PanelBackColor
        }
                ThemeManager.ApplyThemeToAllControls(tartalomPanel, theme)
                tartalomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 240))
                tartalomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))

                Dim reklamKep As New PictureBox With {
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .Margin = New Padding(10),
            .MaximumSize = New Size(240, 200)
        }
                Try
                    If Not String.IsNullOrEmpty(t.kep) Then
                        If t.kep.StartsWith("http", StringComparison.OrdinalIgnoreCase) Then
                            ' HTTP-ről töltjük le a képet
                            Dim ext = Path.GetExtension(t.kep).ToLower()
                            Using cli As New Net.WebClient()
                                Dim imgBytes = cli.DownloadData(t.kep)
                                Using ms As New MemoryStream(imgBytes)

                                    If ext = ".webp" Then
                                        Using skBitmap As SKBitmap = SKBitmap.Decode(ms)
                                            If skBitmap IsNot Nothing Then
                                                reklamKep.Image = SKBitmapToBitmap(skBitmap)
                                            Else
                                                reklamKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                                            End If
                                        End Using

                                    Else
                                        '❌ NE: Using ms As New MemoryStream(imgBytes)
                                        ms.Position = 0 ' (nem árt, ha biztosra mész)
                                        Using tmp As Image = Image.FromStream(ms)
                                            reklamKep.Image = CType(tmp.Clone(), Image)
                                        End Using
                                    End If

                                End Using
                            End Using
                        Else
                            ' Helyi fájl
                            Dim helyiPath = Path.Combine(Application.StartupPath, "reklamok", t.kep)
                            If File.Exists(helyiPath) Then
                                reklamKep.Image = LoadImageSmart(helyiPath)
                            Else
                                reklamKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                            End If
                        End If
                    Else
                        reklamKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                    End If
                Catch
                    reklamKep.Image = LoadEmbeddedImage("NapTeamClient.nincs_kep.png")
                End Try

                tartalomPanel.Controls.Add(reklamKep, 0, 0)

                Dim jobbPanel As New FlowLayoutPanel With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.TopDown,
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .WrapContents = False,
            .Padding = New Padding(0, 10, 0, 0)
        }
                Dim sb As New StringBuilder()
                If Not String.IsNullOrEmpty(t.cpu) Then sb.AppendLine("• CPU: " & t.cpu)
                If Not String.IsNullOrEmpty(t.ram) Then sb.AppendLine("• RAM: " & t.ram)
                If Not String.IsNullOrEmpty(t.ssd) Then sb.AppendLine("• SSD: " & t.ssd)
                If Not String.IsNullOrEmpty(t.hdd) Then sb.AppendLine("• HDD: " & t.hdd)
                If Not String.IsNullOrEmpty(t.vga) Then sb.AppendLine("• VGA: " & t.vga)
                If Not String.IsNullOrEmpty(t.kijelzo) Then sb.AppendLine("• Kijelző: " & t.kijelzo)
                Dim reklamSpecList As New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 11), .Text = sb.ToString().Trim()}
                jobbPanel.Controls.Add(reklamSpecList)

                Dim reklamAr As New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 18, FontStyle.Bold), .ForeColor = Color.ForestGreen, .Text = t.ar}
                jobbPanel.Controls.Add(reklamAr)

                Dim reklamLink As New LinkLabel With {
            .Text = "Részletek",
            .Font = New Font("Segoe UI", 11, FontStyle.Underline),
            .Visible = Not String.IsNullOrEmpty(t.link)
        }
                ' --- Részletek link színe sötét témában is jól látható ---
                If theme.BackColor.GetBrightness() < 0.5 Then
                    reklamLink.LinkColor = Color.LightSkyBlue
                    reklamLink.ActiveLinkColor = Color.Cyan
                    reklamLink.VisitedLinkColor = Color.MediumPurple
                    reklamLink.ForeColor = Color.LightSkyBlue
                Else
                    reklamLink.LinkColor = theme.AccentColor
                    reklamLink.ActiveLinkColor = theme.AccentColor
                    reklamLink.VisitedLinkColor = theme.AccentColor
                    reklamLink.ForeColor = theme.AccentColor
                End If
                If Not String.IsNullOrEmpty(t.link) Then
                    reklamLink.Tag = t.link
                End If
                jobbPanel.Controls.Add(reklamLink)

                tartalomPanel.Controls.Add(jobbPanel, 1, 0)
                reklamPanel.Controls.Add(tartalomPanel)
                tartalomPanel.BringToFront()

                AddHandler reklamLink.Click, Sub()
                                                 Dim url = TryCast(reklamLink.Tag, String)
                                                 Logger.Log("🟢 Ajánlat linkre kattintás: " & url)
                                                 If Not String.IsNullOrEmpty(url) Then
                                                     Try
                                                         Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                                                     Catch
                                                     End Try
                                                 End If
                                             End Sub
            End If
        End If


        reklamPanel.ResumeLayout()
        UpdateStatusBarColors()
        ' --- FACEBOOK POSZT UTÁN: badge fix (mindig utána!) ---

        Await FrissitsPremiumFeliratAsync(PremiumStatus.IsPremium, SettingsService.Beallitasok.EloFizetesErvenyesEddig)


    End Function


    ' FormDashboard.vb
    Public Async Function BetoltReklamok(cachePath As String) As Task
        Try
            kevertLista = BuildMixedList()
            currentIndex = 0

            If kevertLista.Count > 0 Then
                Await ShowPromoReklamAsync()
                If reklamLapozTimer IsNot Nothing AndAlso Not reklamLapozTimer.Enabled Then
                    reklamLapozTimer.Start()
                End If
            Else
                If reklamLapozTimer IsNot Nothing Then reklamLapozTimer.Stop()
                Logger.Log("ℹ️ Nincs megjeleníthető ajánlat.")
            End If
        Catch ex As Exception
            Logger.Log("❌ BetoltReklamok hiba: " & ex.Message)
        End Try
    End Function



    Private Sub RobotKlikk(sender As Object, e As EventArgs)

        Try
            Dim chat As New FormChat()

            ' Keressük meg az "Offline" feliratú RadioButtont
            Dim rbOffline = chat.Controls.
            OfType(Of RadioButton)().
            FirstOrDefault(Function(rb) rb.Text.Contains("Offline"))

            If rbOffline IsNot Nothing Then
                rbOffline.Checked = True
            End If

            chat.Show(Me)
        Catch ex As Exception
            Logger.Log("❌ RobotKlikk hiba: " & ex.Message)
            MessageBox.Show("Nem sikerült megnyitni a chat ablakot.",
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub



    Private Async Sub BtnOptimalizalasKattintasHandler(sender As Object, e As EventArgs)
        Logger.Log("🟢 Az optimalizálás gombra kattintott.")
        Await HttpService.KulddKattintasLogot("btnOptimalizalas gomb")

        If Not PremiumStatus.IsPremium Then
            Dim msg As String = "Ez a funkció csak prémium ügyfeleknek érhető el!" & vbCrLf & vbCrLf &
            "A prémium státusz extra szolgáltatásokat, gyorsabb kiszolgálást, kedvezményeket és speciális támogatást tartalmaz." & vbCrLf & vbCrLf &
            "Szeretnél most prémiumra váltani, vagy további információkat kapni?"

            Dim result = MessageBox.Show(msg, "Prémium szükséges", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2)
            If result = DialogResult.Yes Then
                Logger.Log("📌 A felhasználó prémium információra kattintott (optimalizálás).")
                Await HttpService.KulddKattintasLogot("btnOptimalizalas_premium_kattintas")

                Try
                    Dim azonosito As String = SettingsService.Beallitasok.Azonosito
                    Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)

                    If Application.OpenForms.Count > 0 Then
                        Application.OpenForms(0).WindowState = FormWindowState.Minimized
                    End If

                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                Catch ex As Exception
                    MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                End Try
            End If

            Return
        End If
        AddHandler panelMain.Resize, AddressOf PozicionaldRobotot

        ' --- CSAK PRÉMIUM ügyfélnek ---
        If MessageBox.Show("Biztosan elindítja a rendszer-optimalizálást? Ez nem helyettesíti a profi karbantartást!", "Optimalizálás", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
            Me.Hide()
            Try
                ModOptimalizalas.FuttassAlapTisztitast()
                MessageBox.Show("A rendszer-optimalizálás sikeresen lefutott!", "Optimalizálás", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Hiba történt az optimalizálás során: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
            Me.Show()
            Me.WindowState = FormWindowState.Normal
            Me.BringToFront()
        End If
    End Sub

    Private Async Sub FacebookLinkKattintasHandler(sender As Object, e As EventArgs)
        Dim fbUrl As String = "https://www.facebook.com/napteamszerviz/reviews"

        Logger.Log("🟢 Facebook értékelés (link) kattintás: " & fbUrl)
        Await HttpService.KulddKattintasLogot("fbLink facebook értékelés link")

        Try
            For Each f As Form In Application.OpenForms
                f.WindowState = FormWindowState.Minimized
            Next

            Process.Start(New ProcessStartInfo(fbUrl) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a Facebook értékelés oldalt: " & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Async Sub LabelFacebookKattintasHandler(sender As Object, e As EventArgs)
        Dim url As String = "https://www.facebook.com/napteamszerviz/reviews"

        Logger.Log("🟢 Facebook értékelés (címke) kattintás: " & url)
        Await HttpService.KulddKattintasLogot("lblFb facebook értékelés címke")

        Try
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a Facebook értékelés oldalt: " & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Async Sub PicFacebookKattintasHandler(sender As Object, e As EventArgs)
        Dim url As String = "https://www.facebook.com/napteamszerviz/reviews"

        Logger.Log("🟢 Facebook értékelés (kép) kattintás: " & url)
        Await HttpService.KulddKattintasLogot("picFb facebook értékelés kép")

        Try
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a Facebook értékelés oldalt: " & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub
    ' Biztonságos betöltő (tedd a FormDashboard osztályba, pl. a többi segéd mellé)
    Private Function TryLoadGyikIcon() As Image
        Try
            ' használd azt, ami NÁLAD tényleg létezik (help_icon_32/48, vagy bármi más)
            Dim fn As String = If(Me.DeviceDpi > 120, "help_icon_48.png", "help_icon_32.png")
            Dim img = LoadEmbeddedImageByFileName(fn)
            If img IsNot Nothing Then Return img
        Catch
            ' lenyeljük – jön a fallback
        End Try
        ' biztos fallback, hogy ne dőljön el a UI akkor sem, ha nincs ikon
        Return SystemIcons.Question.ToBitmap()
    End Function

    Private Async Sub PicGoogleKattintasHandler(sender As Object, e As EventArgs)
        Dim url As String = "https://g.page/r/CTBYh59cBN3FEBM/review"

        Logger.Log("🟢 Google értékelés (kép) kattintás: " & url)
        Await HttpService.KulddKattintasLogot("picGoogle értékelés kép")

        Try
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a Google értékelés oldalt: " & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Async Sub GoogleErtekelesKattintasHandler(sender As Object, e As EventArgs)
        Dim url As String = "https://g.page/r/CTBYh59cBN3FEBM/review"

        Logger.Log("🟢 Google értékelés linkre kattintott: " & url)
        Await HttpService.KulddKattintasLogot("lblGoogle értékelés link")

        Try
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show("Nem sikerült megnyitni a Google értékelés oldalt: " & ex.Message,
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Async Sub DiagnosztikaKattintasHandler(sender As Object, e As EventArgs)
        Logger.Log("🟢 A diagnosztika gombra kattintott.")
        Await HttpService.KulddKattintasLogot("btnDiagnosztika gomb")

        ' --- Prémium ellenőrzés ---
        If Not PremiumStatus.IsPremium Then
            Dim msg As String =
            "Hardverdiagnosztika csak prémium ügyfeleknek elérhető!" & vbCrLf & vbCrLf &
            "A prémium státusz extra szolgáltatásokat, gyorsabb kiszolgálást, kedvezményeket és speciális támogatást tartalmaz." & vbCrLf & vbCrLf &
            "Szeretnél most prémiumra váltani, vagy további információkat kapni?"

            If MessageBox.Show(msg, "Prémium szükséges",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                           MessageBoxDefaultButton.Button2) = DialogResult.Yes Then
                Try
                    Dim azonosito As String = SettingsService.Beallitasok.Azonosito
                    Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)
                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                    Me.WindowState = FormWindowState.Minimized
                Catch ex As Exception
                    MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex.Message)
                End Try
            End If
            Exit Sub
        End If

        Try
            ' --- ABLak azonnal / single-instance ---
            If diagForm Is Nothing OrElse diagForm.IsDisposed Then
                ' Ha a te FormDiagnosztika ctor-ja kér Computer-t, ezt használd:
                ' diagForm = New FormDiagnosztika(Me.computer)
                diagForm = New FormDiagnosztika(compRef)
                diagForm.StartPosition = FormStartPosition.CenterParent
                AddHandler diagForm.FormClosed, Sub() diagForm = Nothing
            End If

            If Not diagForm.Visible Then
                diagForm.Show(Me) ' modelless, UI azonnal látszik
            Else
                If diagForm.WindowState = FormWindowState.Minimized Then
                    diagForm.WindowState = FormWindowState.Normal
                End If
                diagForm.BringToFront()
                diagForm.Activate()
            End If

            ' --- Háttérdiagnosztika futtatása (UI nem blokkol) ---
            FrissitsdAllapotSavat("⏳ Diagnosztika fut...", "warning")
            Await DiagnosticsRunner.RunAsync("button")
            FrissitsdAllapotSavat("✔ Diagnosztika kész", "info")

        Catch ex As Exception
            Logger.Log("❌ DiagnosztikaKattintasHandler hiba: " & ex.Message)
            FrissitsdAllapotSavat("❌ Diagnosztikai hiba történt", "error")
        End Try
    End Sub

    Private Async Sub ChatKattintasHandler(sender As Object, e As EventArgs)
        Logger.Log("🟢 A chat gombra kattintott.")
        Await HttpService.KulddKattintasLogot("btnChat gomb")

        ' --- NYITVATARTÁS / ÜNNEPNAP GATE ---
        If Not ModNyitvatartas.ChatElerhetoMost() Then
            Dim human = ModNyitvatartas.EmberiStatusz()
            Dim msg = human & vbCrLf & vbCrLf &
                  "Most zárva vagyunk (Budapest idő szerint), ezért a távsegítséget nem indítjuk el." & vbCrLf &
                  "Szeretne üzenetet hagyni, hogy nyitáskor azonnal lássuk?"
            If MessageBox.Show(msg, "Zárva", MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                           MessageBoxDefaultButton.Button2) = DialogResult.Yes Then
                Me.BeginInvoke(New System.Windows.Forms.MethodInvoker(Sub()
                                                                          Dim frm = Application.OpenForms().OfType(Of FormKapcsolatChat)().FirstOrDefault()
                                                                          If frm Is Nothing Then frm = New FormKapcsolatChat()
                                                                          frm.Show()
                                                                          frm.WindowState = FormWindowState.Normal
                                                                          frm.BringToFront()
                                                                          frm.Activate()
                                                                      End Sub))
            End If
            Return
        End If


        If Not PremiumStatus.IsPremium Then
            Dim msg As String = "Ez a funkció csak prémium ügyfélként elérhető!" & vbCrLf & vbCrLf &
            "A prémium státusz extra szolgáltatásokat, gyorsabb kiszolgálást, kedvezményeket és speciális támogatást tartalmaz." & vbCrLf & vbCrLf &
            "Szeretnél most prémiumra váltani, vagy további információkat kapni?"

            Dim result = MessageBox.Show(msg, "Prémium szükséges", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2)
            If result = DialogResult.Yes Then
                Try
                    Dim azonosito As String = SettingsService.Beallitasok.Azonosito
                    Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)
                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                    If Application.OpenForms.Count > 0 Then
                        Application.OpenForms(0).WindowState = FormWindowState.Minimized
                    End If
                Catch ex As Exception
                    MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex.Message)
                End Try
            End If
            Return
        End If

        If MessageBox.Show("Elindítjuk a távoli segítséghez szükséges RustDesk programot?" & vbCrLf & vbCrLf &
                       "A távsegítség alatt a mindenkori aktuális díjak érvényesek, az árakat a honlapon találja.",
                       "RustDesk", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
            Try
                Dim exePath As String = Path.Combine(Application.StartupPath, "rustdesk", "rustdesk.exe")
                If Not File.Exists(exePath) Then
                    MessageBox.Show("A RustDesk nem található ezen az elérési úton:" & vbCrLf & exePath,
                                "Fájl nem található", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    Return
                End If

                Me.Hide()

                Await Task.Run(Sub()
                                   Dim p As New Process()
                                   p.StartInfo.FileName = exePath
                                   p.Start()
                               End Sub)

                ' Automatikus instrukcióküldés (chat + e-mail)
                Try
                    Dim instrukcioSzoveg As String =
                    "Ön távsegítséget kért!" & vbCrLf &
                    "A megnyíló RustDesk ablakban lát majd egy azonosítót és egy jelszót." & vbCrLf &
                    "Küldje el nekem ezeket ezen a chatben, hogy segíthessek Önnek!"

                    Dim payload As New Dictionary(Of String, String) From {
                    {"token", "SzuPeRTitK0s123!"},
                    {"gep_azonosito", SettingsService.Beallitasok.Azonosito},
                    {"uzenet", instrukcioSzoveg},
                    {"kuldo", "admin"},
                    {"force_email", "1"}
                }

                    Dim json = JsonConvert.SerializeObject(payload)
                    Dim content = New StringContent(json, Encoding.UTF8, "application/json")
                    Using cli As New HttpClient()
                        Dim response = Await cli.PostAsync(HttpService.apiUrl & "sendmessage.php", content)
                        Dim body = Await response.Content.ReadAsStringAsync()
                        ' opcionális log
                    End Using
                Catch
                    ' Instrukcióküldés hibáját lenyeljük
                End Try

                ' Chat ablak előtérbe
                Me.Invoke(Sub()
                              Dim frmChat = Application.OpenForms().OfType(Of FormKapcsolatChat)().FirstOrDefault()
                              If frmChat Is Nothing Then
                                  frmChat = New FormKapcsolatChat()
                                  frmChat.Show()
                              End If
                              frmChat.WindowState = FormWindowState.Normal
                              frmChat.BringToFront()
                              frmChat.Activate()
                          End Sub)

            Catch ex As Exception
                MessageBox.Show("Nem sikerült elindítani a RustDesk-et:" & vbCrLf & ex.Message,
                            "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End If
    End Sub
    ' Külön handler:
    Private Sub PicHelpKattintas(sender As Object, e As EventArgs)
        Me.WindowState = FormWindowState.Minimized
        Dim f As New FormHelp(Me)
        f.Show()
    End Sub
    Private Async Sub diagnosztikaTimer_Tick(sender As Object, e As EventArgs) Handles diagnosztikaTimer.Tick
        If GameMode.IsEnabled() Then
            Dim curCpu As Double = 0
            Try : curCpu = GetCurrentCpuUsage() : Catch : End Try

            If GameMode.IsGameLikely(curCpu) Then
                Logger.Log("🎮 Játék fut – diagnosztika szünetel (csak log, nincs UI-riasztás).")
                Return
            End If
        End If
        Try
            Select Case SettingsService.Beallitasok.ReszletesHardverDiagnosztika
                Case 0
                    Logger.Log("🔕 Diagnosztika nem fut (Ki)")
                    Return

                Case 1
                    Logger.Log("✅ Diagnosztika indul (Be)")
                    FrissitsdAllapotSavat("⏳ Diagnosztika fut...", "warning")
                    Await DiagnosticsRunner.RunAsync("timer-be")

                Case 2
                    Logger.Log("🟡 Diagnosztika AUTO mód: terheltség vizsgálata...")
                    Dim cpu As Single = GetCurrentCpuUsage()
                    If cpu < 20 Then
                        Logger.Log($"✅ Diagnosztika fut (AUTO, CPU: {cpu:0.0}%)")
                        FrissitsdAllapotSavat("⏳ Diagnosztika fut...", "warning")
                        Await DiagnosticsRunner.RunAsync("timer-auto")
                    Else
                        Logger.Log($"⏸ Diagnosztika halasztva, mert gép terhelt (CPU: {cpu:0.0}%)")
                    End If
            End Select

        Catch ex As Exception
            Logger.Log("❌ DiagnosztikaTimer_Tick hiba: " & ex.Message)
            HibaBejelento.KulddKritikusHibat("DiagnosztikaTimer_Tick Exception: " & ex.Message)
            FrissitsdAllapotSavat("❌ Diagnosztikai hiba történt", "error")
        End Try
    End Sub





    Private Sub MutatTippet(szoveg As String, control As Control, Optional eltolX As Integer = 0, Optional eltolY As Integer = 0)
        buborek.TippSzoveg = szoveg
        buborek.Width = 180
        buborek.Height = 60

        ' Mindig a robot bal alsó sarkához!
        Dim balAlso As New Point(PictureBoxRobot.Left, PictureBoxRobot.Bottom)
        Dim formosPont As Point = PictureBoxRobot.Parent.PointToScreen(balAlso)
        formosPont = Me.PointToClient(formosPont)

        Dim offsetX As Integer = -PictureBoxRobot.Width + 5  ' 20 px-el jobbra a bal szélétől
        Dim offsetY As Integer = -55                           ' 20 px lejjebb
        formosPont.Offset(offsetX, offsetY)

        buborek.Location = formosPont
        buborek.Visible = True
        buborek.BringToFront()
    End Sub



    Private Sub ElrejtTippet()
        buborek.Visible = False
    End Sub




    Private Async Sub BtnOptimalizalas_Click(sender As Object, e As EventArgs)
        Logger.Log("🟢 A Diagnosztizálás gombra kattintott.")
        Await HttpService.KulddKattintasLogot("BtnOptimalizalas gomb")
        If Not PremiumStatus.IsPremium Then
            Dim msg As String = "Ez a funkció csak prémium ügyfeleknek érhető el!" & vbCrLf & vbCrLf &
                            "A prémium státusz extra szolgáltatásokat, gyorsabb kiszolgálást, kedvezményeket és speciális támogatást tartalmaz." & vbCrLf & vbCrLf &
                            "Szeretnél most prémiumra váltani, vagy további információkat kapni?"
            Dim result = MessageBox.Show(msg, "Prémium szükséges", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2)
            If result = DialogResult.Yes Then
                Try
                    Dim azonosito As String = SettingsService.Beallitasok.Azonosito
                    Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)
                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                    ' Főablak minimalizálása
                    Me.WindowState = FormWindowState.Minimized
                Catch ex As Exception
                    MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex.Message)
                End Try
            End If
            Return
        End If

        btnOptimalizalas.Enabled = False

        If MessageBox.Show("Biztosan elindítja a rendszer-optimalizálást? Ez nem helyettesíti a profi karbantartást!", "Optimalizálás", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
            Try
                ModOptimalizalas.FuttassAlapTisztitast()
                MessageBox.Show("Az optimalizálás befejeződött!", "Kész", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Hiba történt: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End If

        btnOptimalizalas.Enabled = True
    End Sub

    Private _gepeInfoFolyamatban As Boolean = False

    Private Async Sub GepeInfoKattintasHandler(sender As Object, e As EventArgs)
        If _gepeInfoFolyamatban Then Exit Sub
        _gepeInfoFolyamatban = True

        Try
            Logger.Log("🟢 Gépinformáció gombra kattintott.")
            Try
                Await HttpService.KulddKattintasLogot("GepeInfo gomb")
            Catch ex As Exception
                Logger.Log("⚠️ KulddKattintasLogot hiba: " & ex.Message)
            End Try

            ' Főablak minimalizálása, hogy az infóablakra fókuszáljunk
            If Me.WindowState <> FormWindowState.Minimized Then
                Me.WindowState = FormWindowState.Minimized
            End If

            If rendszerForm Is Nothing OrElse rendszerForm.IsDisposed Then
                ' --- LibreHardwareMonitor Computer példány létrehozása háttérszálon ---
                Dim comp As LibreHardwareMonitor.Hardware.Computer = Nothing
                Try
                    comp = Await Task.Run(Function()
                                              Dim c As New LibreHardwareMonitor.Hardware.Computer() With {
                                              .IsCpuEnabled = True,
                                              .IsGpuEnabled = True,
                                              .IsMemoryEnabled = True,
                                              .IsMotherboardEnabled = True,
                                              .IsStorageEnabled = True,
                                              .IsNetworkEnabled = True
                                          }
                                              c.Open()
                                              Return c
                                          End Function)
                Catch ex As Exception
                    Logger.Log("❌ Computer.Open hiba: " & ex.Message)
                    MessageBox.Show("Nem sikerült elindítani a rendszerinformációt." & vbCrLf &
                                "Részletek: " & ex.Message,
                                "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                    Return
                End Try

                ' --- Rendszerinformációs form példányosítása a megnyitott Computer-rel ---
                rendszerForm = New FormRendszerInfo(comp) With {
                .StartPosition = FormStartPosition.CenterScreen,
                .TopMost = False,
                .ShowInTaskbar = True
            }

                ' Bezárás kezelése: user bezárásra csak elrejtjük és visszahozzuk a főablakot;
                ' valós alkalmazás-kilépésnél engedjük a bezárást.
                AddHandler rendszerForm.FormClosing,
                Sub(s, ev)
                    If ev.CloseReason = CloseReason.UserClosing Then
                        ev.Cancel = True
                        rendszerForm.Hide()

                        If Me.WindowState = FormWindowState.Minimized Then
                            Me.WindowState = FormWindowState.Normal
                            Me.Activate()
                            Me.BringToFront()
                        End If
                    End If
                End Sub

                ' ESC-re is zárjuk/elrejtjük a formot
                Try
                    rendszerForm.KeyPreview = True
                    AddHandler rendszerForm.KeyDown,
                    Sub(_s, ke)
                        If ke.KeyCode = Keys.Escape Then
                            rendszerForm.Close() ' átmegy a FormClosing logikán (UserClosing → Hide)
                        End If
                    End Sub
                Catch
                End Try

                ' Megjelenítés és fókusz
                rendszerForm.Show()
                rendszerForm.BringToFront()
                rendszerForm.Activate()
            Else
                ' Már létezik: csak előhozzuk
                If Not rendszerForm.Visible Then rendszerForm.Show()
                If rendszerForm.WindowState = FormWindowState.Minimized Then
                    rendszerForm.WindowState = FormWindowState.Normal
                End If
                rendszerForm.BringToFront()
                rendszerForm.Activate()
            End If

        Catch ex As Exception
            Logger.Log("❌ GepeInfoKattintasHandler hiba: " & ex.Message)
            MessageBox.Show("Váratlan hiba történt a gépinformáció megnyitásakor." & vbCrLf &
                        ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            _gepeInfoFolyamatban = False
        End Try
    End Sub

    Private Async Sub BtnKapcsolat_Click(sender As Object, e As EventArgs)
        ' Főablak minimalizálása, ha nincs már lent
        Logger.Log("🟢 A kapcsolat gombra kattintott.")
        Await HttpService.KulddKattintasLogot("BtnKapcsolat gomb")

        If Me.WindowState <> FormWindowState.Minimized Then
            Me.WindowState = FormWindowState.Minimized
        End If

        If kapcsolatForm Is Nothing OrElse kapcsolatForm.IsDisposed Then
            kapcsolatForm = New FormKapcsolatChat()
            kapcsolatForm.StartPosition = FormStartPosition.CenterScreen

            ' FormClosing: csak elrejtjük, főablak vissza
            AddHandler kapcsolatForm.FormClosing, Sub(s, ev)
                                                      ev.Cancel = True
                                                      kapcsolatForm.Hide()
                                                      ' Főablak visszahozása
                                                      If Me.WindowState = FormWindowState.Minimized Then
                                                          Me.WindowState = FormWindowState.Normal
                                                          Me.Activate()
                                                          Me.BringToFront()
                                                      End If
                                                  End Sub

            kapcsolatForm.Show()
            kapcsolatForm.BringToFront()
            kapcsolatForm.Activate()
        Else
            If Not kapcsolatForm.Visible Then
                kapcsolatForm.Show()
            End If
            If kapcsolatForm.WindowState = FormWindowState.Minimized Then
                kapcsolatForm.WindowState = FormWindowState.Normal
            End If
            kapcsolatForm.BringToFront()
            kapcsolatForm.Activate()
        End If
    End Sub


    Private Function CreateStyledButton(text As String, icon As Image) As Button
        Dim theme = ThemeManager.GetCurrentTheme()
        Dim btn As New Button()
        btn.Text = text
        btn.Image = New Bitmap(icon, New Size(26, 26))
        btn.TextImageRelation = TextImageRelation.ImageAboveText
        btn.Size = New Size(120, 54)
        btn.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        btn.FlatStyle = FlatStyle.Flat
        btn.BackColor = theme.ButtonBackColor
        btn.ForeColor = theme.ForeColor
        btn.FlatAppearance.MouseOverBackColor = theme.AccentColor
        btn.FlatAppearance.MouseDownBackColor = theme.AccentColor
        btn.ImageAlign = ContentAlignment.TopCenter
        btn.TextAlign = ContentAlignment.BottomCenter
        btn.Margin = New Padding(6, 0, 6, 0)
        Return btn
    End Function



    Private Sub Ujrapozicionalas(sender As Object, e As EventArgs)
        If panelMain Is Nothing OrElse panelMain.IsDisposed Then Return

        Dim margin As Integer = 16
        Dim contentTopPad As Integer = 10   ' kicsit lejjebb kezdjen minden

        ' <<< HIÁNYZÓ VÁLTOZÓK VISSZATÉVE >>>
        Dim robotW As Integer = 0
        Dim gap As Integer = 0
        If PictureBoxRobot IsNot Nothing AndAlso Not PictureBoxRobot.IsDisposed Then
            robotW = PictureBoxRobot.Width
            gap = 16                         ' távolság a robot és a szervizpanel között
        End If
        ' <<< / >>>

        ' --- Szervizelőzmények az alertsPanel ALÁ ---
        If szervizElPanel IsNot Nothing AndAlso Not szervizElPanel.IsDisposed Then
            Dim topOfContent As Integer =
            If(alertsPanel IsNot Nothing AndAlso Not alertsPanel.IsDisposed,
               alertsPanel.Bottom + margin + contentTopPad,
               margin + contentTopPad)

            szervizElPanel.Top = topOfContent
            szervizElPanel.Left = margin
            szervizElPanel.Width = Math.Max(260, panelMain.ClientSize.Width - (margin + robotW + gap + margin))
            szervizElPanel.Height = 180
        End If


        ' --- Robot a szervizElPanel mellé (a finom lejjebb tolást a PozicionaldRobotot intézi) ---
        PozicionaldRobotot()

        ' --- Fő gombok: a szervizpanel alá, középre igazítva, kis képernyőn tördelve ---
        If gombPanel IsNot Nothing AndAlso Not gombPanel.IsDisposed Then
            Dim maxWidth = panelMain.ClientSize.Width - 40
            Dim needWidth = gombPanel.PreferredSize.Width

            If needWidth > maxWidth Then
                gombPanel.WrapContents = True
                gombPanel.Width = maxWidth
            Else
                gombPanel.WrapContents = False
                gombPanel.Width = needWidth
            End If
            gombPanel.AutoSize = True

            Dim yPozicio As Integer = If(szervizElPanel IsNot Nothing AndAlso Not szervizElPanel.IsDisposed,
                                      szervizElPanel.Bottom + 12, 240)
            gombPanel.Location = New Point((panelMain.ClientSize.Width - gombPanel.Width) \ 2, yPozicio)
        End If

        ' --- UserLog sáv a gombok alatt, teljes szélességben ---
        Dim userLog = UserLogService.GetLabel()
        If userLog IsNot Nothing AndAlso Not userLog.IsDisposed Then
            userLog.Left = margin
            userLog.Width = panelMain.ClientSize.Width - (2 * margin)
            userLog.Top = If(gombPanel IsNot Nothing AndAlso Not gombPanel.IsDisposed,
                     gombPanel.Bottom + 8, 320)
            userLog.Visible = True
            userLog.BringToFront()
            UserLogService.Update("⏳ Prémium státusz ellenőrzése...", Color.Goldenrod)

        End If

        ' --- Reklám panel a UserLog/gombok alá igazítva ---
        ' Ujrapozicionalas(...)
        If reklamPanel IsNot Nothing AndAlso Not reklamPanel.IsDisposed Then
            Dim baseTop As Integer = If(UserLogService.GetLabel()?.Visible, UserLogService.GetLabel().Bottom + 10,
                                If(gombPanel IsNot Nothing AndAlso Not gombPanel.IsDisposed, gombPanel.Bottom + 30, 350))

            reklamPanel.Top = baseTop
            reklamPanel.Left = margin
            reklamPanel.Width = panelMain.ClientSize.Width - (2 * margin)

            ' MENNYI HELYET HAGYJUNK AZ ÉRTÉKELÉSEKNEK?
            Dim reviewH As Integer = 0
            If reviewPanel IsNot Nothing AndAlso Not reviewPanel.IsDisposed Then
                reviewH = Math.Max(28, reviewPanel.PreferredSize.Height) + 8   ' ← legalább 28 px
            End If

            Dim maxReklamH As Integer = panelMain.ClientSize.Height - reklamPanel.Top - margin - reviewH
            reklamPanel.Height = Math.Max(220, maxReklamH)
        End If

        ' Értékelések: középre és láthatóra
        If reviewPanel IsNot Nothing AndAlso Not reviewPanel.IsDisposed Then
            reviewPanel.Top = reklamPanel.Bottom + 6
            reviewPanel.Left = (panelMain.ClientSize.Width - reviewPanel.PreferredSize.Width) \ 2
            reviewPanel.Width = Math.Min(panelMain.ClientSize.Width - 2 * margin, reviewPanel.PreferredSize.Width)
            reviewPanel.Visible = True
            reviewPanel.BringToFront()
        End If



        ' --- Verziószám bal alsó sarok ---
        If lblVerzio IsNot Nothing AndAlso Not lblVerzio.IsDisposed Then
            lblVerzio.Left = 8
            lblVerzio.Top = Me.ClientSize.Height - lblVerzio.Height - 8
        End If
    End Sub







    Private Function LoadEmbeddedImage(resourceName As String) As Image
        Dim asm = Assembly.GetExecutingAssembly()
        Using s = asm.GetManifestResourceStream(resourceName)
            If s Is Nothing Then Throw New FileNotFoundException($"Hiányzó erőforrás: {resourceName}")
            Using buffer As New MemoryStream()
                s.CopyTo(buffer)
                buffer.Position = 0
                Using tmpImg As Image = Image.FromStream(buffer)
                    Return CType(tmpImg.Clone(), Image)
                End Using
            End Using
        End Using
    End Function


    Public Async Sub CheckHomerseklet(sender As Object, e As EventArgs)
        Dim logThisTick As Boolean = ShouldLogTemps(10)
        Dim avgTempNullable As Double? = Nothing

        Try
            ' --- LHM olvasás háttérszálon, KÖZÖS LOCK + TIMEOUT + rekurzív bejárás ---
            Dim readResult = Await Task.Run(Function() As Tuple(Of Double?, List(Of String))
                                                Dim cpuTemps As New List(Of Double)
                                                Dim localLog As New List(Of String)

                                                Dim compRef As LhmComputer = _computerLibre
                                                If compRef Is Nothing Then
                                                    Return Tuple.Create(DirectCast(Nothing, Double?), localLog)
                                                End If

                                                EnsureLhmOpen()
                                                If compRef.Hardware Is Nothing OrElse compRef.Hardware.Count = 0 Then
                                                    Return Tuple.Create(DirectCast(Nothing, Double?), localLog)
                                                End If

                                                Dim ok = HardwareSync.TryWithLhmLock(Sub()
                                                                                         Dim Walk As Action(Of Lhm.IHardware) = Nothing
                                                                                         Walk = Sub(node As Lhm.IHardware)
                                                                                                    If node Is Nothing Then Exit Sub
                                                                                                    Try : node.Update() : Catch : Exit Sub : End Try
                                                                                                    If node.Sensors IsNot Nothing Then
                                                                                                        For Each s In node.Sensors
                                                                                                            If s Is Nothing OrElse Not s.Value.HasValue Then Continue For
                                                                                                            If s.SensorType = Lhm.SensorType.Temperature AndAlso node.HardwareType = Lhm.HardwareType.Cpu Then
                                                                                                                cpuTemps.Add(CDbl(s.Value.Value))
                                                                                                                If DetailedTempLogging AndAlso logThisTick Then
                                                                                                                    localLog.Add($"🌡 {node.Name} | {s.Name}: {s.Value.Value:0.0} °C")
                                                                                                                End If
                                                                                                            End If
                                                                                                        Next
                                                                                                    End If
                                                                                                    If node.SubHardware IsNot Nothing Then
                                                                                                        For Each ch In node.SubHardware
                                                                                                            Walk(ch)
                                                                                                        Next
                                                                                                    End If
                                                                                                End Sub

                                                                                         For Each root In compRef.Hardware
                                                                                             Walk(root)
                                                                                         Next
                                                                                     End Sub, 1500)

                                                Dim avg As Double? = If(ok AndAlso cpuTemps.Count > 0, cpuTemps.Average(), DirectCast(Nothing, Double?))
                                                Return Tuple.Create(avg, localLog)
                                            End Function)


            ' --- a Tuple feldolgozása ---
            Dim logLines As List(Of String) = Nothing

            If readResult Is Nothing Then
                avgTempNullable = Nothing
                logLines = New List(Of String)()
            Else
                avgTempNullable = readResult.Item1
                logLines = If(readResult.Item2, New List(Of String)())
            End If

            ' --- Naplózás a záron kívül ---
            If DetailedTempLogging AndAlso logThisTick AndAlso logLines IsNot Nothing AndAlso logLines.Count > 0 Then
                For Each line In logLines
                    Logger.Log(line)
                Next
            End If

            If logThisTick Then
                If avgTempNullable.HasValue Then
                    Logger.Log($"🌡 CPU átlag: {avgTempNullable.Value:0.0} °C")
                Else
                    Logger.Log("🌡 CPU hőmérséklet nem olvasható.")
                End If
            End If

            ' --- UI frissítés ---
            Dim uiTemp As Double = If(avgTempNullable.HasValue, avgTempNullable.Value, 0)
            If Not Me.IsDisposed AndAlso Me.IsHandleCreated Then
                If Me.InvokeRequired Then
                    ' Kerüljük a MethodInvoker névütközést -> használj Action-t:
                    Me.BeginInvoke(New Action(Sub() UpdateTemperatureUI(uiTemp)))
                    ' alternatíva: Me.BeginInvoke(New System.Windows.Forms.MethodInvoker(Sub() UpdateTemperatureUI(uiTemp)))
                Else
                    UpdateTemperatureUI(uiTemp)
                End If
            End If

            ' --- CPU terheltség külön szálon ---
            Dim cpuUsage As Single = Await Task.Run(Function() GetCurrentCpuUsage())
            AllitsdHomersekletTimerInterval(uiTemp, cpuUsage)

        Catch ex As Exception
            Logger.Log("❌ CheckHomerseklet hiba: " & ex.Message)
            UpdateTemperatureUI(0, True)
        End Try
    End Sub



    Public Function GetCurrentCpuUsage() As Single
        Try
            Using cpuCounter As New PerformanceCounter("Processor", "% Processor Time", "_Total")
                cpuCounter.NextValue()
                Threading.Thread.Sleep(1000) ' mindig várj 1 másodpercet!
                Return cpuCounter.NextValue()
            End Using
        Catch ex As Exception
            Logger.Log($"⚠️ CPU mérés hiba: {ex.Message}")
            Return 0
        End Try
    End Function
    ' --- Új segédfüggvény ---
    Private Sub AllitsdHomersekletTimerInterval(avgTemp As Double, cpuUsage As Single)
        Dim minInterval As Integer = 5000     ' 5 mp
        Dim baseInterval As Integer = 10000   ' 10 mp
        Dim maxInterval As Integer = 30000    ' 30 mp

        Dim target As Integer = baseInterval

        ' Ha magas a hőmérséklet vagy CPU terhelés → gyakrabban
        If avgTemp >= 75 OrElse cpuUsage >= 70 Then
            target = minInterval
            ' Ha alacsony a hőmérséklet és terhelés → ritkábban
        ElseIf avgTemp <= 45 AndAlso cpuUsage <= 20 Then
            target = maxInterval
        End If

        If homersekletTimer IsNot Nothing AndAlso homersekletTimer.Interval <> target Then
            homersekletTimer.Interval = target
            Logger.Log($"🌡️ Hőmérséklet timer adaptívan átállítva: {target \ 1000}s (átlag: {avgTemp:0.#}°C, CPU: {cpuUsage:0.#}%)")
        End If
    End Sub




    Public Sub FrissitsdAllapotSavat(szoveg As String, tipus As String)
        If lblAllapot Is Nothing OrElse lblAllapot.IsDisposed Then Return

        If lblAllapot.InvokeRequired Then
            lblAllapot.Invoke(Sub() FrissitsdAllapotSavat(szoveg, tipus))
            Return
        End If

        currentStatusType = tipus.ToLower()
        currentStatusText = szoveg

        Select Case currentStatusType
            Case "info"
                lblAllapot.Text = "✔ " & currentStatusText
                ThemeManager.ApplyStatusTheme(ThemeManager.StatusTheme.Normal)
            Case "warning"
                lblAllapot.Text = "⚠ " & currentStatusText
                ThemeManager.ApplyStatusTheme(ThemeManager.StatusTheme.Warning)
            Case "error"
                lblAllapot.Text = "✖ " & currentStatusText
                ThemeManager.ApplyStatusTheme(ThemeManager.StatusTheme.Error)
            Case Else
                lblAllapot.Text = currentStatusText
                ThemeManager.ApplyStatusTheme(ThemeManager.StatusTheme.Normal)
        End Select
    End Sub








    Private Sub UpdateTemperatureUI(avgTemp As Double, Optional sensorErrorDetected As Boolean = False)
        ' --- rate limit a userloghoz: max 10 percenként ---
        Static nextTempUserLogAt As DateTime = DateTime.MinValue
        Static lastWasAlert As Boolean = False
        Static lastShown As Double = Double.NaN
        Static lastAt As DateTime = DateTime.MinValue

        Dim bigChange = If(Double.IsNaN(lastShown), True, Math.Abs(avgTemp - lastShown) >= 2.0)
        Dim timeOk = (DateTime.Now - lastAt) >= TimeSpan.FromMinutes(10) ' ← 10 perc
        ' USERLOG: legfeljebb 10 percenként (kritikusan magasnál azonnal)
        Dim now As DateTime = DateTime.Now
        Dim due As Boolean = (now >= nextTempUserLogAt) OrElse (avgTemp >= 80)

        If due Then
            If avgTemp >= 80 Then
                UserLogService.UserWarn($"Magas CPU hőmérséklet: {avgTemp:0} °C – javasolt tisztítás.")
            Else
                UserLogService.UserInfo($"🌡 CPU hőmérséklet: {avgTemp:0} °C")
            End If
            nextTempUserLogAt = now.AddMinutes(10)
        End If

        ' --- 1) Gamer mód: játék közben 95°C alatt némaság és UI-figyelmeztetés elrejtése ---
        Try
            If GameMode.IsEnabled() Then
                Dim curCpu As Double
                Try
                    curCpu = GetCurrentCpuUsage()
                Catch
                    curCpu = 0
                End Try

                If GameMode.IsGameLikely(curCpu) AndAlso avgTemp < 95 Then
                    FrissitsdAllapotSavat("🎮 Játék mód – figyelmeztetés szünetel", "info")
                    If lblFigyelmeztetes IsNot Nothing Then lblFigyelmeztetes.Visible = False
                    If lblHomersekletAdat IsNot Nothing Then lblHomersekletAdat.Visible = False
                    lastWasAlert = False
                    Exit Sub
                End If
            End If
        Catch
            ' Gamer mód / CPU lekérdezés hibája ne állítsa meg a frissítést
        End Try

        ' --- 2) Szenzorhiba ---
        If sensorErrorDetected Then
            FrissitsdAllapotSavat("Hőmérséklet szenzorhiba!", "error")
            If lblFigyelmeztetes IsNot Nothing Then
                lblFigyelmeztetes.Visible = True
                lblFigyelmeztetes.Text = "Nem elérhető a hőmérséklet szenzor!"
            End If
            If lblHomersekletAdat IsNot Nothing Then lblHomersekletAdat.Visible = False
            lastWasAlert = False
            Return
        End If

        ' --- 3) Figyelmeztetések globálisan kikapcsolva ---
        If SettingsService.Beallitasok.MutassonFigyelmeztetest <> 1 Then
            FrissitsdAllapotSavat("Állapot: Rendben", "info")
            lblFigyelmeztetes.Visible = False
            lblHomersekletAdat.Visible = False
            lastWasAlert = False
            Return
        End If

        ' --- 4) Küszöbértékek kezelése ---
        Dim limit As Integer = 95
        Dim gm As Integer = 0
        Try : gm = SettingsService.Beallitasok.GamerMod : Catch : gm = 0 : End Try
        If gm = 2 Then ' 2 = Gamer mód (AUTO), ha nálad más az érték, írd át
            limit = 98
        End If

        If avgTemp >= limit Then
            ' Túlmelegedés gyanúja
            FrissitsdAllapotSavat("Túlmelegedés gyanúja", "warning")

            If lblFigyelmeztetes IsNot Nothing Then
                lblFigyelmeztetes.Visible = True
                lblFigyelmeztetes.Text = $"Figyelem! Az átlaghőmérséklet: {avgTemp:0.0} °C"
            End If

            If lblHomersekletAdat IsNot Nothing Then
                lblHomersekletAdat.Visible = True
                lblHomersekletAdat.Text = $"Átlaghőmérséklet: {avgTemp:0.0} °C"
            End If

            If Not lastWasAlert Then
                Try
                    HangjelzesManager.JatszdLeHangjelzest(True) ' fontos riasztás
                Catch
                    ' hanghiba lenyelése
                End Try
                lastWasAlert = True
            End If

        Else
            ' Minden rendben
            FrissitsdAllapotSavat("Állapot: Rendben", "info")

            If lblFigyelmeztetes IsNot Nothing Then lblFigyelmeztetes.Visible = False
            If lblHomersekletAdat IsNot Nothing Then lblHomersekletAdat.Visible = False

            lastWasAlert = False
        End If
    End Sub






    Private Async Function LoadAllContent() As Task
        kevertLista = BuildMixedList()
    End Function
    Private Async Sub FormDashboard_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Try
            ' 0) Prémium címke védelme (téma felülírás ellen)
            If lblPremium IsNot Nothing Then lblPremium.Tag = "no-theme"

            UserLogService.InitLog(panelMain)
            UserLogService.Update("Itt láthatja, mit csinál a program a háttérben! ⏳ Napló előkészítése folyamatban...", Color.DarkOrange)

            ' 1) Téma
            Await ApplyTheme()

            ' 2) Prémium felirat
            Await FrissitsPremiumFeliratAsync(PremiumStatus.IsPremium, PremiumStatus.GetLejarDatumDisplay())

            ' 3) Szervizelőzmények
            Await ToltsdBeSzervizElozmenyekAsync()

            ' 4) Prémium státusz változására frissítsen


            ' 5) REKLÁMOK – cache alapú betöltés + háttér frissítés
            Try
                ' esemény: ha a háttérfrissítés új adatot hozott, töltsük újra a listát
                AddHandler HttpService.ReklamFrissult,
                Sub()
                    Try
                        Dim cp = HttpService.Reklam_GetCachePath()
                        Logger.Log("🔔 ReklámFrissult esemény – UI újratölti a listát.")
                        BetoltReklamok(cp)
                    Catch ex2 As Exception
                        Logger.Log($"❌ ReklámFrissult handler hiba: {ex2.Message}")
                    End Try
                End Sub

                ' induláskori cache/letöltés (nem blokkol)
                Logger.Log("▶ Reklám_EnsureAtStartupAsync hívás…")
                Await HttpService.Reklam_EnsureAtStartupAsync()

                ' cache azonnali megjelenítése + darabszám log
                Dim cachePath = HttpService.Reklam_GetCachePath()
                If File.Exists(cachePath) Then
                    Dim txt = File.ReadAllText(cachePath, Encoding.UTF8)
                    Dim arr As JToken = Nothing
                    Try
                        arr = JToken.Parse(txt)
                    Catch
                        arr = Nothing
                    End Try

                    Dim count As Integer = 0
                    If TypeOf arr Is JArray Then count = DirectCast(arr, JArray).Count
                    Logger.Log($"🖼 Reklám cache betöltve: {cachePath} | tételek: {count}")

                    BetoltReklamok(cachePath)
                Else
                    Logger.Log("ℹ️ Nincs még reklám cache fájl – várakozás a háttérfrissítésre.")
                    BetoltReklamok("") ' ürítsd a listát/„nincs ajánlat”
                End If

                ' időzített automata frissítés
                HttpService.Reklam_StartAutoRefresh(30)
            Catch ex As Exception
                Logger.Log($"❌ Reklám inicializálási hiba: {ex.Message}")
            End Try

            ' 6) Állapotsáv
            Try
                UpdateStatusBarColors()
                FrissitsdAllapotSavat(currentStatusText, currentStatusType)
            Catch ex As Exception
                Logger.Log($"⚠️ Állapotsáv frissítés hiba: {ex.Message}")
            End Try

            ' 7) Facebook posztok letöltése
            Try
                Await HttpService.LetoltEsMentFacebookPostsAsync()
            Catch ex As Exception
                Logger.Log($"⚠️ Facebook letöltés hiba: {ex.Message}")
            End Try

            ' 8) Egyéb tartalom
            Try
                Await LoadAllContent()
            Catch ex As Exception
                Logger.Log($"⚠️ Egyéb tartalom betöltési hiba: {ex.Message}")
            End Try

        Catch ex As Exception
            Logger.Log($"❌ FormDashboard_Load hiba: {ex.Message}")
        End Try

        ' --- USERLOG: gombPanel alá, reklámPanel fölé ---
        Try
            UserLogService.DarkModeAktiv = (ThemeManager.GetCurrentTheme().BackColor.GetBrightness() < 0.5)
            UserLogService.InitLog(panelMain)

            If mlStatus IsNot Nothing Then
                mlStatus.Flash("✔ Kész", 1000)
                mlStatus.Visible = False
                lblAllapot.Visible = True
            End If

            Dim userLog = UserLogService.GetLabel()
            If userLog IsNot Nothing AndAlso Not userLog.IsDisposed Then
                userLog.AutoSize = False
                userLog.Height = 26
                userLog.Left = 16
                userLog.Width = panelMain.ClientSize.Width - 32
                userLog.Top = If(gombPanel IsNot Nothing, gombPanel.Bottom + 8, 320)
                userLog.Visible = True
                userLog.BringToFront()
            End If
        Catch ex As Exception
            Logger.Log("❌ UserLog init hiba: " & ex.Message)
        End Try
        AddHandler PremiumStatus.Changed,
    Sub()
        Try
            Dim isPrem = PremiumStatus.IsPremium
            If rustDeskMenu IsNot Nothing Then
                rustDeskMenu.Enabled = isPrem
                rustDeskMenu.ToolTipText = If(isPrem, "", "Ez a funkció csak prémium ügyfélként elérhető.")
            End If
            If trayIcon IsNot Nothing Then
                trayIcon.Icon = GetAppIcon(isPrem)
                trayIcon.Text = If(isPrem, "NAP-TEAM Ügyfélprogram (Prémium)", "NAP-TEAM Ügyfélprogram")
            End If
        Catch
        End Try
    End Sub
        ' ✅ Hőmérsékletfigyelés timer
        homersekletTimer.Interval = 30000
        AddHandler homersekletTimer.Tick, AddressOf CheckHomerseklet
        homersekletTimer.Start()
    End Sub

    Private Function GetAppIcon(Optional premium As Boolean = False) As Icon
        Try
            Dim ikonPath As String = If(premium,
            Path.Combine(Application.StartupPath, "napteam_icon_gold.ico"),
            Path.Combine(Application.StartupPath, "napteam_icon.ico"))

            If Not File.Exists(ikonPath) Then
                ikonPath = Path.Combine(Application.StartupPath, "napteam_icon.ico")
            End If

            Return New Icon(ikonPath)
        Catch
            Return SystemIcons.Application
        End Try
    End Function


    Private Sub FormDashboard_FormClosed(sender As Object, e As FormClosedEventArgs) Handles MyBase.FormClosed
        If gunaScroll IsNot Nothing Then
            gunaScroll.Dispose()
            gunaScroll = Nothing
        End If
    End Sub


    Private Sub ExitApp(sender As Object, e As EventArgs)
        Try
            If trayIcon IsNot Nothing Then
                trayIcon.Visible = False
                trayIcon.Dispose()
            End If
            If contextMenu IsNot Nothing Then contextMenu.Dispose()
        Finally
            Application.Exit()
        End Try
    End Sub

    Private Sub InitOptimalizalasTimer()
        If optimalizalasTimer IsNot Nothing Then
            optimalizalasTimer.Stop()
            RemoveHandler optimalizalasTimer.Tick, AddressOf OptimalizalasTimer_Tick
        End If

        optimalizalasTimer = New Timer()
        optimalizalasTimer.Interval = 10 * 60 * 1000 ' Ellenőrizze 10 percenként (állítható)
        AddHandler optimalizalasTimer.Tick, AddressOf OptimalizalasTimer_Tick
        optimalizalasTimer.Start()
    End Sub

    Private Sub OptimalizalasTimer_Tick(sender As Object, e As EventArgs)
        Try
            Dim allapot = SettingsService.Beallitasok.Optimalizalas ' 0 = Ki, 1 = Be, 2 = Auto

            If allapot = 0 Then Return ' Soha ne fusson automatikusan

            ' Intervallum kiszámítása
            Dim intervallumNap As Integer = 7 ' alapértelmezett: 1 hét
            If allapot = 1 Then
                Select Case SettingsService.Beallitasok.OptimalizalasIntervallum
                    Case 0 : intervallumNap = 1    ' Naponta
                    Case 1 : intervallumNap = 7    ' Hetente
                    Case 2 : intervallumNap = 30   ' Havonta
                    Case 3 : intervallumNap = 90   ' 3 havonta
                    Case Else : intervallumNap = 7
                End Select
            ElseIf allapot = 2 Then
                intervallumNap = 7 ' AUTO: mi döntjük el, pl. heti
            End If

            ' Ellenőrizd mikor volt utoljára optimalizálás
            Dim lastRun As DateTime = SettingsService.Beallitasok.LastOptimalizalasRun
            If lastRun > DateTime.MinValue Then
                If (DateTime.Now - lastRun).TotalDays < intervallumNap Then Return
            End If

            ' Futtatás (külön szálon ajánlott, de most sima hívás)
            ModOptimalizalas.FuttassAlapTisztitast()
            SettingsService.Beallitasok.LastOptimalizalasRun = DateTime.Now
            SettingsService.Ments() ' szerverre is!

            Logger.Log("Automatikus optimalizálás sikeresen lefutott: " & DateTime.Now)
        Catch ex As Exception
            Logger.Log("Automatikus optimalizálás hiba: " & ex.Message)
        End Try
    End Sub
    Public Sub SetStatusColor(c As Color)
        currentStatusColor = c
        If statusPanel IsNot Nothing Then
            statusPanel.BackColor = c
            lblAllapot.BackColor = c
            lblPremium.BackColor = c
            statusPanel.Invalidate()
        End If
    End Sub

    ''' <summary>
    ''' A státusz sáv és badge háttérszínét mindig helyesre állítja (aktuális állapotnak megfelelően).
    ''' </summary>
    Public Sub UpdateStatusBarColors()
        If statusPanel IsNot Nothing Then
            statusPanel.BackColor = currentStatusColor
        End If
        If lblAllapot IsNot Nothing Then
            lblAllapot.BackColor = currentStatusColor
        End If
        If lblPremium IsNot Nothing Then
            lblPremium.BackColor = currentStatusColor
        End If
    End Sub

    ' FormDashboard-ban, osztályon belül
    Private Function BuildMixedList() As List(Of Tuple(Of Object, Boolean))
        Dim out As New List(Of Tuple(Of Object, Boolean))()

        ' 1) Gépek (JSON az EXE mellől)
        Try
            Dim cp = HttpService.Reklam_GetCachePath()
            If File.Exists(cp) Then
                Dim gepek = JsonConvert.DeserializeObject(Of List(Of Termek))(File.ReadAllText(cp, Encoding.UTF8))
                If gepek IsNot Nothing Then
                    For Each t In gepek
                        If t IsNot Nothing Then out.Add(Tuple.Create(DirectCast(t, Object), False))
                    Next
                End If
            Else
                Logger.Log("⚠️ gepek-export.json nem található (BuildMixedList): " & cp)
            End If
        Catch ex As Exception
            Logger.Log("❌ Gépek JSON feldolgozási hiba (BuildMixedList): " & ex.Message)
        End Try

        ' 2) Facebook posztok (EXE mellől)
        Try
            Dim fbPath = Path.Combine(Application.StartupPath, "facebook_posts.json")
            If File.Exists(fbPath) Then
                Dim raw = File.ReadAllText(fbPath, Encoding.UTF8)
                Dim obj = JObject.Parse(raw)
                Dim arr As JArray = TryCast(obj?("data"), JArray)
                If arr IsNot Nothing Then
                    For Each post As JObject In arr
                        Dim tartalom As String = post("message")?.ToString()
                        Dim kepUrl As String = post("full_picture")?.ToString()
                        If Not String.IsNullOrWhiteSpace(tartalom) Then
                            Dim fbItem As New Termek With {
                            .nev = "Facebook poszt",
                            .rovid_leiras = tartalom,
                            .kep = If(Not String.IsNullOrEmpty(kepUrl), kepUrl, "facebook_default_image.png")
                        }
                            out.Add(Tuple.Create(DirectCast(fbItem, Object), False))
                        End If
                    Next
                End If
            End If
        Catch ex As Exception
            Logger.Log("⚠️ Facebook lista beolvasási hiba (BuildMixedList): " & ex.Message)
        End Try

        ' 3) Helyi képek (reklamok\)
        Try
            Dim reklamDir = Path.Combine(Application.StartupPath, "reklamok")
            If Directory.Exists(reklamDir) Then
                For Each f In Directory.GetFiles(reklamDir)
                    If {".jpg", ".jpeg", ".png", ".bmp", ".webp"}.Contains(Path.GetExtension(f).ToLower()) Then
                        out.Add(Tuple.Create(DirectCast(f, Object), True))
                    End If
                Next
            End If
        Catch ex As Exception
            Logger.Log("⚠️ Reklám képek beolvasási hiba (BuildMixedList): " & ex.Message)
        End Try

        ' Keverés egyszer, központilag
        Dim rnd As New Random()
        Return out.OrderBy(Function(x) rnd.Next()).ToList()
    End Function



End Class

