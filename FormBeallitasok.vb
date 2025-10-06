Imports System.Drawing
Imports System.Windows.Forms
Imports System.IO
Public Class FormBeallitasok
    Inherits Form

    Private toolTip1 As New ToolTip()

    Private isPremium As Boolean = PremiumStatus.IsPremium
    ' --- VEZÉRLŐK ---
    Private triFrissites, triHomerseklet, triKarbantartas, triHangjelzes As TriSwitch
    Private triGamer As TriSwitch ' ← ÚJ: Gamer mód

    Private chkOffers, chkIcon As CheckBox
    Private cmbTema As ComboBox
    Private btnReset, btnHelp, btnMent, btnPremium As Button
    Private lblVerzio As Label
    Private triDiagnosztika, triGrafikonok, triNaplózas, triOptimalizalas, triIdopont,
            triKereses, triMentes, triStatisztika, triChat, triTavsegitseg As TriSwitch
    Private cmbOptimalizalasIntervallum As ComboBox ' <- csak akkor látszik, ha Be van kapcsolva
    ' --- PRÉMIUM OPTIMALIZÁLÁS INTERVALLUM ---
    Private pnlOptInterval As Panel
    Private cmbOptInterval As ComboBox
    Private btnAkkusSzundi, btnAkkusSoha, btnAkkusVissza As Button
    Private lblAkkusStatus As Label
    ' Az osztály tetejére:
    Public Event BeallitasokMentve As EventHandler
    Private Function MakeSeparator(Optional top As Integer = 12, Optional bottom As Integer = 12) As Control
        Return New Label With {
        .AutoSize = False,
        .Height = 1,
        .Width = 490,
        .BorderStyle = BorderStyle.Fixed3D,
        .Margin = New Padding(0, top, 0, bottom)
    }
    End Function
    Public Sub New()
        If SettingsService.Beallitasok Is Nothing Then
            Throw New InvalidOperationException("Beallitasok még nincs betöltve. Előbb hívd meg a SettingsService.Betolt() metódust.")
        End If
        isPremium = PremiumStatus.IsPremium
        Dim screenHeight = Screen.PrimaryScreen.WorkingArea.Height
        Me.Size = New Size(560, Math.Min(820, screenHeight - 80))
        Me.MinimumSize = New Size(540, 620)
        Me.MaximumSize = New Size(900, screenHeight - 40)
        Me.Text = "Beállítások"
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.StartPosition = FormStartPosition.CenterScreen

        ' --- ALSÓ FIX SÁV mérete ---
        Dim bottomBarHeight As Integer = 56

        ' --- TableLayoutPanel a fő elrendezéshez ---
        Dim table As New TableLayoutPanel With {
        .RowCount = 2,
        .ColumnCount = 1,
        .Dock = DockStyle.Fill
    }
        table.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        table.RowStyles.Add(New RowStyle(SizeType.Absolute, bottomBarHeight))

        ' ---- Görgethető fő panel: FlowLayoutPanel ----
        Dim mainPanel As New FlowLayoutPanel With {
        .Dock = DockStyle.Fill,
        .AutoScroll = True,
        .FlowDirection = FlowDirection.TopDown,
        .WrapContents = False,
        .Padding = New Padding(18, 12, 18, 0)
    }

        ' ---- ALAP FUNKCIÓK fejléccel, világos panelen ----
        Dim lblAlap As New Label With {.Text = "Alap funkciók", .Font = New Font("Segoe UI", 13, FontStyle.Bold), .AutoSize = True, .Margin = New Padding(0, 14, 0, 10)}
        mainPanel.Controls.Add(lblAlap)

        mainPanel.Controls.Add(MakeRow(triFrissites, "Automatikus frissítések engedélyezése", enabled:=False, "Ez mindenkinél BE állapotban marad."))
        mainPanel.Controls.Add(MakeRow(triHomerseklet, "Hőmérséklet-figyelmeztetés", enabled:=True, "Ki: soha, Auto: program dönti el, Be: mindig."))
        mainPanel.Controls.Add(MakeRow(triKarbantartas, "Éves karbantartás emlékeztető", enabled:=True, "Ki: nincs emlékeztető, Auto: ajánlás szerint, Be: minden évben emlékeztet."))
        mainPanel.Controls.Add(MakeCheckboxRow(chkOffers, "Ajánlatok, akciók értesítése", True, False, "Ez mindenkinél BE állapotban marad."))
        mainPanel.Controls.Add(
    MakeRow(
        triGamer,
        "Játék mód – játék közben ne riasszon",
        enabled:=True,
        tip:="Ki: soha ne némíts. Auto: nagy terhelés/fulscreen esetén némít. Be: játékterhelésnél mindig némít."
    )
)
        mainPanel.Controls.Add(MakeRow(triHangjelzes, "Hangjelzés", enabled:=True, "Ki: soha, Auto: csak fontos eseményeknél, Be: minden eseménynél."))
        mainPanel.Controls.Add(MakeCheckboxRow(chkIcon, "Start menübe / Asztalra ikon", True, True))
        mainPanel.Controls.Add(MakeComboRow(cmbTema, "Szín téma:", {"Világos", "Sötét", "Windows alapértelmezett"}, 2))
        Dim lblTemaUzenet As New Label With {
    .Text = "A téma módosításához az alkalmazást újra fogjuk indítani.",
    .Font = New Font("Segoe UI", 8, FontStyle.Italic),
    .ForeColor = Color.DimGray,
    .AutoSize = True,
    .Margin = New Padding(12, 0, 0, 12)
}
        mainPanel.Controls.Add(lblTemaUzenet)
        Dim vanAkkumulator As Boolean = False
        Try
            ' LhmHost.Publish(computer) miatt itt elérhető a Computer példány
            vanAkkumulator = BatteryHelper.HasBattery(LhmHost.Computer)
        Catch
            vanAkkumulator = False
        End Try
        If vanAkkumulator Then
            ' --- Akkumulátor jelzések (nem prémium) ---
            Dim lblAkkus As New Label With {
        .Text = "Akkumulátor jelzések",
        .Font = New Font("Segoe UI", 11, FontStyle.Bold),
        .AutoSize = True,
        .Margin = New Padding(0, 18, 0, 8)
    }
            mainPanel.Controls.Add(lblAkkus)

            ' Státusz felirat
            lblAkkusStatus = New Label With {
        .Text = "",
        .Font = New Font("Segoe UI", 9, FontStyle.Italic),
        .ForeColor = Color.DimGray,
        .AutoSize = True,
        .Margin = New Padding(4, 0, 0, 6)
    }
            mainPanel.Controls.Add(lblAkkusStatus)

            ' Gombok
            mainPanel.Controls.Add(MakeButtonRow(btnAkkusSzundi, "Ne jelezze 6 hónapig", SystemColors.ControlLight,
        "A kopottság-figyelmeztetés szundiba helyezése 180 napra.",
        Sub()
            SettingsService.SnoozeBatteryWarn(180)
            UpdateAkkusStatusLabel()
            MessageBox.Show("Akkumulátor-figyelmeztetés szundi: 6 hónap.", "Kész")
        End Sub))

            mainPanel.Controls.Add(MakeButtonRow(btnAkkusSoha, "Soha ne jelezze ezen a gépen", Color.MistyRose,
        "Végleg letiltja az akkumulátor kopottság-figyelmeztetést ezen a gépen.",
        Sub()
            SettingsService.DisableBatteryWarn(True)
            UpdateAkkusStatusLabel()
            MessageBox.Show("Akkumulátor-figyelmeztetés végleg kikapcsolva.", "Kész")
        End Sub))

            mainPanel.Controls.Add(MakeButtonRow(btnAkkusVissza, "Jelzések visszakapcsolása", Color.LightGreen,
        "Szundi törlése és a jelzések újra engedélyezése.",
        Sub()
            SettingsService.DisableBatteryWarn(False)
            SettingsService.BatteryWarnSnoozeUntil = Nothing
            Dim t = SettingsService.Ments() ' fire-and-forget
            UpdateAkkusStatusLabel()
            MessageBox.Show("Akkumulátor-figyelmeztetés visszakapcsolva.", "Kész")
        End Sub))

            mainPanel.Controls.Add(MakeSeparator(8, 16))
        End If





        mainPanel.Controls.Add(MakeButtonRow(btnReset, "Adatok törlése, alaphelyzetbe állítás", Color.LightCoral, "Az összes adat törlődik! Biztosan folytatja?",
Sub()
    If MessageBox.Show("Biztosan minden adatot töröl és alaphelyzetbe állítja a programot?", "Megerősítés", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) = DialogResult.Yes Then

        Dim alap = New AppSettings With {
            .MutassaAReklamot = 1,
            .MutassonFigyelmeztetest = 1,
            .Hangjelzes = 1,
            .HangjelzesUzemmod = HangjelzesUzemmod.Be,
               .Ajanlatok = True,
            .StartMenukep = True,
            .TemaIndex = 2,
            .GrafikonUzemmod = 0,
            .Grafikonok = 0,
            .Naplozas = 0,
            .Optimalizalas = 0,
            .OptimalizalasIntervallum = -1,
            .IdopontFoglalas = 0,
            .LopottGepKereses = 0,
            .AutomatikusMentes = 0,
            .Statisztika = 0,
            .UgyfelChat = 0,
            .Tavsegitseg = 0,
            .ReszletesHardverDiagnosztika = 0
        }

        ' Ha prémium, akkor engedélyezd a prémium funkciókat
        If PremiumStatus.IsPremium Then
            alap.GrafikonUzemmod = 1
            alap.Grafikonok = 1
            alap.Naplozas = 1
            alap.Optimalizalas = 1
            alap.OptimalizalasIntervallum = 1
            alap.IdopontFoglalas = 1
            alap.LopottGepKereses = 1
            alap.AutomatikusMentes = 1
            alap.Statisztika = 1
            alap.UgyfelChat = 1
            alap.Tavsegitseg = 1
            alap.ReszletesHardverDiagnosztika = 1
        End If

        SettingsService.Beallitasok = alap

        Try
            File.Delete(SettingsService.settingsPath) ' törlés ha van
        Catch ex As Exception
            Logger.Log("❗ Beállításfájl törlése sikertelen: " & ex.Message)
        End Try

        SettingsService.Ments()
        Logger.Log("⚠ Felhasználói kérésre: Alapértelmezések visszaállítva.")
        MessageBox.Show("A program alapbeállításai visszaálltak. Az alkalmazás most újraindul.", "Siker")
        Application.Restart()
    End If
End Sub))


        mainPanel.Controls.Add(MakeButtonRow(btnHelp, "Súgó / Kapcsolatfelvétel", SystemColors.ControlLight, "",
                                         Sub() MessageBox.Show("Ügyfélszolgálat: szerviz@nap-team.hu", "Kapcsolat", MessageBoxButtons.OK, MessageBoxIcon.Information)))

        ' --- Prémium funkciók fejléce ---
        Dim lblPremium As New Label With {.Text = "Prémium funkciók", .Font = New Font("Segoe UI", 13, FontStyle.Bold), .AutoSize = True, .Margin = New Padding(0, 18, 0, 10)}
        mainPanel.Controls.Add(lblPremium)
        ' --- Prémium lejárati dátum megjelenítése ---
        Dim lblLejarDatum As New Label With {
    .Font = New Font("Segoe UI", 9, FontStyle.Italic),
    .ForeColor = Color.DimGray,
    .AutoSize = True,
    .Margin = New Padding(4, 0, 0, 10)
}
        Dim lejarStr = PremiumStatus.GetLejarDatumDisplay()
        If isPremium AndAlso Not String.IsNullOrWhiteSpace(lejarStr) Then
            lblLejarDatum.Text = $"Prémium érvényes: {lejarStr}"
            mainPanel.Controls.Add(lblLejarDatum)
        End If

        mainPanel.Controls.Add(MakeRow(triDiagnosztika, "Részletes hardver diagnosztika", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triGrafikonok, "CPU/GPU hőmérséklet grafikonok, előzmények", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triNaplózas, "Automatikus naplózás hibákról, mentési napló letöltése", enabled:=isPremium, premium:=True))

        ' --- Optimalizálás kapcsoló ---
        mainPanel.Controls.Add(MakeRow(triOptimalizalas, "Rendszer-optimalizálás (automatikus/gombnyomásra)", enabled:=isPremium, "Ki: csak kézi, Auto: automatikusan (heti/havi), Be: választható intervallum", premium:=True))

        ' --- INTERVALLUM PANEL CSAK EGY!!! ---
        cmbOptInterval = New ComboBox With {.Width = 130, .DropDownStyle = ComboBoxStyle.DropDownList, .Location = New Point(240, 4)}
        cmbOptInterval.Items.AddRange({"Naponta", "Hetente", "Havonta", "3 havonta"})
        cmbOptInterval.SelectedIndex = 1

        pnlOptInterval = New Panel With {.Height = 36, .Width = 370, .Margin = New Padding(44, 0, 0, 0)}
        Dim lblOptInterval As New Label With {
        .Text = "Automata optimalizálás gyakorisága:",
        .AutoSize = True,
        .Font = New Font("Segoe UI", 9, FontStyle.Regular),
        .Location = New Point(2, 8)
    }
        pnlOptInterval.Controls.Add(lblOptInterval)
        pnlOptInterval.Controls.Add(cmbOptInterval)
        mainPanel.Controls.Add(pnlOptInterval)

        ' Láthatóság csak BE állásnál
        AddHandler triOptimalizalas.StateChanged, Sub()
                                                      pnlOptInterval.Visible = (triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be)
                                                  End Sub
        pnlOptInterval.Visible = (triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be)

        ' --- Prémium funkciók további sorai ---
        mainPanel.Controls.Add(MakeRow(triIdopont, "Prioritásos időpontfoglalás", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triKereses, "Elveszett/lopott gép keresése, riasztás", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triMentes, "Automatikus adatmentés beállítása", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triStatisztika, "Felhasználói statisztikák, riport letöltése", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triChat, "Prémium ügyfélchat közvetlen kapcsolattal", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeRow(triTavsegitseg, "Távsegítség szolgáltatás", enabled:=isPremium, premium:=True))
        mainPanel.Controls.Add(MakeButtonRow(btnPremium, "Prémiumra váltok", Color.Gold, "Legyen Ön is prémium felhasználó!",
        Sub() MessageBox.Show("A prémium funkciókért írjon az info@nap-team.hu címre!", "Prémium elérés", MessageBoxButtons.OK, MessageBoxIcon.Information),
        Not isPremium))

        ' Spacer panel a végére!
        Dim spacer As New Panel With {.Height = bottomBarHeight + 18, .Width = 1, .BackColor = Color.Transparent}
        mainPanel.Controls.Add(spacer)

        ' --- Alsó fix sáv: TableLayoutPanel ---
        Dim bottomPanel As New TableLayoutPanel With {
        .Height = bottomBarHeight,
        .Dock = DockStyle.Fill,
        .ColumnCount = 2,
        .RowCount = 1
    }
        bottomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 70))
        bottomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 30))

        lblVerzio = New Label With {.Text = "Verzió: 1.0.3 | Frissítve: 2025.06.30", .AutoSize = True, .Anchor = AnchorStyles.Left}
        btnMent = New Button With {.Text = "Mentés", .Size = New Size(110, 36), .BackColor = Color.LightSteelBlue, .Anchor = AnchorStyles.Right}

        bottomPanel.Controls.Add(lblVerzio, 0, 0)
        bottomPanel.Controls.Add(btnMent, 1, 0)
        AddHandler btnMent.Click, AddressOf BtnMent_Click

        table.Controls.Add(mainPanel, 0, 0)
        table.Controls.Add(bottomPanel, 0, 1)

        Me.Controls.Add(table)
        AddHandler cmbTema.SelectedIndexChanged, AddressOf cmbTema_SelectedIndexChanged

        ApplyTheme()
    End Sub
    Private Sub cmbTema_SelectedIndexChanged(sender As Object, e As EventArgs)
        If cmbTema.SelectedIndex <> SettingsService.Beallitasok.TemaIndex Then
            SettingsService.Beallitasok.TemaIndex = cmbTema.SelectedIndex
            SettingsService.Ments()
            MessageBox.Show("A színmód módosításához az alkalmazást újra kell indítani.", "Újraindítás szükséges", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Application.Restart()
            Environment.Exit(0)
        End If
    End Sub
    Private Sub UpdateAkkusStatusLabel()
        If lblAkkusStatus Is Nothing Then Return

        If SettingsService.BatteryWarnIgnore Then
            lblAkkusStatus.Text = "Jelenleg: jelzések végleg kikapcsolva ezen a gépen."
            lblAkkusStatus.ForeColor = Color.IndianRed
            btnAkkusVissza.Enabled = True
            btnAkkusSoha.Enabled = False
            btnAkkusSzundi.Enabled = False
            Return
        End If

        Dim untilDt = SettingsService.BatteryWarnSnoozeUntil
        If untilDt.HasValue AndAlso Date.Now < untilDt.Value Then
            lblAkkusStatus.Text = "Jelenleg: szundiban " & untilDt.Value.ToString("yyyy.MM.dd")
            lblAkkusStatus.ForeColor = Color.Peru
            btnAkkusVissza.Enabled = True
            btnAkkusSoha.Enabled = True
            btnAkkusSzundi.Enabled = False
            Return
        End If

        lblAkkusStatus.Text = "Jelenleg: jelzések engedélyezve."
        lblAkkusStatus.ForeColor = Color.DimGray
        btnAkkusVissza.Enabled = False
        btnAkkusSoha.Enabled = True
        btnAkkusSzundi.Enabled = True
    End Sub

    Public Sub FrissitPremiumJogokat()
        isPremium = PremiumStatus.IsPremium
        ' Prémium funkciókat csak prémium esetén engedélyezd:
        triDiagnosztika.Enabled = isPremium
        triGrafikonok.Enabled = isPremium
        triNaplózas.Enabled = isPremium
        triOptimalizalas.Enabled = isPremium
        triIdopont.Enabled = isPremium
        triKereses.Enabled = isPremium
        triMentes.Enabled = isPremium
        triStatisztika.Enabled = isPremium
        triChat.Enabled = isPremium
        triTavsegitseg.Enabled = isPremium
        ' ... ha van több prémium kapcsoló
    End Sub
    Private Sub ApplyTheme()
        Dim theme = ThemeManager.GetCurrentTheme()

        Me.BackColor = theme.BackColor
        Me.ForeColor = theme.ForeColor
        For Each ctrl As Control In Me.Controls
            ApplyThemeToControl(ctrl, theme)
        Next
    End Sub

    Private Sub ApplyThemeToControl(ctrl As Control, theme As ThemeManager.ThemeColors)
        If TypeOf ctrl Is Panel Or TypeOf ctrl Is FlowLayoutPanel Or TypeOf ctrl Is TableLayoutPanel Then
            ctrl.BackColor = theme.PanelBackColor
            ctrl.ForeColor = theme.ForeColor
        ElseIf TypeOf ctrl Is Button Then
            ctrl.BackColor = theme.ButtonBackColor
            ctrl.ForeColor = theme.ForeColor
        ElseIf TypeOf ctrl Is Label Or TypeOf ctrl Is LinkLabel Then
            ctrl.ForeColor = theme.ForeColor
        ElseIf TypeOf ctrl Is TextBox Or TypeOf ctrl Is RichTextBox Then
            ctrl.BackColor = theme.BackColor
            ctrl.ForeColor = theme.ForeColor
        ElseIf TypeOf ctrl Is ComboBox Then
            ctrl.BackColor = theme.BackColor
            ctrl.ForeColor = theme.ForeColor
        ElseIf TypeOf ctrl Is TriSwitch Then
            CType(ctrl, TriSwitch).ApplyTheme(theme)
        End If

        For Each child As Control In ctrl.Controls
            ApplyThemeToControl(child, theme)
        Next
    End Sub

    ' --- Segédfüggvények sorokhoz ---
    Private Function MakeRow(ByRef tri As TriSwitch, text As String, Optional enabled As Boolean = True, Optional tip As String = "", Optional premium As Boolean = False) As Panel
        tri = New TriSwitch With {.SwitchState = TriSwitch.SwitchStateEnum.Be, .Enabled = enabled, .Margin = New Padding(0, 6, 0, 6)}

        Dim lbl As New Label With {
        .Text = text,
        .AutoSize = True,
        .Font = New Font("Segoe UI", 9, FontStyle.Regular),
        .Anchor = AnchorStyles.Left
    }

        ' Új: TableLayoutPanel a sorhoz, 2 oszlop: bal = TriSwitch, jobb = Label
        Dim rowTable As New TableLayoutPanel With {
        .ColumnCount = 2,
        .RowCount = 1,
        .Width = 460, ' vagy amennyi kell
        .Height = 42,
        .Dock = DockStyle.Fill
    }
        rowTable.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 92)) ' bal: fix szélesség, amennyi a TriSwitch
        rowTable.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100)) ' jobb: töltse ki a maradék helyet

        rowTable.Controls.Add(tri, 0, 0)
        rowTable.Controls.Add(lbl, 1, 0)
        rowTable.CellBorderStyle = TableLayoutPanelCellBorderStyle.None

        If tip <> "" Then toolTip1.SetToolTip(tri, tip)

        If premium And Not isPremium Then
            tri.Enabled = False
            lbl.ForeColor = Color.Gray
            toolTip1.SetToolTip(tri, "Legyen Ön is prémium felhasználó!")
        End If

        ' Egy Panel a sor köré, csak hogy egyféle vezérlőd legyen a fő panelben
        Dim outerPanel As New Panel With {.Height = 42, .Width = 490, .Margin = New Padding(0, 0, 0, 0)}
        rowTable.Location = New Point(0, 0)
        outerPanel.Controls.Add(rowTable)
        Return outerPanel
    End Function


    Private Function MakeCheckboxRow(ByRef chk As CheckBox, text As String, checked As Boolean, enabled As Boolean, Optional tip As String = "") As Panel
        chk = New CheckBox With {.Text = text, .Checked = checked, .Enabled = enabled, .Font = New Font("Segoe UI", 9, FontStyle.Regular), .AutoSize = True, .Location = New Point(2, 8)}
        Dim panel As New Panel With {.Height = 36, .Width = 490, .Margin = New Padding(0, 0, 0, 0)}
        panel.Controls.Add(chk)
        If tip <> "" Then toolTip1.SetToolTip(chk, tip)
        Return panel
    End Function

    Private Function MakeComboRow(ByRef cmb As ComboBox, text As String, items As IEnumerable, selectedIndex As Integer) As Panel
        cmb = New ComboBox With {.Width = 160, .DropDownStyle = ComboBoxStyle.DropDownList, .Location = New Point(0, 6)}
        For Each item In items
            cmb.Items.Add(item)
        Next
        cmb.SelectedIndex = selectedIndex
        Dim lbl As New Label With {.Text = text, .AutoSize = True, .Font = New Font("Segoe UI", 9, FontStyle.Regular), .Location = New Point(180, 10)}
        Dim panel As New Panel With {.Height = 36, .Width = 490, .Margin = New Padding(0, 0, 0, 0)}
        panel.Controls.Add(cmb)
        panel.Controls.Add(lbl)
        Return panel
    End Function

    Private Function MakeButtonRow(ByRef btn As Button, text As String, bgColor As Color, Optional tip As String = "", Optional clickHandler As Action = Nothing, Optional visible As Boolean = True) As Panel
        btn = New Button With {.Text = text, .Size = New Size(248, 33), .BackColor = bgColor, .Visible = visible, .Location = New Point(0, 0)}
        If tip <> "" Then toolTip1.SetToolTip(btn, tip)
        If clickHandler IsNot Nothing Then
            AddHandler btn.Click, Sub() clickHandler()
        End If
        Dim panel As New Panel With {.Height = 38, .Width = 490, .Margin = New Padding(0, 0, 0, 0)}
        panel.Controls.Add(btn)
        Return panel
    End Function

    Private Sub BtnMent_Click(sender As Object, e As EventArgs)
        ' --- ALAP FUNKCIÓK ---
        SettingsService.Beallitasok.MutassaAReklamot = If(triFrissites.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.MutassonFigyelmeztetest = If(triHomerseklet.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.KarbantartasEmlkezteto = If(triKarbantartas.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.Ajanlatok = chkOffers.Checked
        SettingsService.Beallitasok.Hangjelzes = If(triHangjelzes.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.StartMenukep = chkIcon.Checked
        SettingsService.Beallitasok.TemaIndex = cmbTema.SelectedIndex

        ' --- PRÉMIUM FUNKCIÓK ---
        SettingsService.Beallitasok.GrafikonUzemmod = CType(triGrafikonok.SwitchState, Integer)

        SettingsService.Beallitasok.Grafikonok = If(triGrafikonok.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.Naplozas = If(triNaplózas.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.Optimalizalas = If(triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.IdopontFoglalas = If(triIdopont.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.LopottGepKereses = If(triKereses.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.AutomatikusMentes = If(triMentes.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.Statisztika = If(triStatisztika.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.UgyfelChat = If(triChat.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)
        SettingsService.Beallitasok.Tavsegitseg = If(triTavsegitseg.SwitchState = TriSwitch.SwitchStateEnum.Be, 1, 0)

        ' --- EGYÉB VEZÉRLŐK, ha vannak ---
        ' Például:
        ' SettingsService.Beallitasok.Nev = txtNev.Text
        ' SettingsService.Beallitasok.Megjegyzes = txtMegjegyzes.Text

        Select Case triHangjelzes.SwitchState
            Case TriSwitch.SwitchStateEnum.Ki
                SettingsService.Beallitasok.HangjelzesUzemmod = HangjelzesUzemmod.Ki
            Case TriSwitch.SwitchStateEnum.Auto
                SettingsService.Beallitasok.HangjelzesUzemmod = HangjelzesUzemmod.Auto
            Case TriSwitch.SwitchStateEnum.Be
                SettingsService.Beallitasok.HangjelzesUzemmod = HangjelzesUzemmod.Be
        End Select

        Select Case triDiagnosztika.SwitchState
            Case TriSwitch.SwitchStateEnum.Ki : SettingsService.Beallitasok.ReszletesHardverDiagnosztika = 0
            Case TriSwitch.SwitchStateEnum.Be : SettingsService.Beallitasok.ReszletesHardverDiagnosztika = 1
            Case TriSwitch.SwitchStateEnum.Auto : SettingsService.Beallitasok.ReszletesHardverDiagnosztika = 2
        End Select
        ' --- Optimalizálás állapota ---
        Select Case triOptimalizalas.SwitchState
            Case TriSwitch.SwitchStateEnum.Ki
                SettingsService.Beallitasok.Optimalizalas = 0
                SettingsService.Beallitasok.OptimalizalasIntervallum = ""
            Case TriSwitch.SwitchStateEnum.Be
                SettingsService.Beallitasok.Optimalizalas = 1
                SettingsService.Beallitasok.OptimalizalasIntervallum = cmbOptInterval.SelectedItem.ToString()
            Case TriSwitch.SwitchStateEnum.Auto
                SettingsService.Beallitasok.Optimalizalas = 2
                SettingsService.Beallitasok.OptimalizalasIntervallum = "Hetente" ' vagy "Havonta" ha azt szeretnéd
        End Select
        Select Case triGamer.SwitchState
            Case TriSwitch.SwitchStateEnum.Ki : SettingsService.Beallitasok.GamerMod = 0
            Case TriSwitch.SwitchStateEnum.Be : SettingsService.Beallitasok.GamerMod = 1
            Case TriSwitch.SwitchStateEnum.Auto : SettingsService.Beallitasok.GamerMod = 2
        End Select

        If triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be Then
            SettingsService.Beallitasok.OptimalizalasIntervallum = cmbOptInterval.SelectedIndex

        Else
            SettingsService.Beallitasok.OptimalizalasIntervallum = -1 ' vagy 0/1 ha szeretnéd, hogy ne legyen időzítés
        End If
        ' --- Mentés (helyi és szerverre is) ---
        SettingsService.Ments()
        HangjelzesManager.JatszdLeHangjelzest(True)
        RaiseEvent BeallitasokMentve(Me, EventArgs.Empty)
        MessageBox.Show("Beállítások mentve!", "Siker")

        Me.Close()
    End Sub


    Private Sub FormBeallitasok_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        SettingsService.Betolt()

        ' --- ALAP FUNKCIÓK ---
        triFrissites.SwitchState = If(SettingsService.Beallitasok.MutassaAReklamot = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triHomerseklet.SwitchState = If(SettingsService.Beallitasok.MutassonFigyelmeztetest = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triKarbantartas.SwitchState = If(SettingsService.Beallitasok.KarbantartasEmlkezteto = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        chkOffers.Checked = SettingsService.Beallitasok.Ajanlatok

        Select Case SettingsService.Beallitasok.HangjelzesUzemmod
            Case HangjelzesUzemmod.Ki : triHangjelzes.SwitchState = TriSwitch.SwitchStateEnum.Ki
            Case HangjelzesUzemmod.Auto : triHangjelzes.SwitchState = TriSwitch.SwitchStateEnum.Auto
            Case HangjelzesUzemmod.Be : triHangjelzes.SwitchState = TriSwitch.SwitchStateEnum.Be
        End Select
        Select Case SettingsService.Beallitasok.GamerMod
            Case 0 : triGamer.SwitchState = TriSwitch.SwitchStateEnum.Ki
            Case 1 : triGamer.SwitchState = TriSwitch.SwitchStateEnum.Be
            Case 2 : triGamer.SwitchState = TriSwitch.SwitchStateEnum.Auto
            Case Else : triGamer.SwitchState = TriSwitch.SwitchStateEnum.Auto
        End Select
        chkIcon.Checked = SettingsService.Beallitasok.StartMenukep
        cmbTema.SelectedIndex = SettingsService.Beallitasok.TemaIndex


        ' --- PRÉMIUM FUNKCIÓK ---
        Select Case SettingsService.Beallitasok.ReszletesHardverDiagnosztika
            Case 0 : triDiagnosztika.SwitchState = TriSwitch.SwitchStateEnum.Ki
            Case 1 : triDiagnosztika.SwitchState = TriSwitch.SwitchStateEnum.Be
            Case 2 : triDiagnosztika.SwitchState = TriSwitch.SwitchStateEnum.Auto
        End Select

        Dim grafikonUzemmod As Integer = 1 ' alapértelmezés
        Try
            grafikonUzemmod = SettingsService.Beallitasok.GrafikonUzemmod
        Catch
            ' ha nincs beállítva, marad 1
        End Try

        Select Case grafikonUzemmod
            Case 0 : triGrafikonok.SwitchState = TriSwitch.SwitchStateEnum.Ki
            Case 1 : triGrafikonok.SwitchState = TriSwitch.SwitchStateEnum.Be
            Case 2 : triGrafikonok.SwitchState = TriSwitch.SwitchStateEnum.Auto
            Case Else : triGrafikonok.SwitchState = TriSwitch.SwitchStateEnum.Be
        End Select

        ' --- Optimalizálás kapcsoló + intervallum ---
        Select Case SettingsService.Beallitasok.Optimalizalas
            Case 0 : triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Ki
            Case 1 : triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be
            Case 2 : triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Auto
        End Select

        ' --- Intervallum ComboBox kiválasztása ---
        Dim idx As Integer = 1
        If Integer.TryParse(SettingsService.Beallitasok.OptimalizalasIntervallum, idx) AndAlso idx >= 0 AndAlso idx < cmbOptInterval.Items.Count Then
            cmbOptInterval.SelectedIndex = idx
        Else
            cmbOptInterval.SelectedIndex = 1 ' vagy 0, ahogy szeretnéd
        End If

        ' Panel csak "Be" állapotban jelenjen meg
        pnlOptInterval.Visible = (triOptimalizalas.SwitchState = TriSwitch.SwitchStateEnum.Be)

        ' --- További prémium kapcsolók ---
        triNaplózas.SwitchState = If(SettingsService.Beallitasok.Naplozas = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triIdopont.SwitchState = If(SettingsService.Beallitasok.IdopontFoglalas = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triKereses.SwitchState = If(SettingsService.Beallitasok.LopottGepKereses = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triMentes.SwitchState = If(SettingsService.Beallitasok.AutomatikusMentes = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triStatisztika.SwitchState = If(SettingsService.Beallitasok.Statisztika = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triChat.SwitchState = If(SettingsService.Beallitasok.UgyfelChat = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triTavsegitseg.SwitchState = If(SettingsService.Beallitasok.Tavsegitseg = 1, TriSwitch.SwitchStateEnum.Be, TriSwitch.SwitchStateEnum.Ki)
        triGrafikonok.SwitchState = CType(SettingsService.Beallitasok.GrafikonUzemmod, TriSwitch.SwitchStateEnum)

        AddHandler triGrafikonok.StateChanged, Sub()
                                                   SettingsService.Beallitasok.GrafikonUzemmod = CInt(triGrafikonok.SwitchState)
                                                   SettingsService.Ments()
                                               End Sub
        HangjelzesManager.HangjelzesBekapcsolva = (triHangjelzes.SwitchState = TriSwitch.SwitchStateEnum.Be)
        FrissitPremiumJogokat()
        UpdateAkkusStatusLabel()
    End Sub


End Class
