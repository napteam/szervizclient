Imports System.Net.Http
Imports System.Text
Imports System.Windows.Forms
Imports System.Threading.Tasks
Imports System.IO
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports System.Net
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Linq
Public Class FormKapcsolatChat
    Inherits Form

    Private WithEvents txtUzenet As New TextBox()
    Private WithEvents btnKuldes As New Button()
    Private panelChat As New FlowLayoutPanel()
    Private chatFrissito As New Timer()            ' <-- példány itt
    Private guid As String
    Private btnScreenshot As Button
    Private btnClipboardScreenshot As Button
    Private bottomPanel As Panel
    Private split As SplitContainer
    Private infoPanel As Panel
    Private toolTip As ToolTip = New ToolTip()

    ' --- Nyitvatartás kártya elemei a jobb panelen ---
    Private nyitPanel As Panel
    Private lblNyitTitle As Label
    Private lblHPSor As Label
    Private lblSzoSor As Label
    Private lblVasSor As Label
    Private lblNyitStatus As Label
    Private nyitStatusTimer As Timer               ' <-- NEM WithEvents, és lent példányosítjuk

    Private ReadOnly _sendLock As New Threading.SemaphoreSlim(1, 1)
    Private ReadOnly _shotLock As New Threading.SemaphoreSlim(1, 1)
    Private ReadOnly _clipShotLock As New Threading.SemaphoreSlim(1, 1)
    ' Téma cache – több helyen használod
    Private theme As ThemeManager.ThemeColors

    ' Jobb oldali infó panel fix szélessége (UpdateSplitter és társai használják)
    Private Const RightPanelWidth As Integer = 320
    Private infoLayout As TableLayoutPanel          ' jobb oldali tartó
    Private Const RightPanelBaseWidth As Integer = 420
    Private dpiScale As Double = 1.0
    Public Function GetClientId() As String
        Return GetClientIdAsync().GetAwaiter().GetResult()
    End Function




    Public Sub New()

        ' --- Globális hibalog rákötése még az InitializeComponent előtt ---
        AddHandler Application.ThreadException,
        Sub(sender As Object, ev As Threading.ThreadExceptionEventArgs)
            LogErr("Application.ThreadException", ev.Exception)
        End Sub

        AddHandler AppDomain.CurrentDomain.UnhandledException,
        Sub(sender As Object, ev As UnhandledExceptionEventArgs)
            Dim ex = TryCast(ev.ExceptionObject, Exception)
            If ex IsNot Nothing Then
                LogErr("AppDomain.UnhandledException", ex)
            Else
                Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [T{Threading.Thread.CurrentThread.ManagedThreadId}] UnhandledException (non-Exception): {ev.ExceptionObject}")
            End If
        End Sub

        ' --- 1) Designer inicializálás ---
        LogStep("1. InitializeComponent előtt")
        Try
            InitializeComponent()

            LogStep("1. InitializeComponent OK")

            Using g = Me.CreateGraphics()
                dpiScale = Math.Max(1.0, Math.Round(g.DpiX / 96.0, 2))
            End Using

        Catch ex As Exception
            LogErr("InitializeComponent", ex)
            MessageBox.Show("Betöltési hiba (InitializeComponent):" & Environment.NewLine &
                        If(ex.InnerException IsNot Nothing, ex.InnerException.ToString(), ex.ToString()),
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Me.Close()
            Return
        End Try

        ' --- 2) ToolTip létrehozás ---
        Try
            toolTip = New ToolTip()
            LogStep("2. ToolTip OK")
        Catch ex As Exception
            LogErr("ToolTip create", ex)
            MessageBox.Show("Betöltési hiba (ToolTip):" & Environment.NewLine & ex.ToString(),
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Me.Close() : Return
        End Try

        ' --- 3) Téma lekérése ---
        Try
            theme = ThemeManager.GetCurrentTheme()
            LogStep("3. Theme lekérés OK")
        Catch ex As Exception
            LogErr("ThemeManager.GetCurrentTheme", ex)
            MessageBox.Show("Betöltési hiba (Theme lekérés):" & Environment.NewLine & ex.ToString(),
                        "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Me.Close() : Return
        End Try

        ' --- 4) Ablak beállítások ---
        Try
            Me.Text = "Kapcsolat / Üzenetküldés"
            Me.Size = New Size(1200, 700)
            Me.StartPosition = FormStartPosition.CenterScreen
            LogStep("4. Ablak beállítások OK")
        Catch ex As Exception
            LogErr("ablak-beállítások", ex)
            Me.Close() : Return
        End Try

        ' --- 5) SplitContainer + Resize ---
        Try
            split = New SplitContainer() With {
    .Dock = DockStyle.Fill,
    .Orientation = Orientation.Vertical,
    .SplitterWidth = 6,
    .FixedPanel = FixedPanel.Panel2
}
            Me.Controls.Add(split)

            ' csak akkor állítjuk, ha már van méret
            AddHandler Me.Load, Sub()
                                    split.Panel2MinSize = CInt(RightPanelBaseWidth * dpiScale)
                                    UpdateSplitter()
                                End Sub
            AddHandler split.SizeChanged,
    Sub(sender As Object, e As EventArgs)
        UpdateSplitter()
    End Sub

            AddHandler Me.Resize, AddressOf FormKapcsolatChat_Resize


            LogStep("5. SplitContainer + Resize OK")
        Catch ex As Exception
            LogErr("SplitContainer létrehozás", ex)
            Me.Close() : Return
        End Try

        ' --- 6) Jobb oldal / Info panel + elérhetőségek ---
        Try
            infoPanel = New Panel With {
    .Dock = DockStyle.Fill,
    .BackColor = theme.PanelBackColor,
    .AutoScroll = True
}
            split.Panel2.Controls.Add(infoPanel)

            infoLayout = New TableLayoutPanel With {
    .Dock = DockStyle.Top,
    .AutoSize = True,
    .AutoSizeMode = AutoSizeMode.GrowAndShrink,
    .ColumnCount = 1,
    .Padding = New Padding(12)
}
            infoLayout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0!))
            infoPanel.Controls.Add(infoLayout)
            ' --- FEJLÉC: Szerviz elérhetőségei ---
            Dim lblFejlec As New Label With {
    .Text = "📍 A szerviz elérhetőségei, nyitvatartása:",
    .Font = New Font("Segoe UI", 12, FontStyle.Bold),
    .AutoSize = True,
    .ForeColor = theme.InfoPanelForeColor,
    .Location = New Point(10, 10)
}
            infoLayout.Controls.Add(lblFejlec)
            infoLayout.Controls.Add(MakeSpacer(6))   ' <-- üres sor a fejléc és a cím között
            ' --- CÍM ---
            Dim lblCim As New Label With {
    .Text = "📍 Cím: 1104 Budapest, Mádi utca 122.",
    .Font = New Font("Segoe UI", 10, FontStyle.Regular),
    .AutoSize = True,
    .MaximumSize = New Size(CInt(RightPanelBaseWidth * dpiScale) - 32, 0),
    .ForeColor = theme.InfoPanelForeColor
}
            infoLayout.Controls.Add(lblCim)

            ' --- TÉRKÉP GOMB ---
            Dim btnTerkep As New Button With {
    .Text = "Térkép megnyitása",
    .AutoSize = True,
    .Font = New Font("Segoe UI", 10, FontStyle.Bold)
}
            AddHandler btnTerkep.Click, Sub()
                                            Try
                                                Dim url = "https://www.google.com/maps/place/NAP-TEAM+sz%C3%A1m%C3%ADt%C3%B3g%C3%A9p+%C3%A9s+laptop+szerviz/@47.4793256,19.1525709,17z/data=!3m1!4b1!4m6!3m5!1s0x4741c33fc5ed8027:0xc5dd045c9f875830!8m2!3d47.479322!4d19.1551458!16s%2Fg%2F11b7dqkcc9?entry=ttu&g_ep=EgoyMDI1MDkwMy4wIKXMDSoASAFQAw%3D%3D"
                                                Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                                            Catch ex As Exception
                                                MessageBox.Show("Nem sikerült megnyitni a térképet: " & ex.Message)
                                            End Try
                                        End Sub
            infoLayout.Controls.Add(btnTerkep)

            ' --- TELEFON ---
            Dim lblTelefon As New LinkLabel With {
    .Text = "📞 +36 20 320 6357",
    .Font = New Font("Segoe UI", 10),
    .LinkColor = theme.InfoPanelLinkColor,
    .ActiveLinkColor = ControlPaint.Dark(theme.InfoPanelLinkColor, 0.7F),
    .VisitedLinkColor = theme.InfoPanelLinkColor,
    .AutoSize = True
}
            AddHandler lblTelefon.Click, Sub()
                                             Try : Process.Start(New ProcessStartInfo("tel:+36203206357") With {.UseShellExecute = True}) : Catch : End Try
                                         End Sub
            infoLayout.Controls.Add(lblTelefon)

            ' --- E-MAIL ---
            Dim lblEmail As New LinkLabel With {
    .Text = "✉ szerviz@nap-team.hu",
    .Font = New Font("Segoe UI", 10),
    .LinkColor = theme.InfoPanelLinkColor,
    .ActiveLinkColor = ControlPaint.Dark(theme.InfoPanelLinkColor, 0.7F),
    .VisitedLinkColor = theme.InfoPanelLinkColor,
    .AutoSize = True
}
            AddHandler lblEmail.Click, Sub()
                                           Try : Process.Start(New ProcessStartInfo("mailto:szerviz@nap-team.hu") With {.UseShellExecute = True}) : Catch : End Try
                                       End Sub
            infoLayout.Controls.Add(lblEmail)
            Dim sepColor = ControlPaint.Dark(theme.PanelBackColor, 0.2F) ' finom, témához illő árnyalat
            infoLayout.Controls.Add(MakeSeparatorLine(sepColor))  ' <-- elválasztó csík a blokkok közé
            LogStep("6. Info panel + elérhetőségek OK")
        Catch ex As Exception
            LogErr("Info panel / elérhetőségek", ex)
            ' nem kritikus: mehet tovább
        End Try

        ' --- 7) Nyitvatartás kártya + timer ---
        Try
            BuildNyitPanel(theme)
            UpdateNyitPanelTexts(theme)
            infoLayout.Controls.Add(MakeSpacer(4))
            infoLayout.Controls.Add(nyitPanel)
            nyitPanel.Dock = DockStyle.Top
            AddHandler ModNyitvatartas.NyitvatartasValtozott, AddressOf NyitvatartasValtozott_Handler

            LogStep("7. Nyitvatartás kártya + timer OK")
        Catch ex As Exception
            LogErr("Nyitvatartás kártya / timer", ex)
        End Try

        ' --- 8) Bal oldal / Chat panel + alsó sáv ---
        Try
            Dim panelChatHolder As New Panel With {.Dock = DockStyle.Fill}
            split.Panel1.Controls.Add(panelChatHolder)

            panelChat.Dock = DockStyle.Fill
            panelChat.FlowDirection = FlowDirection.TopDown
            panelChat.WrapContents = False
            panelChat.AutoScroll = True
            panelChat.Padding = New Padding(10)
            panelChatHolder.Controls.Add(panelChat)

            bottomPanel = New Panel With {.Dock = DockStyle.Bottom, .Height = 46, .BackColor = Color.Transparent}
            panelChatHolder.Controls.Add(bottomPanel)

            txtUzenet.Font = New Font("Segoe UI", 11) : txtUzenet.Height = 34

            btnKuldes = New Button() With {
            .Text = "Küldés",
            .Font = New Font("Segoe UI", 11, FontStyle.Bold),
            .Width = 95, .Height = 34,
            .BackColor = Color.FromArgb(0, 122, 204),
            .ForeColor = Color.White,
            .FlatStyle = FlatStyle.Flat
        }
            btnKuldes.FlatAppearance.BorderSize = 0

            btnScreenshot = New Button() With {.Text = "📸 Teljes képernyőkép", .Font = New Font("Segoe UI", 10), .Width = 130, .Height = 34}
            btnClipboardScreenshot = New Button() With {.Text = "📋 Vágólap kép", .Font = New Font("Segoe UI", 10), .Width = 110, .Height = 34}

            bottomPanel.Controls.AddRange(New Control() {txtUzenet, btnKuldes, btnScreenshot, btnClipboardScreenshot})
            AddHandler bottomPanel.Resize, Sub(sender As Object, e As EventArgs) IgazitsdGombsor()
            IgazitsdGombsor()

            AddHandler txtUzenet.KeyDown, AddressOf TxtUzenet_KeyDown

            ' --- gomb események, reentrancia-védelemmel ---
            AddHandler btnKuldes.Click, Async Sub(sender As Object, e As EventArgs)
                                            If Not Await _sendLock.WaitAsync(0) Then Exit Sub
                                            btnKuldes.Enabled = False
                                            Try
                                                LogStep("btnKuldes.Click → start")
                                                Await btnKuldes_Click()
                                                LogStep("btnKuldes.Click → done")
                                            Catch ex As Exception
                                                LogErr("btnKuldes.Click", ex)
                                                MessageBox.Show("Küldési hiba: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                            Finally
                                                _sendLock.Release()
                                                btnKuldes.Enabled = True
                                            End Try
                                        End Sub

            AddHandler btnScreenshot.Click, Async Sub(sender As Object, e As EventArgs)
                                                If Not Await _shotLock.WaitAsync(0) Then Exit Sub
                                                btnScreenshot.Enabled = False
                                                Try
                                                    LogStep("btnScreenshot.Click → start")
                                                    Await KulddScreenshotot()
                                                    LogStep("btnScreenshot.Click → done")
                                                Catch ex As Exception
                                                    LogErr("btnScreenshot.Click", ex)
                                                    MessageBox.Show("Képernyőkép hiba: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                Finally
                                                    _shotLock.Release()
                                                    btnScreenshot.Enabled = True
                                                End Try
                                            End Sub

            AddHandler btnClipboardScreenshot.Click, Async Sub(sender As Object, e As EventArgs)
                                                         If Not Await _clipShotLock.WaitAsync(0) Then Exit Sub
                                                         btnClipboardScreenshot.Enabled = False
                                                         Try
                                                             LogStep("btnClipboardScreenshot.Click → start")

                                                             Dim fmt As String = Nothing
                                                             Dim bmp As Bitmap = GetClipboardBitmapSTA(fmt)
                                                             If bmp Is Nothing Then
                                                                 MessageBox.Show("A vágólapon nem található kép.")

                                                                 Debug.WriteLine("Clipboard formats: " & If(fmt, "(n/a)"))
                                                                 Return
                                                             End If

                                                             ' PNG memóriába (nincs ideiglenes fájl, kevesebb AV/IO gond)
                                                             Using ms As New MemoryStream()
                                                                 bmp.Save(ms, Imaging.ImageFormat.Png)
                                                                 ms.Position = 0

                                                                 Using http As New Net.Http.HttpClient()
                                                                     Using content As New Net.Http.MultipartFormDataContent()
                                                                         content.Add(New Net.Http.StreamContent(ms), "file", "screenshot.png")
                                                                         content.Add(New Net.Http.StringContent(SettingsService.Beallitasok.Azonosito), "gep_azonosito")
                                                                         content.Add(New Net.Http.StringContent("client"), "kuldo")
                                                                         content.Add(New Net.Http.StringContent("SzuPeRTitK0s123!"), "token")

                                                                         Dim resp = Await http.PostAsync(apiUrl & "upload_screenshot.php", content).ConfigureAwait(True)
                                                                         Dim body = Await resp.Content.ReadAsStringAsync().ConfigureAwait(True)
                                                                         LogStep($"btnClipboardScreenshot: HTTP {(CInt(resp.StatusCode))}")

                                                                         resp.EnsureSuccessStatusCode()

                                                                         Dim json = JObject.Parse(body)
                                                                         Dim ok = String.Equals(json("status")?.ToString(), "ok", StringComparison.OrdinalIgnoreCase)
                                                                         Dim url = json("url")?.ToString()

                                                                         If ok AndAlso Not String.IsNullOrEmpty(url) Then
                                                                             Await HttpService.KuldUzenet(SettingsService.Beallitasok.Azonosito, "[screenshot]:" & url, "client")
                                                                             MessageBox.Show("Sikeres feltöltés.", "Kész", MessageBoxButtons.OK, MessageBoxIcon.Information)
                                                                         Else
                                                                             MessageBox.Show("Hiba a feltöltés válaszában.", "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                                         End If
                                                                     End Using
                                                                 End Using
                                                             End Using

                                                         Catch ex As Net.Http.HttpRequestException
                                                             LogErr("btnClipboardScreenshot.Http", ex)
                                                             MessageBox.Show("Hálózati hiba a feltöltés közben: " & ex.Message, "Hálózati hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                         Catch ex As Exception
                                                             LogErr("btnClipboardScreenshot.General", ex)
                                                             MessageBox.Show("A képet nem sikerült beolvasni vagy elküldeni. " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                         Finally
                                                             btnClipboardScreenshot.Enabled = True
                                                             _clipShotLock.Release()
                                                             LogStep("btnClipboardScreenshot.Click → done")
                                                         End Try
                                                     End Sub


            LogStep("8. Bal oldal / chat + gombsor OK")
        Catch ex As Exception
            LogErr("Chat panel / gombsor", ex)
            Me.Close() : Return
        End Try

        ' --- 9) DPI infó ---
        Try
            Using gDpi = Me.CreateGraphics()
                Dim dpiScale = Math.Round(gDpi.DpiX / 96.0, 2)
                Dim lblDpiInfo As New Label With {
                .Font = New Font("Segoe UI", 9, FontStyle.Italic),
                .ForeColor = Color.DarkRed,
                .AutoSize = True,
                .Location = New Point(Math.Max(0, bottomPanel.Width - 250), 10)
            }
                bottomPanel.Controls.Add(lblDpiInfo)

                If dpiScale > 1.0 Then
                    btnScreenshot.Enabled = False
                    btnScreenshot.BackColor = Color.LightGray
                    btnScreenshot.ForeColor = Color.Gray
                    btnScreenshot.Text = "Teljes képernyőkép (nagyításnál nem működik)"
                    toolTip.SetToolTip(btnScreenshot, "Használja a Vágólap kép gombot.")
                Else
                    btnScreenshot.Enabled = True
                    btnScreenshot.BackColor = SystemColors.Control
                    btnScreenshot.ForeColor = SystemColors.ControlText
                    btnScreenshot.Text = "📸 Teljes képernyőkép"
                    toolTip.SetToolTip(btnScreenshot, "Teljes képernyő kép készítése.")
                End If
            End Using
            LogStep("9. DPI info OK")
        Catch ex As Exception
            LogErr("DPI információ", ex)
        End Try

        ' --- 10) Chat frissítő + prémium ág ---
        Try
            chatFrissito = New Timer() With {.Interval = 15000}
            AddHandler chatFrissito.Tick, AddressOf ChatFrissito_Tick

            If Not PremiumStatus.IsPremium Then
                split.Panel1.Controls.Clear()

                Dim premiumNotice As New Panel With {
                .Dock = DockStyle.Top, .Height = 54,
                .BackColor = Color.FromArgb(255, 239, 191),
                .Padding = New Padding(12, 8, 12, 8)
            }
                premiumNotice.Controls.Add(New Label With {
                .Text = "🔒 Élő chat, képküldés és üzenetküldés csak prémium ügyfeleknek elérhető!",
                .Dock = DockStyle.Fill, .AutoSize = False,
                .Font = New Font("Segoe UI", 11, FontStyle.Bold),
                .ForeColor = Color.DarkOrange, .TextAlign = ContentAlignment.MiddleLeft
            })

                Dim btnPremiumDetails As New Button With {
                .Text = "Prémium szolgáltatás részletei",
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .BackColor = Color.FromArgb(255, 211, 77),
                .ForeColor = Color.Black,
                .Dock = DockStyle.Top, .Height = 36
            }
                AddHandler btnPremiumDetails.Click, Sub()
                                                        Try
                                                            Dim url = UrlGenerator.GenerateSecureUrl(SettingsService.Beallitasok.Azonosito)
                                                            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                                                            Me.Close()
                                                        Catch ex2 As Exception
                                                            LogErr("btnPremiumDetails.Click", ex2)
                                                            MessageBox.Show("Nem sikerült megnyitni a weboldalt: " & ex2.Message)
                                                        End Try
                                                    End Sub

                split.Panel1.Controls.Add(btnPremiumDetails)
                split.Panel1.Controls.Add(premiumNotice)

                If chatFrissito IsNot Nothing Then chatFrissito.Stop()
                LogStep("10. Nem prémium ág OK → chat frissítő STOP")
                GoTo THEME_AND_SHOWN
            End If

            If Not ModNyitvatartas.ChatElerhetoMost() Then
                txtUzenet.Enabled = False
                btnKuldes.Enabled = False
                btnScreenshot.Enabled = False
                btnClipboardScreenshot.Enabled = False

                Dim panelInfo As New Panel With {
                .Dock = DockStyle.Top, .Height = 48,
                .BackColor = Color.FromArgb(255, 239, 191),
                .Padding = New Padding(10)
            }
                Dim dynStatus = ModNyitvatartas.EmberiStatusz()
                Dim lblInfo As New Label With {
                .Text = $"💬 A chat jelenleg nem elérhető. {dynStatus}",
                .Dock = DockStyle.Fill,
                .Font = New Font("Segoe UI", 10, FontStyle.Bold),
                .ForeColor = Color.DarkOrange,
                .TextAlign = ContentAlignment.MiddleLeft
            }
                panelInfo.Controls.Add(lblInfo)
                panelChat.Controls.Add(panelInfo)
                LogStep("10. Prémium, de chat most NEM elérhető")
            Else
                chatFrissito.Start()
                LogStep("10. Prémium → chat frissítő START")
            End If
        Catch ex As Exception
            LogErr("Prémium / chat frissítő ág", ex)
        End Try

THEME_AND_SHOWN:

        ' --- 11) Téma alkalmazása + ApplyTheme + Shown ---
        Try
            ThemeManager.ApplyThemeToAllControls(Me, theme)
            LogStep("11. ApplyThemeToAllControls OK")
        Catch ex As Exception
            LogErr("ThemeManager.ApplyThemeToAllControls", ex)
        End Try

        Try
            ApplyTheme()
            LogStep("11/b. ApplyTheme() OK")
        Catch ex As Exception
            LogErr("ApplyTheme()", ex)
        End Try

        Try
            AddHandler Me.Shown, AddressOf FormKapcsolatChat_ShownAsync
            LogStep("11/c. Me.Shown handler bekötve")
        Catch ex As Exception
            LogErr("Shown handler bind", ex)
        End Try

    End Sub

    ' Vízszintes elválasztó csík
    Private Function MakeSeparatorLine(lineColor As Color) As Control
        Return New Label With {
        .AutoSize = False,
        .Height = 2,
        .Dock = DockStyle.Top,
        .Margin = New Padding(0, 10, 0, 10),
        .BackColor = lineColor
    }
    End Function

    ' Függőleges térköz (üres sor)
    Private Function MakeSpacer(height As Integer) As Control
        Return New Panel With {
        .AutoSize = False,
        .Height = height,
        .Dock = DockStyle.Top,
        .Margin = New Padding(0)
    }
    End Function

    ' Egysoros lépés-log időbélyeggel és thread-id-val
    Private Sub LogStep(msg As String)
        Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [T{Threading.Thread.CurrentThread.ManagedThreadId}] {msg}")
    End Sub

    ' Részletes hibalog, InnerException+stacktrace-szel
    Private Sub LogErr(context As String, ex As Exception)
        Dim full = If(ex IsNot Nothing, ex.ToString(), "(null exception)")
        Debug.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [T{Threading.Thread.CurrentThread.ManagedThreadId}] ERROR in {context}:{Environment.NewLine}{full}")
    End Sub


    Private Async Sub FormKapcsolatChat_ShownAsync(sender As Object, e As EventArgs) Handles Me.Shown
        ' 1) Screenshot gombok állapota (DPI alapján)
        ApplyScreenshotButtonPolicy()

        ' (opcionális) kezdéskor tiltsd le röviden a küldést, amíg a GUID meg nem jön
        btnKuldes.Enabled = False
        btnScreenshot.Enabled = btnScreenshot.Enabled AndAlso PremiumStatus.IsPremium AndAlso ModNyitvatartas.ChatElerhetoMost()
        btnClipboardScreenshot.Enabled = PremiumStatus.IsPremium AndAlso ModNyitvatartas.ChatElerhetoMost()

        Try
            ' 2) SOHA ne használd a sync wrappert itt; menj végig async-en
            guid = Await GetClientIdAsync().ConfigureAwait(True)

            Await HttpService.JelolUzeneteketMegtekintettkentAsync(guid).ConfigureAwait(True)
            Await FrissitUzeneteket().ConfigureAwait(True)

            ' (opcionális) ha elérhető a chat, indulhat az auto-refresh
            If PremiumStatus.IsPremium AndAlso ModNyitvatartas.ChatElerhetoMost() AndAlso chatFrissito IsNot Nothing Then
                chatFrissito.Start()
                btnKuldes.Enabled = True
                btnClipboardScreenshot.Enabled = True
                ' Teljes képernyőkép gomb csak ha a DPI engedi (ApplyScreenshotButtonPolicy már beállította)
            End If

        Catch ex As Exception
            MessageBox.Show("Hiba a chat betöltésekor: " & ex.Message, "Betöltési hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub


    ' --- Segédek a jobb panel szélességéhez ---
    Private Sub FormKapcsolatChat_Resize(sender As Object, e As EventArgs)
        UpdateSplitter()
    End Sub
    Private Async Sub ChatFrissito_Tick(sender As Object, e As EventArgs)
        Await FrissitUzeneteket()
    End Sub


    Private Sub UpdateSplitter()
        If split Is Nothing Then Exit Sub

        Dim w = split.ClientSize.Width
        Dim minRight = CInt(RightPanelBaseWidth * dpiScale)
        If w <= 0 OrElse w <= minRight + split.SplitterWidth Then Exit Sub

        split.Panel2MinSize = minRight

        Dim target = w - minRight
        target = Math.Max(target, split.Panel1MinSize)
        target = Math.Min(target, w - split.Panel2MinSize)

        If target >= 0 AndAlso split.SplitterDistance <> target Then
            split.SplitterDistance = target
        End If
    End Sub


    ' ... (fő Form osztályban)

    Private Sub BuildNyitPanel(theme As ThemeManager.ThemeColors)
        ' Ha már egyszer létrehoztad, ne duplikáld:
        If nyitPanel IsNot Nothing AndAlso Not nyitPanel.IsDisposed Then
            nyitPanel.Parent = infoPanel
            nyitPanel.BringToFront()
            Return
        End If

        nyitPanel = New Panel With {
        .Dock = DockStyle.Top,
        .Height = 180,
        .Padding = New Padding(10),
        .BackColor = theme.PanelBackColor
    }

        lblNyitTitle = New Label With {
        .AutoSize = True,
        .Text = "🕒 A chat Nyitvatartása:",
        .Font = New Font("Segoe UI", 11, FontStyle.Bold),
        .ForeColor = theme.ForeColor,
        .Location = New Point(10, 10)
    }
        nyitPanel.Controls.Add(lblNyitTitle)

        lblHPSor = New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 10),
        .ForeColor = theme.ForeColor, .Location = New Point(10, lblNyitTitle.Bottom + 6)}
        nyitPanel.Controls.Add(lblHPSor)

        lblSzoSor = New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 10),
        .ForeColor = theme.ForeColor, .Location = New Point(10, lblHPSor.Bottom + 2)}
        nyitPanel.Controls.Add(lblSzoSor)

        lblVasSor = New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 10),
        .ForeColor = theme.ForeColor, .Location = New Point(10, lblSzoSor.Bottom + 2)}
        nyitPanel.Controls.Add(lblVasSor)

        lblNyitStatus = New Label With {
        .AutoSize = True,
        .Font = New Font("Segoe UI", 10, FontStyle.Bold),
        .Location = New Point(10, lblVasSor.Bottom + 8)
    }
        nyitPanel.Controls.Add(lblNyitStatus)

        ' a kártyát az infoPanel elejére tesszük
        infoPanel.Controls.Add(nyitPanel)
        nyitPanel.BringToFront()
    End Sub

    Private Sub UpdateNyitPanelTexts(theme As ThemeManager.ThemeColors)
        ' H–P / Szo / Vas sávok szövegei a szerverről
        ' A ModNyitvatartas már betölt (EnsureLoaded a saját oldalán),
        ' itt csak a "vegyes" vagy konkrét intervallum kerül kiírásra.
        Dim hp = GetSav(1, 5)
        Dim szo = GetSav(6, 6)
        Dim vas = GetSav(7, 7)

        lblHPSor.Text = $"H–P: {hp}"
        lblSzoSor.Text = $"Szo: {szo}"
        lblVasSor.Text = $"Vas: {vas}"

        ' Státusz + következő váltás (teljesen dinamikus)
        Dim elerheto As Boolean = ModNyitvatartas.ChatElerhetoMost()
        Dim kov = ModNyitvatartas.KovetkezoValtas()
        Dim statusText As String

        If elerheto Then
            statusText = "Most: ELÉRHETŐ ✅"
            If kov.ido.HasValue AndAlso kov.tipus = "zárás" Then
                statusText &= $"  (zárás: {kov.ido.Value:HH:mm})"
            End If
            lblNyitStatus.ForeColor = Color.FromArgb(60, 179, 113) ' SeaGreen-hez közeli, sötét módban is jól látszik
        Else
            statusText = "Most: NEM elérhető ⛔"
            If kov.ido.HasValue AndAlso kov.tipus = "nyitás" Then
                Dim labelNap = NapLabel(DateTime.Now.Date, kov.ido.Value.Date)
                statusText &= $"  (köv. nyitás: {labelNap} {kov.ido.Value:HH:mm})"
            End If
            lblNyitStatus.ForeColor = Color.IndianRed
        End If

        lblNyitStatus.Text = statusText

        ' Színek a témához igazítva
        nyitPanel.BackColor = theme.PanelBackColor
        lblNyitTitle.ForeColor = theme.ForeColor
        lblHPSor.ForeColor = theme.ForeColor
        lblSzoSor.ForeColor = theme.ForeColor
        lblVasSor.ForeColor = theme.ForeColor
    End Sub

    ' Segéd: sáv szöveg H–P / Szo / Vas (vegyes kezelve)
    Private Function GetSav(dowFrom As Integer, dowTo As Integer) As String
        ' Ez a logika egyezik a modulban lévővel, csak olvasásra:
        Dim sb As New List(Of String)
        Dim rules = ModNyitvatartas.LastRules
        If rules Is Nothing OrElse rules.Count = 0 Then Return "zárva"

        For d = dowFrom To dowTo
            Dim r = ModNyitvatartas.LastRules.Cast(Of Object)().
                FirstOrDefault(Function(x) CInt(x.GetType().GetProperty("dow").GetValue(x)) = d)
            If r Is Nothing Then
                sb.Add("zárva")
            Else
                Dim aktiv = CBool(r.GetType().GetProperty("aktiv").GetValue(r))
                Dim nyit = CStr(r.GetType().GetProperty("nyit").GetValue(r))
                Dim zar = CStr(r.GetType().GetProperty("zar").GetValue(r))
                If Not aktiv OrElse String.IsNullOrWhiteSpace(nyit) OrElse String.IsNullOrWhiteSpace(zar) Then
                    sb.Add("zárva")
                Else
                    sb.Add($"{nyit}-{zar}")
                End If
            End If
        Next

        Dim distinct = sb.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If distinct.Count = 1 Then Return distinct(0)
        Return "vegyes"
    End Function

    ' Ugyanaz a logika, mint a modulban – csak megjelenítéshez:
    Private Function NapLabel(ma As DateTime, cel As DateTime) As String
        If cel = ma Then Return "ma"
        If cel = ma.AddDays(1) Then Return "holnap"
        Return cel.ToString("yyyy.MM.dd")
    End Function


    Public Function CreateRoundedPanel(width As Integer, height As Integer, radius As Integer, backColor As Color) As Panel
        Dim panel As New Panel With {
        .Width = width,
        .Height = height,
        .BackColor = backColor
    }

        Dim path As New GraphicsPath()
        path.AddArc(0, 0, radius, radius, 180, 90)
        path.AddArc(width - radius, 0, radius, radius, 270, 90)
        path.AddArc(width - radius, height - radius, radius, radius, 0, 90)
        path.AddArc(0, height - radius, radius, radius, 90, 90)
        path.CloseAllFigures()

        panel.Region = New Region(path)
        Return panel
    End Function
    Public Sub MakeButtonRound(btn As Button, radius As Integer)
        Dim rect As New Rectangle(0, 0, btn.Width, btn.Height)
        Dim path As New Drawing2D.GraphicsPath()
        path.AddArc(rect.Left, rect.Top, radius, radius, 180, 90)
        path.AddArc(rect.Right - radius, rect.Top, radius, radius, 270, 90)
        path.AddArc(rect.Right - radius, rect.Bottom - radius, radius, radius, 0, 90)
        path.AddArc(rect.Left, rect.Bottom - radius, radius, radius, 90, 90)
        path.CloseAllFigures()
        btn.Region = New Region(path)
    End Sub

    Public Sub ApplyTheme()
        Dim theme = ThemeManager.GetCurrentTheme()
        ThemeManager.ApplyThemeToAllControls(Me, theme)
        Me.Invalidate()
        Me.Refresh()
        ' Chat-panel, modern háttér, enyhén eltérő a főháttértől

        panelChat.BackColor = theme.PanelBackColor

        ' Info-panel világosabb, kártyaszerű (árnyék: ha kell, OwnerDraw panelt is lehet)
        infoPanel.BackColor = theme.PanelBackColor
        infoPanel.ForeColor = theme.ForeColor

        ' Alsó panel (gombsor)

        bottomPanel.BackColor = theme.PanelBackColor

        ' Gombok
        For Each ctrl In bottomPanel.Controls
            If TypeOf ctrl Is Button Then
                Dim btn = CType(ctrl, Button)
                btn.BackColor = theme.ButtonBackColor      ' <-- UGYANAZ, mint a diagnosztika ablakban!
                btn.ForeColor = theme.ForeColor
                btn.Font = New Font("Segoe UI", 11, FontStyle.Bold)
                btn.FlatStyle = FlatStyle.Flat
                btn.FlatAppearance.BorderSize = 2          ' Szebb, vastagabb keret
                btn.FlatAppearance.BorderColor = Color.White
                btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(theme.ButtonBackColor, 0.85F)
                btn.Height = 36
                SetRoundedRegion(btn, 9)                   ' Lekerekítés (ha van ilyen függvényed)
                AddHandler btn.Resize, Sub() SetRoundedRegion(btn, 9)
            End If
        Next


        ' LinkLabel-ek
        For Each ctrl In infoPanel.Controls
            If TypeOf ctrl Is LinkLabel Then
                Dim ll = CType(ctrl, LinkLabel)
                ll.LinkColor = theme.AccentColor
                ll.ActiveLinkColor = ControlPaint.Light(theme.AccentColor)
                ll.VisitedLinkColor = theme.AccentColor
                ll.ForeColor = theme.AccentColor
                ll.Font = New Font("Segoe UI", 10, FontStyle.Underline)
            End If
        Next
        ' ApplyTheme végén:
        UpdateNyitPanelTexts(theme)
    End Sub
    Private Sub FormKapcsolatChat_FormClosed(sender As Object, e As FormClosedEventArgs) Handles Me.FormClosed
        Try
            RemoveHandler ModNyitvatartas.NyitvatartasValtozott, AddressOf NyitvatartasValtozott_Handler
        Catch
        End Try
        If nyitStatusTimer IsNot Nothing Then
            Try
                RemoveHandler nyitStatusTimer.Tick, AddressOf NyitStatusTimer_Tick
            Catch
            End Try
            nyitStatusTimer.Stop()
            nyitStatusTimer.Dispose()
            nyitStatusTimer = Nothing
        End If
    End Sub

    Private Sub NyitStatusTimer_Tick(sender As Object, e As EventArgs)
        UpdateNyitPanelTexts(ThemeManager.GetCurrentTheme())
    End Sub

    Private Sub NyitvatartasValtozott_Handler()
        UpdateNyitPanelTexts(ThemeManager.GetCurrentTheme())
    End Sub


    ' --- CHAT-BUBORÉK MINTA, külön függvényben! ---
    Private Function UjChatBubble(u As Uzenet, theme As ThemeManager.ThemeColors) As Control
        Dim isAdmin = (u.kuldo?.ToLower() = "admin")

        Dim bubble As New Panel With {
    .AutoSize = True,
    .MinimumSize = New Size(180, 44),
    .MaximumSize = New Size(panelChat.Width - 110, 0),
    .Padding = New Padding(12, 8, 12, 8),
    .Margin = New Padding(15, 10, 20, 5),
    .BackColor = If(isAdmin, theme.ChatBubbleAdminBackColor, theme.ChatBubbleUserBackColor)
}

        Dim lblText As New Label With {
    .AutoSize = True,
    .Font = New Font("Segoe UI", 11, FontStyle.Regular),
    .ForeColor = If(isAdmin, theme.ChatBubbleAdminTextColor, theme.ChatBubbleUserTextColor),
    .MaximumSize = New Size(panelChat.Width - 160, 0),
    .Text = If(u.uzenet?.StartsWith("[screenshot]:"), "📷 [képernyőkép csatolva]", u.uzenet)
}

        bubble.Controls.Add(lblText)

        ' Alul: ikon + dátum egy sorban
        Dim bottomRow As New FlowLayoutPanel With {
        .FlowDirection = FlowDirection.LeftToRight,
        .AutoSize = True,
        .WrapContents = False,
        .Margin = New Padding(0, 5, 0, 0),
        .Padding = New Padding(0),
        .BackColor = Color.Transparent,
        .Dock = DockStyle.Bottom
    }
        Dim lblIcon As New Label With {
        .Text = If(isAdmin, "🙇", "🙋‍♂️"),
        .Font = New Font("Segoe UI", 13),
        .AutoSize = True,
        .ForeColor = If(isAdmin, theme.ForeColor, Color.White),
        .Margin = New Padding(0, 0, 6, 0)
    }
        Dim lblDate As New Label With {
        .Text = $"🕒 {u.datum}",
        .Font = New Font("Segoe UI", 9, FontStyle.Italic),
        .AutoSize = True,
        .ForeColor = If(theme.BackColor.GetBrightness() < 0.5, Color.LightGray, Color.FromArgb(90, 90, 90)),
        .Margin = New Padding(0)
    }
        bottomRow.Controls.Add(lblIcon)
        bottomRow.Controls.Add(lblDate)
        bubble.Controls.Add(bottomRow)

        ' Lekerekítés
        SetRoundedRegion(bubble, 11)
        AddHandler bubble.Resize, Sub() SetRoundedRegion(bubble, 11)

        ' Panel hozzáadása után igazítás
        panelChat.Controls.Add(bubble)
        If isAdmin Then
            bubble.Left = 12
            bubble.Anchor = AnchorStyles.Left
        Else
            bubble.Left = panelChat.Width - bubble.Width - 28
            bubble.Anchor = AnchorStyles.Right
        End If

        AddHandler panelChat.Resize, Sub()
                                         For Each ctrl As Control In panelChat.Controls
                                             If TypeOf ctrl Is Panel AndAlso Not ctrl.Anchor.HasFlag(AnchorStyles.Left) Then
                                                 ctrl.Left = panelChat.Width - ctrl.Width - 28
                                             End If
                                         Next
                                     End Sub


        Return bubble
    End Function








    Private Sub ÁllítsdBeSplitterDistance()
        Const JobbOldaliPanelSzelesseg As Integer = 280 ' ← vagy amit szeretnél!
        Dim minSplitter = split.Panel1MinSize
        Dim maxSplitter = Me.Width - split.Panel2MinSize
        Dim wantedSplitter = Me.Width - JobbOldaliPanelSzelesseg

        If wantedSplitter < minSplitter Then wantedSplitter = minSplitter
        If wantedSplitter > maxSplitter Then wantedSplitter = maxSplitter

        split.SplitterDistance = wantedSplitter
    End Sub

    ' Mondjuk legyen 10px margin, 8px távolság a vezérlők között!
    Private Sub IgazitsdGombsor()
        Dim margin = 10
        Dim spacing = 8
        btnKuldes.Width = 95
        btnScreenshot.Width = 130
        btnClipboardScreenshot.Width = 110

        Dim totalGombSzelesseg = btnKuldes.Width + btnScreenshot.Width + btnClipboardScreenshot.Width + spacing * 3
        txtUzenet.Width = Math.Max(50, bottomPanel.Width - totalGombSzelesseg - margin * 2)
        txtUzenet.Location = New Point(margin, 6)
        btnKuldes.Location = New Point(txtUzenet.Right + spacing, 6)
        btnScreenshot.Location = New Point(btnKuldes.Right + spacing, 6)
        btnClipboardScreenshot.Location = New Point(btnScreenshot.Right + spacing, 6)

    End Sub


    Private Sub bottomPanel_Resize(sender As Object, e As EventArgs)
        txtUzenet.Width = bottomPanel.Width - btnKuldes.Width - btnScreenshot.Width - btnClipboardScreenshot.Width - 40
        btnKuldes.Left = txtUzenet.Right + 8
        btnScreenshot.Left = btnKuldes.Right + 8
        btnClipboardScreenshot.Left = btnScreenshot.Right + 8
    End Sub
    ' Az osztályodban (pl. FormChat vagy bármilyen Form neve), de a Sub New után, ugyanazon belül:
    ' FormKapcsolatChat-ban, csak az ablak megjelenésekor jelöld olvasottnak!

    ' A frissítés már csak lekéri és kirajzolja az üzeneteket:
    Private Async Function FrissitUzeneteket() As Task
        Dim theme = ThemeManager.GetCurrentTheme()
        Dim uzenetek = Await HttpService.LekerdezUzenetek(guid)
        panelChat.Controls.Clear()
        For Each u In uzenetek
            Dim bubble = UjChatBubble(u, theme)
            panelChat.Controls.Add(bubble)
        Next
        If panelChat.Controls.Count > 0 Then
            panelChat.ScrollControlIntoView(panelChat.Controls(panelChat.Controls.Count - 1))
        End If
        panelChat.PerformLayout()
    End Function






    ' A felhasználó kattint, ha a gomb "szürke" (csak figyelmeztető üzenet)
    Private Sub btnClipboardScreenshot_DisabledClick(sender As Object, e As EventArgs)
        MessageBox.Show("A Windows nagyítás (például 150% vagy 200%) mellett a vágólap képfeltöltés nem pontos. Használja a 'Teljes képernyőkép' gombot!", "Figyelem", MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub
    ' A fő formodon belül (FormKapcsolatChat):

    Private Async Function KulddScreenshotot() As Task
        ' Minimalizáld a saját ablakot:
        Me.WindowState = FormWindowState.Minimized

        ' Megjelenik a kis úszó gomb a jobb alsó sarokban:
        Dim triggerForm As New frmScreenshotTrigger()
        triggerForm.Location = New Point(Screen.PrimaryScreen.WorkingArea.Right - triggerForm.Width - 16,
                                 Screen.PrimaryScreen.WorkingArea.Bottom - triggerForm.Height - 16)
        Dim wasShot As Boolean = False

        AddHandler triggerForm.TriggerScreenshot, Sub(sender, e)
                                                      wasShot = True
                                                      triggerForm.Close()
                                                  End Sub

        triggerForm.ShowDialog()
        If Not wasShot Then
            Me.WindowState = FormWindowState.Normal
            Return
        End If

        ' Biztosan bezáródjon a trigger form:
        Await Task.Delay(200)

        ' Képernyőkép készítése:
        Dim bounds As Rectangle = Screen.PrimaryScreen.Bounds
        Dim bmp As New Bitmap(bounds.Width, bounds.Height)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size)
        End Using

        Me.WindowState = FormWindowState.Normal

        Using previewForm As New Form With {.Text = "Előnézet", .Width = 900, .Height = 600, .StartPosition = FormStartPosition.CenterScreen}

            ' --- DPI lekérdezés ---
            Dim g = Me.CreateGraphics()
            Dim scale As Double = g.DpiX / 96.0
            g.Dispose()

            Dim offset As Integer = CInt(16 * scale)

            triggerForm.Location = New Point(
    Screen.PrimaryScreen.WorkingArea.Right - triggerForm.Width - offset,
    Screen.PrimaryScreen.WorkingArea.Bottom - triggerForm.Height - offset
)

            ' Panel a gomboknak
            Dim buttonPanel As New Panel With {
            .Dock = DockStyle.Bottom,
            .Height = CInt(60 * scale),
            .Padding = New Padding(CInt(20 * scale), CInt(10 * scale), CInt(20 * scale), CInt(10 * scale)),
            .BackColor = Color.Transparent
        }

            ' PictureBox, ami a maradék helyet tölti ki
            Dim pb As New PictureBox With {
            .Image = bmp,
            .Dock = DockStyle.Fill,
            .SizeMode = PictureBoxSizeMode.Zoom
        }

            ' Gombok
            Dim btnOk As New Button With {
            .Text = "Feltöltés",
            .Width = CInt(120 * scale),
            .Height = CInt(40 * scale),
            .Font = New Font("Segoe UI", CInt(11 * scale), FontStyle.Bold),
            .BackColor = Color.FromArgb(0, 122, 204),
            .ForeColor = Color.White,
            .Anchor = AnchorStyles.Bottom Or AnchorStyles.Right
        }

            Dim btnCancel As New Button With {
            .Text = "Mégsem",
            .Width = CInt(120 * scale),
            .Height = CInt(40 * scale),
            .Font = New Font("Segoe UI", CInt(11 * scale), FontStyle.Bold),
            .Anchor = AnchorStyles.Bottom Or AnchorStyles.Right
        }

            ' Első pozícióbeállítás a gomboknak:
            btnCancel.Location = New Point(buttonPanel.ClientSize.Width - btnCancel.Width * 2 - CInt(12 * scale), buttonPanel.ClientSize.Height - btnCancel.Height - CInt(10 * scale))
            btnOk.Location = New Point(buttonPanel.ClientSize.Width - btnOk.Width - CInt(20 * scale), buttonPanel.ClientSize.Height - btnOk.Height - CInt(10 * scale))

            ' Méretváltozás kezelése, hogy a gombok mindig a jobb alsó sarokban legyenek:
            AddHandler buttonPanel.Resize, Sub()
                                               btnCancel.Location = New Point(buttonPanel.ClientSize.Width - btnCancel.Width * 2 - CInt(12 * scale), buttonPanel.ClientSize.Height - btnCancel.Height - CInt(10 * scale))
                                               btnOk.Location = New Point(buttonPanel.ClientSize.Width - btnOk.Width - CInt(20 * scale), buttonPanel.ClientSize.Height - btnOk.Height - CInt(10 * scale))
                                           End Sub

            Dim feltoltes As Boolean = False
            AddHandler btnOk.Click, Sub()
                                        feltoltes = True
                                        previewForm.Close()
                                    End Sub
            AddHandler btnCancel.Click, Sub()
                                            previewForm.Close()
                                        End Sub

            buttonPanel.Controls.Add(btnOk)
            buttonPanel.Controls.Add(btnCancel)

            previewForm.Controls.Add(pb)
            previewForm.Controls.Add(buttonPanel)

            previewForm.ShowDialog()

            If Not feltoltes Then
                bmp.Dispose()
                Return
            End If
        End Using

        ' Feltöltés:
        Dim guid As Guid = Guid.NewGuid()
        Dim tempPath = Path.Combine(Path.GetTempPath(), "screenshot_" & guid.ToString("N") & ".png")

        bmp.Save(tempPath, Imaging.ImageFormat.Png)
        bmp.Dispose()

        Using http As New Net.Http.HttpClient()
            Using fileStream = File.OpenRead(tempPath)
                Dim content = New Net.Http.MultipartFormDataContent()
                content.Add(New Net.Http.StreamContent(fileStream), "file", Path.GetFileName(tempPath))
                content.Add(New Net.Http.StringContent(SettingsService.Beallitasok.Azonosito), "gep_azonosito")
                content.Add(New Net.Http.StringContent("client"), "kuldo")
                content.Add(New Net.Http.StringContent("SzuPeRTitK0s123!"), "token")
                Dim response = Await http.PostAsync(apiUrl & "upload_screenshot.php", content)
                Dim responseBody = Await response.Content.ReadAsStringAsync()
                Try
                    Dim json = JObject.Parse(responseBody)
                    If (json.ContainsKey("status") AndAlso json("status").ToString().ToLower() = "ok") Then
                        If json.ContainsKey("url") Then
                            Dim screenshotUrl As String = json("url").ToString()
                            Await HttpService.KuldUzenet(SettingsService.Beallitasok.Azonosito, "[screenshot]:" & screenshotUrl, "client")
                        End If
                        MessageBox.Show("SIKERES feltöltés")
                    Else
                        MessageBox.Show("HIBÁS feltöltés, ELSE ág")
                    End If
                Catch ex As Exception
                    MessageBox.Show("CATCH ág, kivétel történt! " & ex.Message)
                End Try
            End Using
        End Using
        Try
            If File.Exists(tempPath) Then File.Delete(tempPath)
        Catch ex As Exception
            MessageBox.Show("Nem sikerült törölni a képfájlt: " & ex.Message)
        End Try
    End Function






    Private Async Sub TxtUzenet_KeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Enter AndAlso Not e.Shift Then
            e.SuppressKeyPress = True
            Await btnKuldes_Click()

        End If
    End Sub

    ' Üzenet küldése










    Private Async Function btnKuldes_Click() As Task
        ' Nyitvatartás ellenőrzése még egyszer
        If Not ModNyitvatartas.ChatElerhetoMost() Then
            Dim dynStatus = ModNyitvatartas.EmberiStatusz()
            MessageBox.Show($"A chat jelenleg nem elérhető. {dynStatus}", "Chat nem aktív", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Me.Close()
            Return
        End If
        Dim szoveg = txtUzenet.Text.Trim()
        If szoveg.Length = 0 Then Return

        btnKuldes.Enabled = False
        txtUzenet.Enabled = False

        Dim siker = Await HttpService.KuldUzenet(guid, szoveg, "client")
        If Not siker Then
            HangjelzesManager.JatszdLeHangjelzest(True)
            MessageBox.Show("Nem sikerült elküldeni az üzenetet. Ellenőrizze az internetkapcsolatot.", "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Else
            HangjelzesManager.JatszdLeHangjelzest(False)
        End If

        txtUzenet.Clear()
        Await Task.Delay(200)

        btnKuldes.Enabled = True
        txtUzenet.Enabled = True
        txtUzenet.Multiline = True
        txtUzenet.AcceptsReturn = True
        Await FrissitUzeneteket()
    End Function
    Private Sub ApplyScreenshotButtonPolicy()
        Dim scale As Double
        Using g = Me.CreateGraphics()
            scale = Math.Round(g.DpiX / 96.0, 2)
        End Using

        If scale > 1.0 Then
            btnScreenshot.Enabled = False
            btnScreenshot.Text = "Teljes képernyőkép (nem elérhető nagyításnál)"
            toolTip.SetToolTip(btnScreenshot, "Használd inkább a 'Vágólap kép' gombot.")
            btnClipboardScreenshot.Enabled = True
        Else
            btnScreenshot.Enabled = True
            btnScreenshot.Text = "📸 Teljes képernyőkép"
            btnClipboardScreenshot.Enabled = True
        End If
    End Sub

    Private Function GetClipboardBitmapSTA(Optional ByRef formatList As String = Nothing) As Bitmap
        Dim result As Bitmap = Nothing
        Dim formats As String = ""

        Dim t As New Threading.Thread(
        Sub()
            Try
                ' OLE/STA init biztos
                Dim state = Application.OleRequired()

                Dim data = Clipboard.GetDataObject()
                If data IsNot Nothing Then
                    formats = String.Join(", ", data.GetFormats())
                Else
                    formats = "(nincs IDataObject)"
                End If

                ' 1) Natív kép
                If Clipboard.ContainsImage() Then
                    Dim img = Clipboard.GetImage()
                    If img IsNot Nothing Then
                        result = New Bitmap(img)
                        Exit Sub
                    End If
                End If

                ' 2) PNG
                If data IsNot Nothing AndAlso data.GetDataPresent("PNG") Then
                    Dim pngBytes = TryCast(data.GetData("PNG"), Byte())
                    If pngBytes IsNot Nothing Then
                        Using ms As New MemoryStream(pngBytes)
                            result = New Bitmap(Image.FromStream(ms))
                            Exit Sub
                        End Using
                    End If
                    Dim s = TryCast(data.GetData("PNG"), Stream)
                    If s IsNot Nothing Then
                        Using ms As New MemoryStream()
                            s.CopyTo(ms) : ms.Position = 0
                            result = New Bitmap(Image.FromStream(ms))
                            Exit Sub
                        End Using
                    End If
                End If

                ' 3) DIB
                If data IsNot Nothing AndAlso data.GetDataPresent(DataFormats.Dib) Then
                    Dim dibStream = TryCast(data.GetData(DataFormats.Dib), Stream)
                    If dibStream IsNot Nothing Then
                        Dim bmp = DibToBitmap(dibStream)
                        If bmp IsNot Nothing Then
                            result = bmp
                            Exit Sub
                        End If
                    End If
                End If

                ' 4) Fájl-drop
                If data IsNot Nothing AndAlso data.GetDataPresent(DataFormats.FileDrop) Then
                    Dim files = TryCast(data.GetData(DataFormats.FileDrop), String())
                    If files IsNot Nothing AndAlso files.Length > 0 Then
                        Dim firstImg As String = Nothing
                        For Each p In files
                            If p IsNot Nothing AndAlso (
                                p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) OrElse
                                p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) OrElse
                                p.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) OrElse
                                p.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) OrElse
                                p.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)
                            ) Then
                                firstImg = p : Exit For
                            End If
                        Next
                        If Not String.IsNullOrEmpty(firstImg) AndAlso File.Exists(firstImg) Then
                            result = New Bitmap(firstImg)
                            Exit Sub
                        End If
                    End If
                End If

                ' 5) HTML data:URL (ritka)
                If data IsNot Nothing AndAlso data.GetDataPresent(DataFormats.Html) Then
                    Dim html = TryCast(data.GetData(DataFormats.Html), String)
                    If Not String.IsNullOrEmpty(html) Then
                        Dim i = html.IndexOf("data:image/", StringComparison.OrdinalIgnoreCase)
                        If i >= 0 Then
                            Dim comma = html.IndexOf(",", i)
                            If comma > i Then
                                Dim b64 = html.Substring(comma + 1)
                                Dim bytes = Convert.FromBase64String(b64)
                                Using ms As New MemoryStream(bytes)
                                    result = New Bitmap(Image.FromStream(ms))
                                    Exit Sub
                                End Using
                            End If
                        End If
                    End If
                End If

            Catch ex As Exception
                Debug.WriteLine("[Clipboard STA] " & ex.ToString())
            End Try
        End Sub)

        t.SetApartmentState(Threading.ApartmentState.STA)
        t.IsBackground = True
        t.Start()
        t.Join(1500) ' max 1.5 s várakozás

        formatList = formats
        Return result
    End Function

    Private Function DibToBitmap(dibStream As Stream) As Bitmap
        ' A DIB első 40 bájtja a BITMAPINFOHEADER
        Using br As New BinaryReader(dibStream, Encoding.Default, leaveOpen:=True)
            Dim pos0 = dibStream.Position
            ' Olvassunk header-t:
            Dim headerSize = br.ReadInt32()
            If headerSize < 40 Then Return Nothing
            Dim width = br.ReadInt32()
            Dim height = br.ReadInt32()
            Dim planes = br.ReadInt16()
            Dim bitCount = br.ReadInt16()
            Dim compression = br.ReadInt32()
            Dim imageSize = br.ReadInt32()
            ' vissza elejére
            dibStream.Position = pos0

            ' Készítsünk egy BMP fejléces byte-tömböt (BMP = "BM" + file header + DIB)
            Using ms As New MemoryStream()
                Using bw As New BinaryWriter(ms, Encoding.Default, leaveOpen:=True)
                    ' BMP file header
                    bw.Write(CByte(&H42)) ' B
                    bw.Write(CByte(&H4D)) ' M
                    Dim fileSizePos = ms.Position
                    bw.Write(0UI) ' file size (később kitöltjük)
                    bw.Write(0UI) ' reserved
                    Dim pixelDataOffsetPos = ms.Position
                    bw.Write(0UI) ' pixel data offset (később)
                    ' DIB (ahogy van)
                    Dim dibBytes(CInt(dibStream.Length - dibStream.Position) - 1) As Byte
                    dibStream.Read(dibBytes, 0, dibBytes.Length)
                    bw.Write(dibBytes)

                    ' pixel adat offset = 14 (BMP header) + headerSize + paletta (itt nincs)
                    Dim pixelOffset = 14 + headerSize
                    ' file méret:
                    Dim fileSize = 14 + dibBytes.Length

                    ms.Position = fileSizePos : bw.Write(CUInt(fileSize))
                    ms.Position = pixelDataOffsetPos : bw.Write(CUInt(pixelOffset))
                    ms.Position = 0

                    Return New Bitmap(Image.FromStream(ms))
                End Using
            End Using
        End Using
    End Function


End Class
