Imports System.Drawing
Imports System.Windows.Forms
Imports System.Windows.Forms.DataVisualization.Charting
Imports System.Windows.Forms.VisualStyles.VisualStyleElement
Imports LibreHardwareMonitor.Hardware
Imports System
Imports System.IO
Imports System.Threading
Imports WinTimer = System.Windows.Forms.Timer
Public Class FormDiagnosztika
    Inherits Form

    Private WithEvents btnFrissit As System.Windows.Forms.Button
    Private WithEvents btnBezar As System.Windows.Forms.Button
    Private WithEvents btnPDF As System.Windows.Forms.Button
    Private WithEvents txtRiport As RichTextBox
    Private WithEvents lblStatusz As Label
    Private comp As Computer
    Private panelGombok As FlowLayoutPanel
    Private chartHomerseklet As Chart
    ' Minden mért szenzorra külön history
    Private sensorHistory As New Dictionary(Of String, List(Of Double))
    Private Const MaxHistoryCount As Integer = 60

    Private WithEvents timerFrissites As WinTimer
    Private Function RunStaAsync(action As Action) As Task
        Dim tcs As New TaskCompletionSource(Of Object)()
        Dim th As New Thread(Sub()
                                 Try
                                     action()
                                     tcs.SetResult(Nothing)
                                 Catch ex As Exception
                                     tcs.SetException(ex)
                                 End Try
                             End Sub)
        th.IsBackground = True
        th.SetApartmentState(ApartmentState.STA)
        th.Start()
        Return tcs.Task
    End Function

    Public Sub New(compRef As Computer)
        Me.comp = compRef

        ' Automatikus 5 másodperces frissítés
        timerFrissites = New WinTimer With {.Interval = 5000}
        AddHandler timerFrissites.Tick, AddressOf TimerFrissites_Tick
        timerFrissites.Start()

        Me.Text = "Részletes hardverdiagnosztika"
        Me.Size = New Size(820, 700)
        Me.MinimumSize = New Size(600, 480)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.StartPosition = FormStartPosition.CenterScreen

        Dim theme = ThemeManager.GetCurrentTheme()
        Me.BackColor = theme.BackColor

        ' Státusz sáv (TOP)
        lblStatusz = New Label With {
        .Text = "Diagnosztika státusz...",
        .Font = New Font("Segoe UI", 13, FontStyle.Bold),
        .Dock = DockStyle.Top,
        .AutoSize = False,
        .Height = 42,
        .BackColor = theme.AccentColor,
        .ForeColor = theme.ForeColor,
        .TextAlign = ContentAlignment.MiddleLeft,
        .Padding = New Padding(18, 0, 0, 0),
        .MaximumSize = New Size(Me.Width, 0)
    }

        ' Spacer panel (TOP a lblStatusz alatt)
        Dim spacer As New Panel With {
        .Height = 14,
        .Dock = DockStyle.Top,
        .BackColor = theme.BackColor
    }

        ' Gombok panelje (BOTTOM)
        panelGombok = New FlowLayoutPanel With {
        .Dock = DockStyle.Bottom,
        .FlowDirection = FlowDirection.RightToLeft,
        .Padding = New Padding(8, 6, 8, 6),
        .Height = 52,
        .BackColor = theme.PanelBackColor
    }
        btnFrissit = New System.Windows.Forms.Button With {
        .Text = "Újraellenőrzés",
        .Font = New Font("Segoe UI", 10, FontStyle.Bold),
        .Width = 148,
        .Height = 32,
        .BackColor = theme.ButtonBackColor,
        .ForeColor = theme.ForeColor
    }
        btnPDF = New System.Windows.Forms.Button With {
        .Text = "Riport mentése",
        .Font = New Font("Segoe UI", 10, FontStyle.Bold),
        .Width = 140,
        .Height = 32,
        .BackColor = theme.ButtonBackColor,
        .ForeColor = theme.ForeColor
    }
        btnBezar = New System.Windows.Forms.Button With {
        .Text = "Bezár",
        .Font = New Font("Segoe UI", 10),
        .Width = 100,
        .Height = 32,
        .BackColor = theme.ButtonBackColor,
        .ForeColor = theme.ForeColor
    }
        panelGombok.Controls.Add(btnBezar)
        panelGombok.Controls.Add(btnPDF)
        panelGombok.Controls.Add(btnFrissit)

        ' CHART (BOTTOM, a gombok felett, de a riport alatt)
        chartHomerseklet = New Chart With {
        .Dock = DockStyle.Bottom,
        .Height = 220
    }
        chartHomerseklet.ChartAreas.Clear()
        chartHomerseklet.Legends.Clear()
        Dim area As New ChartArea("Hőmérséklet")
        chartHomerseklet.ChartAreas.Add(area)
        Dim legend As New Legend With {
        .Docking = Docking.Top,
        .MaximumAutoSize = 18,
        .Alignment = StringAlignment.Near
    }
        chartHomerseklet.Legends.Add(legend)
        ApplyChartTheme()

        ' Riport (FILL, mindig görgethető, a chart fölött)
        txtRiport = New RichTextBox With {
        .ReadOnly = True,
        .Dock = DockStyle.Fill,
        .Font = New Font("Consolas", 11, FontStyle.Regular),
        .BackColor = theme.PanelBackColor,
        .ForeColor = theme.ForeColor,
        .ScrollBars = RichTextBoxScrollBars.Vertical,
        .WordWrap = False,
        .BorderStyle = BorderStyle.None
    }

        ' --- FONTOS! --- HOZZÁADÁS SORRENDJE: ---
        Me.Controls.Add(lblStatusz)      ' TOP
        Me.Controls.Add(spacer)          ' TOP a lblStatusz alatt
        ' Panel a RichTextBox köré
        Dim riportPanel As New Panel With {
    .Dock = DockStyle.Fill,
    .Padding = New Padding(0, 8, 0, 0), ' felső eltolás
    .BackColor = theme.PanelBackColor
}
        riportPanel.Controls.Add(txtRiport)
        txtRiport.Dock = DockStyle.Fill
        Me.Controls.Add(riportPanel)
        If SettingsService.Beallitasok.Grafikonok = 1 Then
            Me.Controls.Add(chartHomerseklet)  ' BOTTOM
        End If
        Me.Controls.Add(panelGombok)     ' BOTTOM legalul, utolsóként!

        ' Gombokhoz események
        AddHandler btnFrissit.Click, AddressOf BtnFrissit_Click
        AddHandler btnBezar.Click, Sub() Me.Close()
        AddHandler btnPDF.Click, AddressOf BtnPDF_Click
        AddHandler Me.Shown, Sub()
                                 UpdateStatusz("🕒 Vizsgálat folyamatban, kérem várjon...")

                                 Task.Run(Sub()
                                              Try
                                                  ' ha kell, nyisd meg a Computer-t
                                                  If comp Is Nothing Then
                                                      comp = New Computer() With {
                                                          .IsCpuEnabled = True, .IsGpuEnabled = True,
                                                          .IsMotherboardEnabled = True, .IsMemoryEnabled = True,
                                                          .IsStorageEnabled = True
                                                      }
                                                      comp.Open()
                                                  End If

                                                  ' -> tényleges riport készítése és kitöltés
                                                  Me.Invoke(Sub()
                                                                FrissitRiport()
                                                                UpdateStatusz("✔ Diagnosztika kész")
                                                            End Sub)

                                              Catch ex As Exception
                                                  Me.Invoke(Sub()
                                                                txtRiport.Text = "Hiba a diagnosztika végrehajtása közben:" & vbCrLf & ex.ToString()
                                                                UpdateStatusz("❌ Hiba a diagnosztikában")
                                                            End Sub)
                                              End Try
                                          End Sub)
                             End Sub

    End Sub
    Public Sub UpdateGrafikonLathatosag()
        If SettingsService.Beallitasok.GrafikonUzemmod <> 0 Then
            ' Hozzáadod a chart-ot
            If Not Me.Controls.Contains(chartHomerseklet) Then
                Me.Controls.Add(chartHomerseklet)
                chartHomerseklet.BringToFront()
            End If
            chartHomerseklet.Visible = True
        Else
            ' Eltünteted a chart-ot
            If Me.Controls.Contains(chartHomerseklet) Then
                Me.Controls.Remove(chartHomerseklet)
            End If
        End If

    End Sub
    Public Sub UpdateStatusz(szoveg As String)
        lblStatusz.Text = szoveg
        ' Dinamikus magasság (ha több soros lesz a szöveg)
        Dim neededHeight As Integer = TextRenderer.MeasureText(szoveg, lblStatusz.Font, New Size(lblStatusz.Width - lblStatusz.Padding.Left, 0), TextFormatFlags.WordBreak).Height + 16
        lblStatusz.Height = Math.Max(42, neededHeight)


    End Sub


    Private Sub TimerFrissites_Tick(sender As Object, e As EventArgs)
        FrissitHomersekletGrafikon()
    End Sub
    Private Sub BtnFrissit_Click(sender As Object, e As EventArgs)
        FrissitRiport()
    End Sub

    Private Async Sub BtnPDF_Click(sender As Object, e As EventArgs)
        ' 1) Útvonal kiválasztása külön STA szálon
        Dim defaultName = "Hardverdiagnosztika-" & DateTime.Now.ToString("yyyyMMdd-HHmm") & ".pdf"
        Dim filePath = Await PickSavePathViaStaThread(defaultName)
        If String.IsNullOrEmpty(filePath) Then Return

        ' 2) UI-ról összegyűjtjük az adatot
        Dim riport As String = txtRiport.Text

        Dim chartPng As Byte() = Nothing
        If chartHomerseklet IsNot Nothing AndAlso chartHomerseklet.Series.Count > 0 Then
            Using ms As New IO.MemoryStream()
                chartHomerseklet.SaveImage(ms, DataVisualization.Charting.ChartImageFormat.Png)
                chartPng = ms.ToArray()
            End Using
        End If

        ' 3) PDF készítése háttérben
        btnPDF.Enabled = False
        Try
            Await Task.Run(Sub()
                               ' FIGYELEM: itt azt a változatot hívd,
                               ' amelyik Byte()-ot vár a chartra!
                               ModDiagnosztika.ExportDiagnosztikaPDF(riport, filePath, chartPng)
                           End Sub)

            MessageBox.Show(Me, "A riport PDF fájlba mentve!", "Siker",
                        MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            MessageBox.Show(Me, "PDF mentési hiba: " & ex.Message, "Hiba",
                        MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            btnPDF.Enabled = True
        End Try
    End Sub







    Private Sub FrissitRiport()
        ' --- Timer(ek) szüneteltetése a diagnosztika idejére delegáltakon keresztül ---
        Dim pauseAll As Action =
        Sub()
            Try
                TrayApp.Current?.TempMon?.StopMonitoring()
                Logger.Log("⏸ TemperatureMonitor leállítva a diagnosztika idejére.")
            Catch ex As Exception
                Logger.Log("⚠ pauseAll hiba: " & ex.Message)
            End Try
        End Sub

        Dim resumeAll As Action =
        Sub()
            Try
                TrayApp.Current?.TempMon?.StartMonitoring()
                Logger.Log("▶ TemperatureMonitor újraindítva a diagnosztika után.")
            Catch ex As Exception
                Logger.Log("⚠ resumeAll hiba: " & ex.Message)
            End Try
        End Sub

        ' --- Diagnosztika FUTTATÁSA szüneteltetéssel ---
        Dim eredmeny = ModDiagnosztika.FuttassDiagnosztikat(
        comp:=Me.comp,
        mac:=ModDiagnosztika.TryGetMacAddress(),
        pauseTemp:=pauseAll,
        resumeTemp:=resumeAll
    )

        UpdateStatusz(eredmeny.StatuszSzoveg)

        ' --- Státusz sáv színe ---
        If eredmeny.Hibak IsNot Nothing AndAlso eredmeny.Hibak.Count > 0 Then
            lblStatusz.BackColor = Color.Red
        ElseIf eredmeny.Figyelmeztetesek IsNot Nothing AndAlso eredmeny.Figyelmeztetesek.Count > 0 Then
            lblStatusz.BackColor = Color.FromArgb(255, 140, 0)
        Else
            lblStatusz.BackColor = ThemeManager.GetCurrentTheme().AccentColor
        End If

        ' --- Riport kirajzolása ---
        txtRiport.Clear()
        txtRiport.ForeColor = ThemeManager.GetCurrentTheme().ForeColor
        txtRiport.SelectionStart = txtRiport.TextLength
        txtRiport.SelectionFont = New Font("Consolas", 10, FontStyle.Regular)
        txtRiport.SelectionColor = ThemeManager.GetCurrentTheme().ForeColor

        txtRiport.AppendText(vbCrLf & vbCrLf & vbCrLf & eredmeny.TeljesRiport)

        ' --- Háttértár info: LHM-hozzáférés lezárva ---
        Dim storageInfo As String = ""
        SyncLock HardwareSync.LhmLock
            storageInfo = ModDiagnosztika.LekerdezStorageInfo(Me.comp)
        End SyncLock

        txtRiport.AppendText(vbCrLf & "Háttértár információk:" & vbCrLf)
        txtRiport.AppendText(storageInfo)

        ' --- Hibák ---
        If eredmeny.Hibak IsNot Nothing AndAlso eredmeny.Hibak.Count > 0 Then
            txtRiport.AppendText(vbCrLf)
            txtRiport.SelectionFont = New Font("Segoe UI", 11, FontStyle.Bold)
            txtRiport.SelectionColor = Color.Red
            txtRiport.AppendText("❌ Hibák:" & vbCrLf)
            txtRiport.SelectionFont = New Font("Consolas", 10, FontStyle.Regular)
            txtRiport.SelectionColor = Color.Red
            For Each hiba In eredmeny.Hibak
                txtRiport.AppendText("   • " & hiba & vbCrLf)
            Next
        End If

        ' --- Figyelmeztetések ---
        If eredmeny.Figyelmeztetesek IsNot Nothing AndAlso eredmeny.Figyelmeztetesek.Count > 0 Then
            txtRiport.AppendText(vbCrLf)
            txtRiport.SelectionFont = New Font("Segoe UI", 11, FontStyle.Bold)
            txtRiport.SelectionColor = Color.FromArgb(255, 170, 30)
            txtRiport.AppendText("⚠️ Figyelmeztetések:" & vbCrLf)
            txtRiport.SelectionFont = New Font("Consolas", 10, FontStyle.Regular)
            txtRiport.SelectionColor = Color.FromArgb(220, 160, 0)
            For Each figy In eredmeny.Figyelmeztetesek
                txtRiport.AppendText("   • " & figy & vbCrLf)
            Next
        End If

        ' --- Javaslatok ---
        If eredmeny.Javaslatok IsNot Nothing AndAlso eredmeny.Javaslatok.Count > 0 Then
            txtRiport.AppendText(vbCrLf)
            txtRiport.SelectionFont = New Font("Segoe UI", 11, FontStyle.Bold)
            txtRiport.SelectionColor = Color.Green
            txtRiport.AppendText("💡 Javaslatok:" & vbCrLf)
            txtRiport.SelectionFont = New Font("Consolas", 10, FontStyle.Regular)
            txtRiport.SelectionColor = Color.Green
            For Each javaslat In eredmeny.Javaslatok
                txtRiport.AppendText("   • " & javaslat & vbCrLf)
            Next
        End If

        ' --- Vissza a tetejére ---
        txtRiport.SelectionStart = 0
        txtRiport.ScrollToCaret()

        FrissitHomersekletGrafikon()
    End Sub


    ' Hőmérséklet grafikon frissítése (CPU összes mag, GPU is, többszínű, sötét mód)
    Private Sub FrissitHomersekletGrafikon()
        Try
            For Each hardware In comp.Hardware
                Try
                    ' Csak CPU és GPU hardverek frissítése
                    If hardware.HardwareType = HardwareType.Cpu OrElse
                   hardware.HardwareType = HardwareType.GpuAmd OrElse
                   hardware.HardwareType = HardwareType.GpuNvidia Then

                        hardware.Update()
                    End If
                Catch exInner As Exception
                    Logger.Log($"⚠ Hibás hardver elem: {hardware.HardwareType}, {hardware.Name}, kivétel: {exInner.Message}")
                    Continue For
                End Try

                For Each sensor In hardware.Sensors
                    Dim nev = sensor.Name
                    Dim nameLower = nev.ToLower()
                    If sensor.SensorType = SensorType.Temperature Then

                        ' History tárolás
                        If Not sensorHistory.ContainsKey(nev) Then sensorHistory(nev) = New List(Of Double)
                        If sensor.Value.HasValue Then
                            sensorHistory(nev).Add(sensor.Value.Value)
                            If sensorHistory(nev).Count > MaxHistoryCount Then
                                sensorHistory(nev).RemoveAt(0)
                            End If
                        End If

                        ' Series hozzáadás, ha kell
                        If chartHomerseklet.Series.IndexOf(nev) = -1 Then
                            Dim szin As Color = KovetkezoAlapszin(chartHomerseklet.Series.Count)
                            chartHomerseklet.Series.Add(New Series(nev) With {
                            .ChartType = SeriesChartType.Line,
                            .BorderWidth = 2,
                            .Color = szin
                        })
                        End If
                    End If
                Next
            Next

            ' Rajzolás
            For Each s As Series In chartHomerseklet.Series
                s.Points.Clear()
                Dim nev = s.Name
                If sensorHistory.ContainsKey(nev) Then
                    For i = 0 To sensorHistory(nev).Count - 1
                        s.Points.AddXY(i, sensorHistory(nev)(i))
                    Next
                End If
            Next
        Catch ex As Exception
            Logger.Log("❌ Hiba a grafikon frissítése közben: " & ex.ToString())
            ' Ne dobd tovább – maradjon üres a grafikon, de ne crasheljen
        End Try
    End Sub



    ' Alapszínek, hogy minden mag/gpu jól megkülönböztethető legyen
    Private Function KovetkezoAlapszin(idx As Integer) As Color
        Dim colors = {Color.Orange, Color.LimeGreen, Color.SkyBlue, Color.Violet, Color.Cyan, Color.Pink, Color.Yellow, Color.Red, Color.LightGreen, Color.Gold}
        Return colors(idx Mod colors.Length)
    End Function


    Private Sub FormDiagnosztika_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
        If timerFrissites IsNot Nothing Then
            timerFrissites.Stop()
            timerFrissites.Dispose()
        End If
    End Sub

    Public Sub ApplyTheme()

        Dim theme = ThemeManager.GetCurrentTheme()
        Me.BackColor = theme.BackColor
        lblStatusz.BackColor = theme.AccentColor
        lblStatusz.ForeColor = theme.ForeColor
        txtRiport.BackColor = theme.PanelBackColor
        txtRiport.ForeColor = theme.ForeColor
        btnFrissit.BackColor = theme.ButtonBackColor
        btnFrissit.ForeColor = theme.ForeColor
        btnBezar.BackColor = theme.ButtonBackColor
        btnBezar.ForeColor = theme.ForeColor
        btnPDF.BackColor = theme.ButtonBackColor
        btnPDF.ForeColor = theme.ForeColor
        panelGombok.BackColor = theme.PanelBackColor
        ApplyChartTheme()
    End Sub
    Private Sub ApplyChartTheme()
        Dim theme = ThemeManager.GetCurrentTheme()

        ' Chart háttér
        chartHomerseklet.BackColor = theme.PanelBackColor

        ' ChartArea
        Dim area = chartHomerseklet.ChartAreas(0)
        area.BackColor = theme.PanelBackColor
        area.AxisX.TitleForeColor = theme.ForeColor
        area.AxisY.TitleForeColor = theme.ForeColor
        area.AxisX.LabelStyle.ForeColor = theme.ForeColor
        area.AxisY.LabelStyle.ForeColor = theme.ForeColor
        Dim isDark As Boolean = (theme.BackColor = ThemeManager.DarkTheme.BackColor)
        area.AxisX.MajorGrid.LineColor = If(isDark, Color.FromArgb(60, 80, 100), Color.LightGray)
        area.AxisY.MajorGrid.LineColor = If(isDark, Color.FromArgb(60, 80, 100), Color.LightGray)

        ' Legend
        With chartHomerseklet.Legends(0)
            .MaximumAutoSize = 30
            .BackColor = theme.PanelBackColor
            .ForeColor = theme.ForeColor
            .Font = New Font("Segoe UI", 9, FontStyle.Bold)
        End With


        ' Összes Series-nek fehér vagy fekete label, hogy látszódjon
        For Each s As Series In chartHomerseklet.Series
            s.LabelForeColor = theme.ForeColor
        Next
    End Sub
    Private Function PickSavePathAsync(defaultName As String) As Task(Of String)
        Dim tcs As New TaskCompletionSource(Of String)()

        Dim openOnSta As Action =
            Sub()
                Try
                    Using sfd As New SaveFileDialog With {
                        .Filter = "PDF fájl (*.pdf)|*.pdf",
                        .Title = "Riport mentése PDF-be",
                        .FileName = defaultName
                    }
                        Dim res = sfd.ShowDialog()
                        tcs.TrySetResult(If(res = DialogResult.OK, sfd.FileName, Nothing))
                    End Using
                Catch ex As Exception
                    tcs.TrySetException(ex)
                End Try
            End Sub

        If Threading.Thread.CurrentThread.GetApartmentState() = Threading.ApartmentState.STA Then
            ' Már STA-n vagy → futtasd itt
            openOnSta()
        Else
            ' Indíts külön STA szálat a párbeszédhez
            Dim th As New Threading.Thread(Sub() openOnSta())
            th.IsBackground = True
            th.SetApartmentState(Threading.ApartmentState.STA)
            th.Start()
        End If

        Return tcs.Task
    End Function
    Private Function PickSavePathViaStaThread(defaultName As String) As Task(Of String)
        Dim tcs As New TaskCompletionSource(Of String)()

        Dim th As New Threading.Thread(
        Sub()
            Try
                Using sfd As New SaveFileDialog With {
                    .Filter = "PDF fájl (*.pdf)|*.pdf",
                    .Title = "Riport mentése PDF-be",
                    .FileName = defaultName
                }
                    ' NINCS owner átadva! (külön STA szál → ne add át a formot)
                    Dim res = sfd.ShowDialog()
                    If res = DialogResult.OK Then
                        tcs.TrySetResult(sfd.FileName)
                    Else
                        tcs.TrySetResult(Nothing)
                    End If
                End Using
            Catch ex As Exception
                tcs.TrySetException(ex)
            End Try
        End Sub)

        th.IsBackground = True
        th.SetApartmentState(Threading.ApartmentState.STA)
        th.Start()

        Return tcs.Task
    End Function


End Class
