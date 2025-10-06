Imports System.IO
Imports System.Net.Http
Imports System.Text
Imports System.Windows.Forms
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports NapTeamClient.Models
Imports NapTeamClient.NapTeamClient.Models
Public Class FormChat
    Inherits Form

    Private txtInput As TextBox
    Private btnKuldes As Button
    Private txtValasz As RichTextBox
    Private inputPanel As Panel
    Private bg As PictureBox
    Private PictureBoxRobot As PictureBox
    Private modePanel As Panel
    Private radioOnline As RadioButton
    Private radioOffline As RadioButton
    Private checkRemember As CheckBox
    Private currentModeOnline As Boolean = False
    Private lblStatusz As Label
    Private btnInfo As Button
    Private offlineSzovegTomb As List(Of Dictionary(Of String, String)) = New List(Of Dictionary(Of String, String))()
    Private siteSzovegTomb As New List(Of String)()
    Private lblValaszForras As Label

    Public Sub New()
        InitializeComponent()
        Me.Text = "Kérdezz tőlünk – NAP-TEAM AI"
        Me.Size = New Size(600, 550)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.FormBorderStyle = FormBorderStyle.FixedSingle
        Me.MaximizeBox = False
        Me.DoubleBuffered = True




        ' Háttérkép
        bg = New PictureBox()
        bg.Dock = DockStyle.Fill
        bg.Image = LoadEmbeddedImage("NapTeamClient.gradient_background.png")
        bg.SizeMode = PictureBoxSizeMode.StretchImage
        Me.Controls.Add(bg)

        ' Tájékoztató panel (kisebb)
        modePanel = New Panel()
        modePanel.Dock = DockStyle.Top
        modePanel.Height = 50
        modePanel.Padding = New Padding(10)
        modePanel.BackColor = Color.LightYellow

        radioOnline = New RadioButton() With {.Text = "Online válaszok", .Left = 10, .Top = 5, .AutoSize = True, .Checked = True} ' alapból online!
        radioOffline = New RadioButton() With {.Text = "Offline válaszok", .Left = 150, .Top = 5, .AutoSize = True}
        checkRemember = New CheckBox() With {.Text = "Jegyezd meg", .Left = 300, .Top = 5, .AutoSize = True}
        btnInfo = New Button() With {.Text = "ℹ️", .Font = New Font("Segoe UI", 9, FontStyle.Bold), .Width = 30, .Height = 25, .Left = 450, .Top = 3}
        AddHandler btnInfo.Click, AddressOf InfoClick

        lblStatusz = New Label() With {
        .Text = "Aktuális mód: 🌐 Online",
        .Font = New Font("Segoe UI", 9, FontStyle.Italic),
        .Left = 10,
        .Top = 25,
        .Width = 500
    }

        modePanel.Controls.Add(radioOnline)
        modePanel.Controls.Add(radioOffline)
        modePanel.Controls.Add(checkRemember)
        modePanel.Controls.Add(btnInfo)
        modePanel.Controls.Add(lblStatusz)

        ' Robot kép
        PictureBoxRobot = New PictureBox() With {
        .Image = LoadEmbeddedImage("NapTeamClient.friendly_robot.png"),
        .Size = New Size(100, 100),
        .SizeMode = PictureBoxSizeMode.Zoom,
        .BackColor = Color.Transparent,
        .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
        .Location = New Point(Me.ClientSize.Width - 120, 60)
    }

        ' Kimeneti szövegmező (chat ablak)
        txtValasz = New RichTextBox() With {
        .ReadOnly = True,
        .Font = New Font("Segoe UI", 10),
        .BackColor = Color.White,
        .BorderStyle = BorderStyle.None,
        .Dock = DockStyle.Fill
    }
        lblValaszForras = New Label() With {
    .Text = "",
    .Font = New Font("Segoe UI", 9, FontStyle.Bold),
    .ForeColor = Color.DarkSlateGray,
    .Dock = DockStyle.Bottom,
    .Height = 20,
    .TextAlign = ContentAlignment.MiddleLeft
}
        Me.Controls.Add(lblValaszForras)
        lblValaszForras.BringToFront()
        ' Alsó panel: beviteli mező + Küldés gomb
        inputPanel = New Panel() With {.Dock = DockStyle.Bottom, .Height = 65, .Padding = New Padding(10), .BackColor = Color.Transparent}
        txtInput = New TextBox() With {.Multiline = False, .Dock = DockStyle.Fill, .Font = New Font("Segoe UI", 10)}
        btnKuldes = New Button() With {.Text = "Küldés", .Dock = DockStyle.Right, .Width = 100, .Font = New Font("Segoe UI", 10, FontStyle.Bold), .BackColor = Color.White}
        AddHandler btnKuldes.Click, AddressOf ValaszGeneralas
        AddHandler txtInput.KeyDown, AddressOf TxtInput_KeyDown
        inputPanel.Controls.Add(txtInput)
        inputPanel.Controls.Add(btnKuldes)

        ' Helyes sorrend
        Me.Controls.Add(modePanel)
        Me.Controls.Add(inputPanel)
        Me.Controls.Add(txtValasz)
        Me.Controls.Add(PictureBoxRobot)

        bg.SendToBack()
        modePanel.BringToFront()
        inputPanel.BringToFront()

        BetoltBeallitast()
        BetoltOfflineTudastar()
        BetoltSiteSzovegeket()
        bg.SendToBack()
        modePanel.BringToFront()
        inputPanel.BringToFront()



        txtValasz.DetectUrls = True
        AddHandler txtValasz.LinkClicked, AddressOf LinkKlikk
        AddHandler radioOnline.CheckedChanged, AddressOf UpdateModeStatus
        AddHandler radioOffline.CheckedChanged, AddressOf UpdateModeStatus
        AddHandler Me.Resize, Sub() Ujrapozicionalas()
        radioOnline.Checked = False
        radioOffline.Checked = True
        radioOnline.Visible = False
        lblStatusz.Text = "Aktuális mód: 📴 Offline (helyi tippek + tudásbázis)"
        ApplyTheme()
    End Sub

    Private Sub UpdateModeStatus(sender As Object, e As EventArgs)
        If radioOnline.Checked Then
            lblStatusz.Text = "Aktuális mód: 🌐 Online"
            btnKuldes.Enabled = True ' (ha nem érted el a limitet)
        Else
            lblStatusz.Text = "Aktuális mód: 📴 Offline"
            btnKuldes.Enabled = True
        End If
    End Sub

    Private Sub Ujrapozicionalas()
        ' Szükség esetén: mindig jobb felső sarokban, 60 px-re felülről
        PictureBoxRobot.Location = New Point(Me.ClientSize.Width - 120, 60)
    End Sub
    Private Sub TxtInput_KeyDown(sender As Object, e As KeyEventArgs)
        Logger.Log($"{DateTime.Now:u} 🟡 TxtInput_KeyDown esemény: KeyCode = {e.KeyCode}")
        If e.KeyCode = Keys.Enter AndAlso Not e.Shift Then
            Logger.Log($"{DateTime.Now:u} ▶ Enter lenyomva, válasz generálás indítása")
            e.SuppressKeyPress = True
            ValaszGeneralas(sender, EventArgs.Empty)
        End If
    End Sub

    ' 2) Nyilvános, bármikor újrahívható témafrissítés


    Private Sub LinkKlikk(sender As Object, e As LinkClickedEventArgs)
        ' Link kattintás kezelése
    End Sub
    Private Sub BetoltBeallitast()
        ' Ide írd, hogy mit kell betölteni, vagy akár hagyd üresen, ha még nem kell
    End Sub
    Private Sub InfoClick(sender As Object, e As EventArgs)
        MessageBox.Show("📴 Offline válasz mód – Tudnivalók" & vbCrLf & vbCrLf &
                        "Ebben a módban az asszisztens internetkapcsolat nélkül működik." & vbCrLf &
                        "A válaszokat a gépre előre betöltött tudásbázisból és beépített tanácsokból adja." & vbCrLf & vbCrLf &
                        "✍️ Például írd be: lassú a gép, túlmelegszik, megtelt a tárhely." & vbCrLf &
                        "A rendszer megpróbál ismert problémákra segítséget nyújtani." & vbCrLf & vbCrLf &
                        "ℹ️ A válaszokat nem mesterséges intelligencia generálja, hanem helyi szabályok és tippek alapján működik." & vbCrLf &
                        "Ha nincs találat, írd be: kapcsolat – és üzeneted továbbítjuk a szerviz felé.",
                        "Offline asszisztens – információk",
                        MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub




    Private Sub OnThemeChanged(sender As Object, e As EventArgs)
        ApplyTheme()
    End Sub

    Private Function TryGetThemeColor(theme As Object, propName As String, fallback As Color) As Color
        If theme Is Nothing Then Return fallback
        Try
            Dim pi = theme.GetType().GetProperty(propName)
            If pi IsNot Nothing Then
                Dim v = pi.GetValue(theme, Nothing)
                If TypeOf v Is Color Then Return DirectCast(v, Color)
            End If
        Catch
        End Try
        Return fallback
    End Function

    Private Function TryGetThemeBool(theme As Object, propName As String, fallback As Boolean) As Boolean
        If theme Is Nothing Then Return fallback
        Try
            Dim pi = theme.GetType().GetProperty(propName)
            If pi IsNot Nothing Then
                Dim v = pi.GetValue(theme, Nothing)
                If TypeOf v Is Boolean Then Return DirectCast(v, Boolean)
            End If
        Catch
        End Try
        Return fallback
    End Function

    Private Sub ApplyTheme()
        Try
            Dim theme = ThemeManager.GetCurrentTheme()

            ' Biztonságos, ízléses alapok
            Dim bg As Color = TryGetThemeColor(theme, "BackColor", Color.FromArgb(245, 246, 250))
            Dim fg As Color = TryGetThemeColor(theme, "ForeColor", Color.FromArgb(20, 20, 20))
            Dim panelBg As Color = TryGetThemeColor(theme, "PanelBackColor", If(bg.GetBrightness() < 0.5, Color.FromArgb(34, 36, 40), Color.White))
            Dim border As Color = TryGetThemeColor(theme, "BorderColor", If(bg.GetBrightness() < 0.5, Color.FromArgb(60, 62, 68), Color.FromArgb(220, 223, 229)))
            Dim accent As Color = TryGetThemeColor(theme, "AccentColor", Color.FromArgb(0, 120, 215))
            Dim muted As Color = TryGetThemeColor(theme, "MutedColor", If(bg.GetBrightness() < 0.5, Color.FromArgb(170, 175, 185), Color.FromArgb(110, 115, 125)))
            Dim isDark As Boolean = TryGetThemeBool(theme, "IsDark", (bg.GetBrightness() < 0.5))

            ' --- Form alapszín
            Me.BackColor = bg
            Me.ForeColor = fg

            ' --- Panel háttér
            For Each p In GetAllControls(Of Panel)(Me)
                StylePanel(p, panelBg, border)
            Next

            ' --- Szövegmezők (TextBox, RichTextBox)
            For Each tb In GetAllControls(Of TextBoxBase)(Me)
                StyleTextInput(tb, panelBg, fg, border)
            Next

            For Each rtb In GetAllControls(Of RichTextBox)(Me)
                StyleRichText(rtb, panelBg, fg, border)
            Next

            ' --- Gombok
            For Each btn In GetAllControls(Of Button)(Me)
                StyleButton(btn, accent, Color.White, border)
            Next

            ' --- Rádiógombok
            For Each rb In GetAllControls(Of RadioButton)(Me)
                StyleRadio(rb, panelBg, fg)
            Next

            ' --- Címkék
            For Each lbl In GetAllControls(Of Label)(Me)
                lbl.ForeColor = If(lbl.Name.Equals("lblStatusz", StringComparison.OrdinalIgnoreCase), muted, fg)
                lbl.BackColor = Color.Transparent
            Next

            ' --- LinkLabel-ek
            For Each ll In GetAllControls(Of LinkLabel)(Me)
                StyleLinkLabel(ll, accent, If(isDark, Color.White, Color.Black))
            Next

            ' --- GroupBox-ok (ha van)
            For Each gb In GetAllControls(Of GroupBox)(Me)
                gb.BackColor = panelBg
                gb.ForeColor = fg
            Next

            ' --- Háttérkép sötét módban eltűnik
            If bg.GetBrightness() < 0.5 Then
                Me.bg.Image = Nothing
                Me.bg.BackColor = bg
            Else
                Me.bg.Image = LoadEmbeddedImage("NapTeamClient.gradient_background.png")
                Me.bg.BackColor = Color.Transparent
            End If


            Me.Refresh()
        Catch ex As Exception
            Logger.Log("❌ ApplyTheme hiba: " & ex.Message)
        End Try
    End Sub

    Private Function GetAllControls(Of T As Control)(parent As Control) As IEnumerable(Of T)
        Dim result As New List(Of T)
        For Each ctrl As Control In parent.Controls
            If TypeOf ctrl Is T Then result.Add(DirectCast(ctrl, T))
            result.AddRange(GetAllControls(Of T)(ctrl))
        Next
        Return result
    End Function
    Private Sub StylePanel(p As Panel, bg As Color, border As Color)
        p.BackColor = bg
        ' Ha szeretnél vékony keretet:
        p.Padding = New Padding(0)
        ' (Ha van egyéni rajzolás, OnPaint-ben húzhatsz border-t)
    End Sub

    Private Sub StyleTextInput(tb As TextBoxBase, bg As Color, fg As Color, border As Color)
        tb.BackColor = bg
        tb.ForeColor = fg
        tb.BorderStyle = BorderStyle.FixedSingle
    End Sub

    Private Sub StyleRichText(r As RichTextBox, bg As Color, fg As Color, border As Color)
        r.BackColor = bg
        r.ForeColor = fg
        r.BorderStyle = BorderStyle.FixedSingle
        r.DetectUrls = True
    End Sub

    Private Sub StyleButton(btn As Button, bg As Color, fg As Color, border As Color)
        btn.FlatStyle = FlatStyle.Flat
        btn.FlatAppearance.BorderColor = border
        btn.FlatAppearance.BorderSize = 1
        btn.BackColor = bg
        btn.ForeColor = fg
        btn.Cursor = Cursors.Hand
    End Sub

    Private Sub StyleRadio(rb As RadioButton, bg As Color, fg As Color)
        rb.BackColor = bg
        rb.ForeColor = fg
        rb.FlatStyle = FlatStyle.Standard
    End Sub

    Private Sub StyleLinkLabel(ll As LinkLabel, link As Color, normalFg As Color)
        ll.LinkColor = link
        ll.ActiveLinkColor = link
        ll.VisitedLinkColor = link
        ll.ForeColor = normalFg
        ll.BackColor = Color.Transparent
    End Sub

    Private Async Sub BetoltOfflineTudastar()
        Try
            Dim jsonPath As String = Path.Combine(Application.StartupPath, "offline_knowledge.json")
            Dim url As String = "https://www.nap-team.hu/szerviz-api/offline_knowledge.json"

            Dim frissitve As Boolean = False

            ' --- Próbáljuk meg letölteni a szerverről ---
            Try
                Using client As New HttpClient()
                    client.Timeout = TimeSpan.FromSeconds(5)
                    Dim jsonOnline = Await client.GetStringAsync(url)

                    If Not String.IsNullOrWhiteSpace(jsonOnline) Then
                        File.WriteAllText(jsonPath, jsonOnline, Encoding.UTF8)
                        offlineSzovegTomb = JsonConvert.DeserializeObject(Of List(Of Dictionary(Of String, String)))(jsonOnline)
                        frissitve = True
                        Logger.Log("✅ Offline tudásbázis frissítve a szerverről.")
                    End If
                End Using
            Catch ex As Exception
                Logger.Log("⚠️ Nem sikerült frissíteni a tudásbázist a szerverről: " & ex.Message)
            End Try

            ' --- Ha nem sikerült letölteni, próbáljuk a helyi fájlt ---
            If Not frissitve Then
                If File.Exists(jsonPath) Then
                    Dim json = File.ReadAllText(jsonPath, Encoding.UTF8)
                    offlineSzovegTomb = JsonConvert.DeserializeObject(Of List(Of Dictionary(Of String, String)))(json)
                    Logger.Log("ℹ️ Offline tudásbázis a helyi fájlból betöltve.")
                Else
                    MessageBox.Show("Nem található az offline_knowledge.json fájl, és nem sikerült a szerverről sem letölteni.", "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                End If
            End If

        Catch ex As Exception
            MessageBox.Show("Hiba az offline tudásbázis betöltésekor: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub


    Private Sub BetoltSiteSzovegeket()
        Try
            Dim jsonPath As String = Path.Combine(Application.StartupPath, "site_texts.json")
            If Not File.Exists(jsonPath) Then Return

            Dim json = File.ReadAllText(jsonPath, Encoding.UTF8)
            siteSzovegTomb = JsonConvert.DeserializeObject(Of List(Of String))(json)
        Catch ex As Exception
            MessageBox.Show("Hiba a site_texts.json betöltésekor: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub


    Private Function LocalSearch(kerdes As String) As String
        Try
            ' Kisbetűssé alakítás, ékezetmentesítés (csak ha akarod, lásd lent)
            Dim lowerQuestion = Diacritics(kerdes.ToLower().Trim())

            If offlineSzovegTomb IsNot Nothing AndAlso offlineSzovegTomb.Count > 0 Then
                For Each elem In offlineSzovegTomb
                    If elem.ContainsKey("kerdes") AndAlso elem.ContainsKey("valasz") Then
                        Dim offlineKerdes = Diacritics(elem("kerdes").ToLower())
                        Dim offlineValasz = Diacritics(elem("valasz").ToLower())

                        ' Részszavas keresés
                        If offlineKerdes.Contains(lowerQuestion) OrElse offlineValasz.Contains(lowerQuestion) Then
                            Return "📄 Találat az offline tudásbázisból:" & vbCrLf & vbCrLf & elem("valasz")
                        End If

                        ' Fuzzy hasonlóság (mint eddig)
                        If lowerQuestion.Length >= 5 Then
                            Dim tav = LevenshteinDistance(lowerQuestion, offlineKerdes)
                            Dim maxLength = Math.Max(lowerQuestion.Length, offlineKerdes.Length)
                            If maxLength = 0 Then Continue For

                            Dim similarity = 1.0 - (tav / maxLength)

                            If similarity > 0.7 Then
                                Return "📄 Találat az offline tudásbázisból:" & vbCrLf & vbCrLf & elem("valasz")
                            End If
                        End If
                    End If
                Next
            End If

        Catch ex As Exception
            MessageBox.Show("Hiba a keresés során: " & ex.Message)
        End Try

        Return Nothing
    End Function

    ' --- Gyors, helyi állapotlekérdezések (nem kell AI, nem kerül pénzbe) ---
    Private Function GetQuickAdvice(kerdes As String) As String
        Dim q = kerdes.ToLowerInvariant()

        ' 1) Lassú a gép / akadozik
        If q.Contains("lass") OrElse q.Contains("akado") OrElse q.Contains("lag") Then
            Dim total = My.Computer.Info.TotalPhysicalMemory
            Dim free = My.Computer.Info.AvailablePhysicalMemory
            Dim usedPct As Integer = If(total > 0, CInt(((total - free) / total) * 100), 0)

            Dim sb As New System.Text.StringBuilder()
            sb.AppendLine("💡 Gyors javaslatok lassulás esetén:")
            sb.AppendLine($"• RAM terhelés: ~{usedPct}%")
            sb.AppendLine("• Zárd be a böngészőben a sok megnyitott lapot és háttérprogramokat.")
            sb.AppendLine("• Indítsd újra a gépet, ha régen volt újraindítva.")
            sb.AppendLine("• Futtasd a beépített gyors tisztítást (ideiglenes fájlok törlése).")
            sb.AppendLine("• Ha HDD-d van: érdemes SSD-re váltani a jelentős gyorsulásért.")
            sb.AppendLine()
            sb.AppendLine("👉 Szeretnéd, hogy most azonnal lefuttassam a gyors tisztítást? Írd be: tisztitas")
            Return sb.ToString()
        End If

        ' 2) Kevés a tárhely
        If q.Contains("kevés hely") OrElse q.Contains("tárhely") OrElse q.Contains("megtelt") OrElse q.Contains("disk full") Then
            Dim sb As New System.Text.StringBuilder()
            sb.AppendLine("💡 Tárhely-összefoglaló:")
            Try
                For Each d In System.IO.DriveInfo.GetDrives()
                    If d.IsReady AndAlso d.DriveType = DriveType.Fixed Then
                        Dim freePct = CInt((d.AvailableFreeSpace / Math.Max(1, d.TotalSize)) * 100)
                        sb.AppendLine($"• {d.Name} – összes: {Math.Round(d.TotalSize / 1024 / 1024 / 1024, 1)} GB, szabad: {Math.Round(d.AvailableFreeSpace / 1024 / 1024 / 1024, 1)} GB ({freePct}%)")
                    End If
                Next
            Catch
            End Try
            sb.AppendLine()
            sb.AppendLine("Mit tehetsz azonnal:")
            sb.AppendLine("• Töröld a Letöltések mappát és a nagy, ideiglenes fájlokat.")
            sb.AppendLine("• Ürítd a Lomtárat; távolítsd el a nem használt programokat.")
            sb.AppendLine("• Nagy videók/képek áthelyezése külső meghajtóra vagy felhőbe.")
            sb.AppendLine()
            sb.AppendLine("👉 Gyors tisztítás indításához írd be: tisztitas")
            Return sb.ToString()
        End If

        ' 3) Túlmelegedés
        If q.Contains("meleg") OrElse q.Contains("túlmeleg") OrElse q.Contains("forr") Then
            Dim sb As New System.Text.StringBuilder()
            sb.AppendLine("💡 Túlmelegedés esetén:")
            sb.AppendLine("• Ellenőrizd a szellőzést, portalanítást (6–12 havonta javasolt).")
            sb.AppendLine("• Asztali gépnél: légáramlás, kábelek rendezése; laptopnál: hűtőpad.")
            sb.AppendLine("• Zárt táskában/lapon ne használd hosszasan.")
            sb.AppendLine("• Ha sűrűn előfordul: kérj hűtés-karbantartást a szerviztől.")
            Return sb.ToString()
        End If

        ' 4) Vírus/rosszindulatú bővítmény gyanú
        If q.Contains("vírus") OrElse q.Contains("reklám") OrElse q.Contains("popup") OrElse q.Contains("adware") Then
            Return "💡 Ha felugró reklámokat látsz vagy gyanús lassulás van: futtass teljes víruskeresést, és nézd át a böngésző bővítményeket. Ha szeretnéd, kérj tőlünk távoli segítséget."
        End If

        ' 5) Akku / üzemidő
        If q.Contains("akku") OrElse q.Contains("akkumul") OrElse q.Contains("üzemidő") OrElse q.Contains("battery") Then
            Return "💡 Akkuidő növelése: állíts energiatakarékos módot, csökkentsd a fényerőt, kapcsold ki a háttérprogramokat. Ha az akku régi, az elhasználódás miatt a csere segíthet."
        End If

        Return Nothing
    End Function



    Private Sub MentBeallitast()
        ' Ide írd a beállítások mentésének a kódját, vagy hagyd üresen egyelőre
    End Sub
    Private Function LevenshteinDistance(s As String, t As String) As Integer
        Dim n = s.Length
        Dim m = t.Length
        Dim d(n + 1, m + 1) As Integer

        If n = 0 Then Return m
        If m = 0 Then Return n

        For i = 0 To n
            d(i, 0) = i
        Next

        For j = 0 To m
            d(0, j) = j
        Next

        For i = 1 To n
            For j = 1 To m
                Dim cost = If(s(i - 1) = t(j - 1), 0, 1)
                d(i, j) = Math.Min(Math.Min(d(i - 1, j) + 1, d(i, j - 1) + 1), d(i - 1, j - 1) + cost)
            Next
        Next

        Return d(n, m)
    End Function


    ' Egyszerű parancsok kezelése: "tisztitas", "kapcsolat"
    Private Async Function TryHandleCommandsAsync(kerdes As String) As Task(Of Boolean)
        Dim q = kerdes.Trim().ToLowerInvariant()
        Dim theme = ThemeManager.GetCurrentTheme()
        Dim fg As Color = TryGetThemeColor(theme, "ForeColor", Color.White)

        ' --- Gyors tisztítás ---
        If q = "tisztitas" OrElse q = "/tisztitas" OrElse q.Contains("gyors tisztítás") Then
            Try
                Dim temp = IO.Path.GetTempPath()
                Dim count As Integer = 0
                For Each f In Directory.GetFiles(temp, "*.*", SearchOption.AllDirectories)
                    Try
                        IO.File.SetAttributes(f, FileAttributes.Normal)
                        IO.File.Delete(f)
                        count += 1
                    Catch
                    End Try
                Next
                txtValasz.SelectionColor = fg
                txtValasz.AppendText($"🤖 Gyors tisztítás kész. Törölt elemek: ~{count}.{vbCrLf}{vbCrLf}")
            Catch ex As Exception
                txtValasz.SelectionColor = Color.DarkRed
                txtValasz.AppendText("🤖 A gyors tisztítás közben hiba történt." & vbCrLf & vbCrLf)
            End Try
            Return True
        End If

        ' --- Kapcsolat parancs ---
        If q = "kapcsolat" OrElse q = "/kapcsolat" OrElse q.Contains("üzenet a szerviznek") Then
            If PremiumStatus.IsPremium Then
                Try
                    Me.Hide()

                    Dim frmKapcsolat As New FormKapcsolatChat()
                    frmKapcsolat.ShowDialog()

                    Me.Show()

                    txtValasz.SelectionColor = fg
                    txtValasz.AppendText("🤖 A kapcsolatablak megnyílt. Itt élő chatben kérdezhetsz, képet is csatolhatsz." & vbCrLf & vbCrLf)
                Catch ex As Exception
                    txtValasz.SelectionColor = Color.DarkRed
                    txtValasz.AppendText("🤖 Hiba történt a kapcsolat ablak megnyitása közben." & vbCrLf & ex.Message & vbCrLf & vbCrLf)
                End Try
            Else
                txtValasz.SelectionColor = Color.DarkOrange
                txtValasz.AppendText("🔒 Ez a funkció csak prémium ügyfeleknek elérhető." & vbCrLf)
                txtValasz.AppendText("📧 Lépjen kapcsolatba velünk e-mailben: szerviz@nap-team.hu" & vbCrLf & vbCrLf)
            End If
            Return True
        End If

        Return False
    End Function





    Public Async Sub ValaszGeneralas(sender As Object, e As EventArgs)
        Logger.Log($"{DateTime.Now:u} ▶ ValaszGeneralas indult")
        currentModeOnline = radioOnline.Checked
        MentBeallitast()

        Dim kerdes = txtInput.Text.Trim()
        Logger.Log($"{DateTime.Now:u} ℹ️ Kérdés: {kerdes}")
        If kerdes = "" Then
            Logger.Log($"{DateTime.Now:u} ⚠️ Üres kérdés, megszakítva")
            Return
        End If

        If Await TryHandleCommandsAsync(kerdes) Then
            txtInput.Clear()
            Return
        End If

        ' Színek a témából
        Dim theme = ThemeManager.GetCurrentTheme()
        Dim fg As Color = TryGetThemeColor(theme, "ForeColor", Color.White)
        Dim accent As Color = TryGetThemeColor(theme, "AccentColor", Color.LightBlue)
        Dim errorColor As Color = TryGetThemeColor(theme, "ErrorColor", Color.OrangeRed)

        If txtValasz.TextLength = 0 Then txtValasz.AppendText(vbCrLf & vbCrLf & vbCrLf)
        txtValasz.SelectionColor = accent
        txtValasz.AppendText("🧑 " & kerdes & vbCrLf & vbCrLf)
        txtValasz.SelectionStart = txtValasz.Text.Length
        txtValasz.ScrollToCaret()

        ' ----- OFFLINE -----
        If Not currentModeOnline Then
            lblValaszForras.Text = "📴 Offline keresés"
            Dim offlineValasz = LocalSearch(kerdes)
            If String.IsNullOrWhiteSpace(offlineValasz) Then
                offlineValasz = GetQuickAdvice(kerdes)
            End If

            If Not String.IsNullOrWhiteSpace(offlineValasz) Then
                HangjelzesManager.JatszdLeHangjelzest(False)
                txtValasz.SelectionColor = fg
                txtValasz.AppendText("🤖 " & offlineValasz & vbCrLf & vbCrLf)
            Else
                txtValasz.SelectionColor = errorColor
                HangjelzesManager.JatszdLeHangjelzest(True)
                txtValasz.AppendText("🤖 Nincs releváns találat. Írhatod például: lassú a gép, kevés a tárhely, túlmelegedés." & vbCrLf)
                txtValasz.AppendText("Ha szeretnéd, továbbíthatom a kérdésed a szerviznek. Írd be: kapcsolat" & vbCrLf & vbCrLf)
            End If

            txtValasz.SelectionStart = txtValasz.Text.Length
            txtValasz.ScrollToCaret()
            txtInput.Clear()
            Return
        End If

        ' ----- ONLINE -----
        Try
            Dim azonosito As String = Await ClientConfigModule.GetClientIdAsync()
            Logger.Log($"{DateTime.Now:u} ℹ️ Client ID: {azonosito}")
            Dim apiKulcs As String = Await HttpService.GetApiTokenForm(azonosito)
            Logger.Log($"{DateTime.Now:u} ℹ️ API kulcs lekérve: {apiKulcs}")

            If String.IsNullOrWhiteSpace(apiKulcs) Then
                HangjelzesManager.JatszdLeHangjelzest(True)
                lblValaszForras.Text = "⚠️ Válaszforrás: nem elérhető (nincs API kulcs)"
                txtValasz.SelectionColor = errorColor
                txtValasz.AppendText("🤖 Nem sikerült API kulcsot lekérni a szerverről." & vbCrLf)
                txtValasz.ScrollToCaret()
                txtInput.Clear()
                Return
            End If

            Dim tokenData = Await HttpService.GetTokenDataAsync(azonosito)

            If tokenData Is Nothing OrElse tokenData.Count = 0 Then
                lblValaszForras.Text = "🚫 Nincs token adat"
                txtValasz.SelectionColor = errorColor
                txtValasz.AppendText("🤖 Nem érkezett adat a szervertől." & vbCrLf)
                txtValasz.ScrollToCaret()
                txtInput.Clear()
                Return
            End If

            If tokenData.ContainsKey("error") Then
                lblValaszForras.Text = "🚫 Hiba történt"
                txtValasz.SelectionColor = errorColor
                txtValasz.AppendText("🤖 Hiba történt a token lekérésekor: " & tokenData("error") & vbCrLf)
                txtValasz.ScrollToCaret()
                txtInput.Clear()
                Return
            End If

            If Not tokenData.ContainsKey("token") OrElse String.IsNullOrWhiteSpace(tokenData("token")) Then
                lblValaszForras.Text = "🚫 Token hiányzik"
                txtValasz.SelectionColor = errorColor
                txtValasz.AppendText("🤖 Érvénytelen token adat érkezett." & vbCrLf)
                txtValasz.ScrollToCaret()
                txtInput.Clear()
                Return
            End If

            Dim haviDb As Integer = 0, hatral As Integer = 0, napok As Integer = 0
            Integer.TryParse(If(tokenData.ContainsKey("kerdes_havi_db"), tokenData("kerdes_havi_db"), "0"), haviDb)
            Integer.TryParse(If(tokenData.ContainsKey("kerdes_havi_hatral"), tokenData("kerdes_havi_hatral"), "0"), hatral)
            Integer.TryParse(If(tokenData.ContainsKey("napok_hatral"), tokenData("napok_hatral"), "0"), napok)

            If hatral <= 0 Then
                lblValaszForras.Text = "🚫 Havi kérdéslimit elérve"
                txtValasz.SelectionColor = errorColor
                txtValasz.AppendText("🤖 Elérted a havi kérdéslimitet. A következő hónapban újra próbálhatod!" & vbCrLf)
                txtValasz.ScrollToCaret()
                txtInput.Clear()
                Return
            End If

            lblStatusz.Text = $"📆 {haviDb}/10 kérdés felhasználva | {napok} nap van még hátra"

            Logger.Log($"{DateTime.Now:u} ▶ ChatGPT keresés indítása")
            Dim valasz = Await ChatGPTKereses(kerdes, apiKulcs)
            Logger.Log($"{DateTime.Now:u} ℹ️ ChatGPT válasz érkezett")

            lblValaszForras.Text = "☁️ Válasz forrása: Online AI asszisztens"
            HangjelzesManager.JatszdLeHangjelzest(False)
            txtValasz.SelectionColor = fg
            txtValasz.AppendText("🤖 " & valasz & vbCrLf & vbCrLf)
            txtValasz.ScrollToCaret()

            Await HttpService.LogKerdesAsync(azonosito, kerdes)
            Logger.Log("[OnlineVálasz] ChatGPT válasz sikeresen megjelenítve.")

        Catch ex As Exception
            lblValaszForras.Text = "⚠️ Válaszforrás: nem elérhető (sikertelen kapcsolat)"
            txtValasz.SelectionColor = errorColor
            txtValasz.AppendText("🤖 Nem sikerült kapcsolódni az online asszisztenshez." & vbCrLf)
            txtValasz.ScrollToCaret()
            Logger.Log($"{DateTime.Now:u} ❌ Hiba a válasz generálás során: {ex.Message}")
        End Try

        txtInput.Clear()
        Logger.Log($"{DateTime.Now:u} ▶ ValaszGeneralas befejezve")
    End Sub
















    Private Function LoadEmbeddedImage(resourceName As String) As Image
        Dim asm = System.Reflection.Assembly.GetExecutingAssembly()
        Using stream = asm.GetManifestResourceStream(resourceName)
            If stream IsNot Nothing Then
                Return Image.FromStream(stream)
            Else
                MessageBox.Show("Erőforrás nem található: " & resourceName)
                Return Nothing
            End If
        End Using
    End Function



    Private Async Function ChatGPTKereses(kerdes As String, kulcs As String) As Task(Of String)
        Logger.Log($"{DateTime.Now:u} ▶ ChatGPTKereses indult: {kerdes}")
        Dim url As String = "https://api.openai.com/v1/chat/completions"

        Dim messages = New List(Of Object) From {
        New With {.role = "system", .content = "Te a NAP-TEAM hivatalos ügyfélszolgálati asszisztense vagy. Csak a www.nap-team.hu és a webshop.nap-team.hu oldalakon található információkra alapozva válaszolj. Ha valami nem található meg ezeken az oldalakon, mondd azt, hogy nem tudsz választ adni."},
        New With {.role = "user", .content = kerdes}
    }

        Dim payload = New With {
        .model = "gpt-3.5-turbo",
        .messages = messages,
        .temperature = 0.7
    }

        Try
            Logger.Log($"{DateTime.Now:u} ℹ️ Kérés előkészítése")
            Dim json = JsonConvert.SerializeObject(payload)

            Using client As New HttpClient()
                client.DefaultRequestHeaders.Authorization = New Headers.AuthenticationHeaderValue("Bearer", kulcs)
                client.DefaultRequestHeaders.Add("User-Agent", "NapTeamClient")

                Dim content = New StringContent(json, Encoding.UTF8, "application/json")
                Logger.Log($"{DateTime.Now:u} ℹ️ HTTP kérés küldése")
                Dim response = Await client.PostAsync(url, content)
                Dim responseString = Await response.Content.ReadAsStringAsync()

                Logger.Log($"{DateTime.Now:u} ℹ️ Válasz érkezett: státusz {response.StatusCode}")

                If Not response.IsSuccessStatusCode Then
                    Logger.Log($"{DateTime.Now:u} ❌ Hiba a válasznál: {response.StatusCode} - {response.ReasonPhrase}")
                    Return $"⚠️ Hiba a válasznál: {response.StatusCode} - {response.ReasonPhrase}"
                End If

                ' Feldolgozás
                Logger.Log($"{DateTime.Now:u} ℹ️ Válasz feldolgozása")
                Dim parsed = JObject.Parse(responseString)
                Dim choices = parsed("choices")

                If choices Is Nothing OrElse Not choices.HasValues Then
                    Return "⚠️ A válasz nem tartalmazott érvényes tartalmat."
                End If

                Dim contentText = choices(0)?("message")?("content")?.ToString()

                If String.IsNullOrWhiteSpace(contentText) Then
                    Return "⚠️ A válasz nem tartalmazott szöveget."
                End If

                Return contentText.Replace("\n", vbCrLf).Trim()
            End Using
        Catch ex As Exception
            Logger.Log($"{DateTime.Now:u} ❌ Kivétel a ChatGPT keresésnél: {ex.Message}")
            Return $"⚠️ Kivétel történt a válasznál: {ex.Message}"
        End Try
    End Function



End Class
