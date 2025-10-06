Imports System.ComponentModel
Imports System.IO
Imports System.Text
Imports iTextSharp.text
Imports LibreHardwareMonitor.Hardware
Imports Microsoft.VisualBasic.Devices
Imports Microsoft.Win32
Public Class FormRendszerInfo
    Private WithEvents timerFrissites As New System.Windows.Forms.Timer()
    Private currentTheme As ThemeManager.ThemeColors
    Private lvAdatok As ListView
    Private headerBox As RichTextBox
    Private statusLabel As Label
    Private ramBar As ProgressBar
    Private ramValueLabel As Label
    Private contextMenu As New ContextMenuStrip()
    Private exportBtn As New Button()
    Private Shared sortColumn As Integer = -1
    Private Shared sortOrder As SortOrder = SortOrder.None
    Private computer As LibreHardwareMonitor.Hardware.Computer
    Private formElrejtve As Boolean = False

    Private exportBtnPDF As Button



    Public Sub New(comp As LibreHardwareMonitor.Hardware.Computer)
        ' Ablak beállítások
        Me.DoubleBuffered = True
        Me.Text = "Az Ön gépének Rendszerinformációi"
        Me.Size = New Size(800, 740)
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.KeyPreview = True

        computer = comp
        ' === HACK: Szenzorok kényszerített inicializálása (biztonságos) ===
        Try
            SafeWarmUpSensors(computer)
        Catch ex As Exception
            Logger.LogSync("⚠️ Szenzor előmelegítés kivétel (FormRendszerInfo): " & ex.Message)
        End Try
        ' --- RichTextBox a fejlécnek ---
        headerBox = New RichTextBox() With {
    .Font = New System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Regular),
        .ReadOnly = True,
        .BorderStyle = BorderStyle.FixedSingle,
        .Dock = DockStyle.Fill,
        .BackColor = Color.White,
        .ForeColor = Color.Black
    }

        ' --- RAM Panel: felirat + érték + csík ---
        Dim ramPanel As New Panel() With {.Dock = DockStyle.Top, .Height = 32}

        Dim ramLabel = New Label() With {
    .Text = "RAM kihasználtság:",
    .Font = New System.Drawing.Font("Segoe UI", 9, System.Drawing.FontStyle.Bold),
        .Location = New Point(6, 7),
        .AutoSize = True
    }
        ramPanel.Controls.Add(ramLabel)

        ' Ezt osztályszintű mezőnek tedd, ha máshonnan is el akarod érni
        ramValueLabel = New Label() With {
    .Text = "0 %",
    .Font = New System.Drawing.Font("Segoe UI", 9, FontStyle.Bold),
    .Location = New Point(170, 7), ' → korábban 135 volt
    .AutoSize = True,
    .ForeColor = Color.FromArgb(40, 100, 40)
}
        ramPanel.Controls.Add(ramValueLabel)

        ramBar = New ProgressBar() With {
        .Location = New Point(210, 9),
        .Width = 340,
        .Height = 14,
        .Maximum = 100
    }
        ramPanel.Controls.Add(ramBar)

        ' --- ListView ---
        lvAdatok = New ListView() With {
        .View = View.Details,
        .FullRowSelect = True,
        .GridLines = True,
        .Dock = DockStyle.Fill
    }
        lvAdatok.Columns.Add("Hardver", 200)
        lvAdatok.Columns.Add("Szenzor", 200)
        lvAdatok.Columns.Add("Érték", 100)
        lvAdatok.Columns.Add("Típus", 100)
        AddHandler lvAdatok.ColumnClick, AddressOf lvAdatok_ColumnClick

        ' --- Kontextusmenü ---
        contextMenu = New ContextMenuStrip()
        contextMenu.Items.Add("Másolás vágólapra (kijelölt sor)", Nothing, AddressOf MasolasKijeloltSor)
        contextMenu.Items.Add("Összes sor másolása vágólapra", Nothing, AddressOf MasolasOsszesSor)
        contextMenu.Items.Add("Exportálás TXT-be", Nothing, AddressOf ExportalasTXTbe)
        contextMenu.Items.Add("Exportálás PDF-be", Nothing, AddressOf ExportalasPDFbe)
        lvAdatok.ContextMenuStrip = contextMenu

        ' --- Export gombok ---
        exportBtn = New Button() With {
        .Text = "Export TXT-be",
        .Dock = DockStyle.Fill,
        .Width = 110
    }
        AddHandler exportBtn.Click, AddressOf ExportalasTXTbe

        exportBtnPDF = New Button() With {
        .Text = "Export PDF-be",
        .Dock = DockStyle.Right,
        .Width = 120
    }
        AddHandler exportBtnPDF.Click, AddressOf ExportalasPDFbe

        ' --- Státuszsor ---
        statusLabel = New Label() With {
        .Text = "Tipp: Exportálás a jobb alsó gombbal vagy jobb egérgombbal a listán!",
        .Dock = DockStyle.Fill,
        .Font = New System.Drawing.Font("Segoe UI", 9, System.Drawing.FontStyle.Italic),
        .ForeColor = Color.Gray,
        .TextAlign = ContentAlignment.MiddleLeft
    }

        ' --- TopPanel: RAM + fejléc egymás alatt TableLayoutPanelben ---
        Dim topPanel As New TableLayoutPanel With {
    .Dock = DockStyle.Top,
    .RowCount = 2,
    .ColumnCount = 1,
    .Height = 170
}
        topPanel.RowStyles.Add(New RowStyle(SizeType.Absolute, 32))  ' RAM sáv fixen 32px
        topPanel.RowStyles.Add(New RowStyle(SizeType.Percent, 100))  ' headerBox tölti ki a többit
        topPanel.Controls.Add(ramPanel, 0, 0)
        topPanel.Controls.Add(headerBox, 0, 1)


        ' --- BottomPanel: státuszsor + export gombok (TableLayoutPanel) ---
        Dim bottomPanel As New TableLayoutPanel() With {
        .Dock = DockStyle.Bottom,
        .RowCount = 1,
        .ColumnCount = 3,
        .Height = 28
    }
        bottomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))     ' statusLabel
        bottomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120))    ' exportBtn
        bottomPanel.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 120))    ' exportBtnPDF
        bottomPanel.Controls.Add(statusLabel, 0, 0)
        bottomPanel.Controls.Add(exportBtn, 1, 0)
        bottomPanel.Controls.Add(exportBtnPDF, 2, 0)

        ' --- Fő layout ---
        Dim layout As New TableLayoutPanel()
        layout.Dock = DockStyle.Fill
        layout.RowCount = 3
        layout.ColumnCount = 1
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 170)) ' fejléc+rambar
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))  ' lista
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 28))  ' státuszsor+export
        layout.Controls.Add(topPanel, 0, 0)
        layout.Controls.Add(lvAdatok, 0, 1)
        layout.Controls.Add(bottomPanel, 0, 2)

        Me.Controls.Add(layout)

        ' Timer beállítása
        timerFrissites.Interval = 5000

        ' Téma alkalmazása
        ApplyTheme()
    End Sub

    Public Async Sub InditsdElManualisan()
        formElrejtve = False ' 💡 újra láthatóvá tettük, lehet frissíteni
        timerFrissites.Start()
        Await FrissitesAsync()
    End Sub

    Private Sub SafeWarmUpSensors(comp As LibreHardwareMonitor.Hardware.Computer)
        If comp Is Nothing Then Exit Sub
        If comp.Hardware Is Nothing OrElse comp.Hardware.Count = 0 Then Exit Sub
        For Each hw In comp.Hardware
            SafeUpdateHwRecursive(hw)
        Next
    End Sub

    Private Sub SafeUpdateHwRecursive(hw As LibreHardwareMonitor.Hardware.IHardware)
        If hw Is Nothing Then Exit Sub

        ' frissítés
        Try
            hw.Update()
        Catch ex As Exception
            Logger.Log("❌ LHM update hiba (prewarm): " & ex.Message & " | " & hw.Name & " (" & hw.HardwareType & ")")
        End Try

        ' szenzorok “felébresztése”
        If hw.Sensors IsNot Nothing Then
            For Each s In hw.Sensors
                Try
                    If s IsNot Nothing AndAlso s.Value.HasValue Then
                        ' VB-ben ne használd az egyedüli '_' azonosítót → "Identifier expected" hibát okozhat
                        Dim dummyValue As Double = s.Value.Value
                    End If
                Catch
                    ' egyedi szenzorhiba: lenyeljük
                End Try
            Next
        End If

        ' al-hardverek rekurzívan
        If hw.SubHardware IsNot Nothing Then
            For Each sh In hw.SubHardware
                SafeUpdateHwRecursive(sh)
            Next
        End If
    End Sub


    ' --- Téma támogatás ---
    Public Sub ApplyTheme()
        currentTheme = ThemeManager.GetCurrentTheme()
        Me.BackColor = currentTheme.BackColor
        Me.ForeColor = currentTheme.ForeColor
        headerBox.BackColor = currentTheme.PanelBackColor
        headerBox.ForeColor = currentTheme.ForeColor
        lvAdatok.BackColor = currentTheme.PanelBackColor
        lvAdatok.ForeColor = currentTheme.ForeColor
        lvAdatok.GridLines = True
        lvAdatok.BorderStyle = BorderStyle.FixedSingle
        statusLabel.BackColor = currentTheme.BackColor
        statusLabel.ForeColor = currentTheme.ForeColor
    End Sub

    ' --- Fő adatfrissítés ---
    Private Async Function FrissitesAsync() As Task
        If formElrejtve Then Return ' 💡 Ha a form rejtve van, ne frissíts semmit

        BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                              ctrl.Text = "Frissítés folyamatban..."
                                              ctrl.ForeColor = Color.SteelBlue
                                          End Sub)
        BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                              ctrl.Text = "Frissítés folyamatban..."
                                              ctrl.ForeColor = Color.SteelBlue
                                          End Sub)

        If computer Is Nothing OrElse computer.Hardware Is Nothing Then
            BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                                  ctrl.Text = "A hardverfigyelő nem inicializált."
                                                  ctrl.ForeColor = Color.Red
                                              End Sub)
            Return
        End If

        Dim result As (List(Of ListViewItem), String, Integer) = Nothing
        Try
            result = Await Task.Run(Function() GyujtsHardverAdatokat())
        Catch ex As Exception
            BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                                  ctrl.Text = "Hiba: " & ex.Message
                                                  ctrl.ForeColor = Color.Red
                                              End Sub)
            Return
        End Try

        If result.Item1 Is Nothing Then
            BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                                  ctrl.Text = "Nincs megjeleníthető adat."
                                                  ctrl.ForeColor = Color.Red
                                              End Sub)
            Return
        End If

        ' --- Lista frissítése ---
        BiztonsagosFrissites(lvAdatok, Sub(ctrl)
                                           ctrl.BeginUpdate()
                                           ctrl.Items.Clear()
                                           For Each item In result.Item1
                                               ctrl.Items.Add(item)
                                           Next
                                           ctrl.EndUpdate()
                                       End Sub)

        ' --- Fejléc (headerBox) frissítése ---
        BiztonsagosFrissites(headerBox, Sub(ctrl)
                                            ctrl.Text = If(result.Item2, String.Empty)
                                            ctrl.SelectionStart = 0
                                            ctrl.ScrollToCaret()
                                        End Sub)

        ' --- RAM progress bar ---
        Dim pct As Integer = result.Item3
        If pct < 0 Then pct = 0
        If pct > 100 Then pct = 100

        BiztonsagosFrissites(ramBar, Sub(ctrl)
                                         If ctrl.Minimum <> 0 Then ctrl.Minimum = 0
                                         If ctrl.Maximum <> 100 Then ctrl.Maximum = 100
                                         ctrl.Value = pct
                                     End Sub)

        BiztonsagosFrissites(ramValueLabel, Sub(ctrl)
                                                ctrl.Text = pct.ToString() & " %"
                                            End Sub)

        ' --- Frissítés ideje státusz ---
        BiztonsagosFrissites(statusLabel, Sub(ctrl)
                                              ctrl.Text = "Utoljára frissítve: " & DateTime.Now.ToString("HH:mm:ss")
                                              ctrl.ForeColor = Color.Gray
                                          End Sub)
    End Function



    Private Async Sub timerFrissites_Tick(sender As Object, e As EventArgs) Handles timerFrissites.Tick
        Await FrissitesAsync()
    End Sub

    ' --- Hardveradatok lekérése, plusz OS, RAM, drive info ---
    Private Function GyujtsHardverAdatokat() As (List(Of ListViewItem), String, Integer)
        Dim cpuNev As String = ""
        Dim alaplapNev As String = ""
        Dim gpuList As New List(Of String)()
        Dim localItems As New List(Of ListViewItem)
        Dim sb As New StringBuilder()
        Dim hibakSzama As Integer = 0

        ' Alaplapnév lekérdezése WMI-vel
        Try
            Dim searcher As New System.Management.ManagementObjectSearcher("SELECT * FROM Win32_BaseBoard")
            For Each mo As System.Management.ManagementObject In searcher.Get()
                alaplapNev = mo("Product").ToString()
                Exit For
            Next
        Catch
            alaplapNev = ""
        End Try

        If computer Is Nothing Then
            Logger.Log("⚠ LibreHardwareMonitor: 'computer' példány nincs inicializálva.")
            Return (localItems, "Hardver nem elérhető", 0)
        End If

        For Each hw In computer.Hardware
            If hw Is Nothing Then Continue For

            Try
                hw.Update()
            Catch ex As Exception
                hibakSzama += 1
                Continue For
            End Try

            If hw.HardwareType = HardwareType.Cpu Then
                cpuNev = hw.Name
            ElseIf hw.HardwareType = HardwareType.GpuNvidia OrElse hw.HardwareType = HardwareType.GpuAmd OrElse hw.HardwareType = HardwareType.GpuIntel Then
                gpuList.Add(hw.Name)
            End If

            If hw.Sensors Is Nothing Then Continue For

            For Each szenzor In hw.Sensors
                Try
                    If szenzor Is Nothing OrElse szenzor.Value Is Nothing Then Continue For
                    Dim ertek = szenzor.Value.Value

                    Dim item = New ListViewItem(hw.Name)
                    item.SubItems.Add(szenzor.Name)
                    item.SubItems.Add(FormatErtek(szenzor.SensorType, ertek))
                    item.SubItems.Add(szenzor.SensorType.ToString())

                    ' Hőmérséklet színezése
                    If szenzor.SensorType = SensorType.Temperature Then
                        If ertek >= 90 Then
                            item.BackColor = Color.Red
                        ElseIf ertek >= 75 Then
                            item.BackColor = Color.Orange
                        ElseIf ertek >= 60 Then
                            item.BackColor = If(currentTheme.BackColor.GetBrightness() < 0.5, Color.FromArgb(70, 70, 35), Color.LightYellow)
                        Else
                            item.BackColor = If(currentTheme.BackColor.GetBrightness() < 0.5, Color.FromArgb(40, 80, 40), Color.LightGreen)
                        End If
                    End If

                    localItems.Add(item)
                Catch ex As Exception
                    Logger.Log("⚠ Szenzorhiba: " & ex.Message)
                    Continue For
                End Try
            Next
        Next

        ' OS info + memória + GPU
        Try
            Dim regKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows NT\CurrentVersion")
            Dim productName = CStr(regKey.GetValue("ProductName", ""))
            Dim displayVersion = CStr(regKey.GetValue("DisplayVersion", ""))
            Dim buildNumber = CInt(regKey.GetValue("CurrentBuild", "0"))
            Dim ubr = regKey.GetValue("UBR", "0").ToString()
            Dim majorVersion As String = If(buildNumber >= 22000, "11", "10")

            Dim niceName = productName.Replace("Windows 10", "Windows " & majorVersion)
            If Not String.IsNullOrWhiteSpace(displayVersion) Then niceName &= " " & displayVersion
            Dim fullOsString = niceName & " (Microsoft Windows " & buildNumber & "." & ubr & ")"

            sb.AppendLine("🔷 Az Ön gépének adatai:")
            sb.AppendLine("• Operációs rendszer: " & fullOsString)
            sb.AppendLine("• Rendszerindítás ideje: " & DateTime.Now.AddMilliseconds(-Environment.TickCount).ToString("yyyy.MM.dd HH:mm"))
            If Not String.IsNullOrWhiteSpace(alaplapNev) Then sb.AppendLine("• Alaplap: " & alaplapNev)
            sb.AppendLine("• CPU: " & cpuNev)
            sb.AppendLine("• Memória: " & Math.Round(My.Computer.Info.TotalPhysicalMemory / 1024 / 1024 / 1024, 1) & " GB")
            sb.AppendLine("• Szabad RAM: " & Math.Round(My.Computer.Info.AvailablePhysicalMemory / 1024 / 1024 / 1024, 1) & " GB")

            Dim ramHasznalt = My.Computer.Info.TotalPhysicalMemory - My.Computer.Info.AvailablePhysicalMemory
            Dim ramPct As Integer = CInt(ramHasznalt / My.Computer.Info.TotalPhysicalMemory * 100)

            If gpuList.Count > 0 Then
                sb.AppendLine("• Videókártya:")
                For Each g In gpuList
                    sb.AppendLine("   - " & g)
                Next
            End If

            sb.AppendLine("• Meghajtók:")
            For Each d In DriveInfo.GetDrives()
                If d.IsReady Then
                    sb.AppendLine($"   - {d.Name.TrimEnd("\"c)}: {Math.Round(d.TotalSize / 1024 / 1024 / 1024, 1)} GB, {Math.Round(d.AvailableFreeSpace / 1024 / 1024 / 1024, 1)} GB szabad")
                End If
            Next

            Return (localItems, sb.ToString(), ramPct)

        Catch ex As Exception
            Logger.Log("⚠ OS info gyűjtés hiba: " & ex.Message)
            Return (localItems, "Hardveradatok részben hiányosak", 0)
        End Try
    End Function


    ' --- Érték formázó ---
    Private Function FormatErtek(tipus As SensorType, ertek As Double) As String
        Select Case tipus
            Case SensorType.Temperature
                Return ertek.ToString("0.0") & " °C"
            Case SensorType.Load
                Return ertek.ToString("0.0") & " %"
            Case SensorType.Clock
                Return ertek.ToString("0.0") & " MHz"
            Case SensorType.Voltage
                Return ertek.ToString("0.00") & " V"
            Case SensorType.Fan
                Return ertek.ToString("0") & " RPM"
            Case SensorType.Power
                Return ertek.ToString("0.0") & " W"
            Case SensorType.Data
                Return ertek.ToString("0.0") & " GB"
            Case Else
                Return ertek.ToString("0.0")
        End Select
    End Function

    ' --- Sorrend kattintás ---
    Private Sub lvAdatok_ColumnClick(sender As Object, e As ColumnClickEventArgs)
        If e.Column = sortColumn Then
            If sortOrder = SortOrder.Ascending Then
                sortOrder = SortOrder.Descending
            Else
                sortOrder = SortOrder.Ascending
            End If
        Else
            sortColumn = e.Column
            sortOrder = SortOrder.Ascending
        End If
        lvAdatok.ListViewItemSorter = New ListViewItemComparer(e.Column, sortOrder)
        lvAdatok.Sort()
    End Sub

    Private Class ListViewItemComparer
        Implements IComparer
        Private col As Integer
        Private order As SortOrder
        Public Sub New(column As Integer, sortOrder As SortOrder)
            col = column
            order = sortOrder
        End Sub
        Public Function Compare(x As Object, y As Object) As Integer Implements IComparer.Compare
            Dim itemX = CType(x, ListViewItem)
            Dim itemY = CType(y, ListViewItem)
            Dim result As Integer = String.Compare(itemX.SubItems(col).Text, itemY.SubItems(col).Text)
            If order = SortOrder.Descending Then result *= -1
            Return result
        End Function
    End Class

    ' --- Kontextusmenü: Másolás, Export ---
    Private Sub MasolasKijeloltSor(sender As Object, e As EventArgs)
        If lvAdatok.SelectedItems.Count > 0 Then
            Dim sb As New System.Text.StringBuilder()   ' ← EZ a jó névtér!
            For Each item As ListViewItem In lvAdatok.SelectedItems
                sb.AppendLine(String.Join(" | ",
                    item.SubItems.Cast(Of ListViewItem.ListViewSubItem)().
                        Select(Function(si) si.Text)))
            Next
            RunSTA(Sub() Clipboard.SetText(sb.ToString()))
            statusLabel.Text = "Kijelölt sor(ok) a vágólapra másoltuk."
        End If
    End Sub
    ' UI/STA biztosító helper – mindig a UI szálon futtatja az akciót
    Private Sub RunUISafe(action As Action)
        If Me.IsHandleCreated AndAlso Me.InvokeRequired Then
            Me.BeginInvoke(action)
        Else
            action()
        End If
    End Sub
    Private Sub MasolasOsszesSor(sender As Object, e As EventArgs)
        Dim sb As New System.Text.StringBuilder()       ' ← EZ a jó névtér!
        For Each item As ListViewItem In lvAdatok.Items
            sb.AppendLine(String.Join(" | ",
            item.SubItems.Cast(Of ListViewItem.ListViewSubItem)().
                Select(Function(si) si.Text)))
        Next
        RunUISafe(Sub() Clipboard.SetText(sb.ToString().Trim()))
        statusLabel.Text = "Összes sor vágólapra másolva."
    End Sub
    Private Async Sub ExportalasPDFbe(sender As Object, e As EventArgs)
        ' ha nem UI szál: visszadobjuk magunkat
        If Me.InvokeRequired Then
            BeginInvoke(Sub() ExportalasPDFbe(sender, e))
            Return
        End If

        Dim wasRunning As Boolean = (timerFrissites IsNot Nothing AndAlso timerFrissites.Enabled)
        If wasRunning Then timerFrissites.Stop()
        If exportBtnPDF IsNot Nothing Then exportBtnPDF.Enabled = False
        Me.UseWaitCursor = True

        Try
            ' ---- Fájl kiválasztása KÜLÖN STA SZÁLON ----
            Dim path As String = ShowSaveFileDialogSta(
            Sub(d)
                d.Title = "Rendszerinformációk mentése PDF-be"
                d.Filter = "PDF fájl (*.pdf)|*.pdf"
                d.RestoreDirectory = True
                d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                d.FileName = $"Rendszerinfo_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
            End Sub)

            If String.IsNullOrEmpty(path) Then Return

            ' ---- Snapshot + RAM% még UI-n ----
            Dim snap = MakeSnapshot()
            Dim totalRam = My.Computer.Info.TotalPhysicalMemory
            Dim freeRam = My.Computer.Info.AvailablePhysicalMemory
            Dim ramPct As Integer = If(totalRam > 0, CInt(Math.Round((totalRam - freeRam) / totalRam * 100)), 0)

            ' ---- PDF ÉPÍTÉS STA SZÁLON ----
            Await RunSafeExport(Of String)(
            Async Function(p As String) As Task
                Await RunSTAAsync(Sub() BuildPdf(p, snap, ramPct))
                BiztonsagosFrissites(statusLabel, Sub(c) c.Text = "PDF export sikeres: " & p)
            End Function,
            path)

        Catch ex As Exception
            BiztonsagosFrissites(statusLabel, Sub(c)
                                                  c.Text = "PDF export hiba: " & ex.Message
                                                  c.ForeColor = Color.Red
                                              End Sub)
            MessageBox.Show(Me, "PDF export hiba:" & vbCrLf & Unwrap(ex), "Export hiba",
                        MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If exportBtnPDF IsNot Nothing Then exportBtnPDF.Enabled = True
            If wasRunning Then timerFrissites.Start()
            Me.UseWaitCursor = False
        End Try
    End Sub

    Private Sub BuildPdf(path As String, snap As Object, ramPct As Integer)
        ' snap: a MakeSnapshot() által visszaadott típus (nálad SnapshotType)

        Dim doc As New iTextSharp.text.Document(iTextSharp.text.PageSize.A4, 36, 36, 40, 36)
        Using fs As New System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None)
            Dim writer = iTextSharp.text.pdf.PdfWriter.GetInstance(doc, fs)
            writer.CloseStream = True
            writer.SetFullCompression()
            writer.CompressionLevel = iTextSharp.text.pdf.PdfStream.BEST_COMPRESSION

            doc.Open()

            ' ---- FONT (beágyazott TTF, ha elérhető; különben Helvetica CP1250) ----
            ' --- FONT (Unicode, beágyazott TTF) ---
            Dim bf As iTextSharp.text.pdf.BaseFont
            Try
                ' A TTF legyen beágyazva: Build Action = Embedded Resource
                Dim ttf = GetEmbeddedBytes("NapTeamClient.Assets.NotoSans-Regular.ttf")
                bf = iTextSharp.text.pdf.BaseFont.CreateFont(
            "NotoSans-Regular",
            iTextSharp.text.pdf.BaseFont.IDENTITY_H,
            iTextSharp.text.pdf.BaseFont.EMBEDDED,
            True, ttf, Nothing)
            Catch
                ' Ritka fallback: ha nincs TTF, engedélyezzük a kódlapokat és esünk vissza
                System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance)
                bf = iTextSharp.text.pdf.BaseFont.CreateFont(
            iTextSharp.text.pdf.BaseFont.HELVETICA,
            iTextSharp.text.pdf.BaseFont.CP1250,
            iTextSharp.text.pdf.BaseFont.NOT_EMBEDDED)
            End Try

            Dim fHeader = New iTextSharp.text.Font(bf, 11, iTextSharp.text.Font.BOLD, iTextSharp.text.BaseColor.WHITE)
            Dim fBody = New iTextSharp.text.Font(bf, 10, iTextSharp.text.Font.NORMAL, iTextSharp.text.BaseColor.BLACK)
            Dim fRam = New iTextSharp.text.Font(bf, 12, iTextSharp.text.Font.BOLD, New iTextSharp.text.BaseColor(0, 100, 40))


            ' ---- FEJLÉC TÁBLA + LOGÓ ----
            Dim hdr = New iTextSharp.text.pdf.PdfPTable(2) With {.WidthPercentage = 100}
            hdr.SetWidths(New Single() {0.16F, 0.84F})

            Dim logoCell = New iTextSharp.text.pdf.PdfPCell() With {
            .Border = 0,
            .BackgroundColor = New iTextSharp.text.BaseColor(0, 100, 221),
            .HorizontalAlignment = iTextSharp.text.Element.ALIGN_CENTER,
            .VerticalAlignment = iTextSharp.text.Element.ALIGN_MIDDLE,
            .Padding = 6
        }
            Try
                Dim logoBytes = GetEmbeddedBytes("NapTeamClient.Assets.nap_team.png")
                Dim logoImg = iTextSharp.text.Image.GetInstance(logoBytes)
                logoImg.ScaleToFit(62, 62)
                logoCell.AddElement(logoImg)
            Catch
                ' nincs logó → üres cella
            End Try

            Dim fejlec As String =
            "NAP-TEAM SZERVIZ - Hardverdiagnosztikai riport" & vbCrLf &
            "Készítette: Nap-Team szerviz - Nehéz Attila Péter ev." & vbCrLf &
            "Web: www.nap-team.hu   Tel: +36 20 320 6357" & vbCrLf &
            "Program: NAP-TEAM Szervizasszisztens   Verzió: " &
            System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion & vbCrLf &
            "Generálva: " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

            Dim textCell = New iTextSharp.text.pdf.PdfPCell(New iTextSharp.text.Phrase(fejlec, fHeader)) With {
            .Border = 0,
            .BackgroundColor = New iTextSharp.text.BaseColor(0, 100, 221),
            .HorizontalAlignment = iTextSharp.text.Element.ALIGN_LEFT,
            .VerticalAlignment = iTextSharp.text.Element.ALIGN_MIDDLE,
            .PaddingTop = 8, .PaddingBottom = 8, .PaddingLeft = 10
        }

            hdr.AddCell(logoCell)
            hdr.AddCell(textCell)
            doc.Add(hdr)

            doc.Add(New iTextSharp.text.Paragraph(" "))
            doc.Add(New iTextSharp.text.Paragraph("RAM kihasználtság:     " & ramPct & " %", fRam))
            doc.Add(New iTextSharp.text.Paragraph(" "))

            ' ---- FEJLÉC-SZÖVEG A SNAPSHOTBÓL ----
            doc.Add(New iTextSharp.text.Paragraph(CStr(CallByName(snap, "Header", Microsoft.VisualBasic.CallType.Get)), fBody))
            doc.Add(New iTextSharp.text.Paragraph(" "))

            ' ---- TÁBLÁZAT (Hardver | Szenzor | Érték | Típus) ----
            Dim tbl = New iTextSharp.text.pdf.PdfPTable(4) With {
            .WidthPercentage = 100,
            .SplitLate = False,
            .SplitRows = True,
            .HeaderRows = 1
        }
            tbl.SetWidths(New Single() {0.28F, 0.36F, 0.2F, 0.16F})

            For Each h In {"Hardver", "Szenzor", "Érték", "Típus"}
                Dim hc = New iTextSharp.text.pdf.PdfPCell(New iTextSharp.text.Phrase(h, fBody)) With {
                .BackgroundColor = New iTextSharp.text.BaseColor(235, 235, 235)
            }
                tbl.AddCell(hc)
            Next

            Dim rows = DirectCast(CallByName(snap, "Rows", Microsoft.VisualBasic.CallType.Get), List(Of String()))
            For Each row In rows
                tbl.AddCell(New iTextSharp.text.Phrase(If(row(0), ""), fBody))
                tbl.AddCell(New iTextSharp.text.Phrase(If(row(1), ""), fBody))
                tbl.AddCell(New iTextSharp.text.Phrase(If(row(2), ""), fBody))
                tbl.AddCell(New iTextSharp.text.Phrase(If(row(3), ""), fBody))
            Next

            doc.Add(tbl)

            doc.Close()
            writer.Close()
        End Using
    End Sub
    Private Shared Function RunSTAAsync(action As Action) As Task
        Dim tcs As New TaskCompletionSource(Of Object)()
        Dim t As New Threading.Thread(Sub()
                                          Try
                                              action()
                                              tcs.SetResult(Nothing)
                                          Catch ex As Exception
                                              tcs.SetException(ex)
                                          End Try
                                      End Sub)
        t.IsBackground = True
        t.SetApartmentState(Threading.ApartmentState.STA)
        t.Start()
        Return tcs.Task
    End Function


    ' --- STA helper: garantálja, hogy a benne futó kód STA szálon fusson (COM/OLE dolgokhoz) ---
    Private Shared Sub RunSTA(action As Action)
        If action Is Nothing Then Return
        If Threading.Thread.CurrentThread.GetApartmentState() = Threading.ApartmentState.STA Then
            action()
        Else
            Dim t As New Threading.Thread(Sub() action())
            t.IsBackground = True
            t.SetApartmentState(Threading.ApartmentState.STA)
            t.Start()
            t.Join()
        End If
    End Sub

    ' --- UI thread helper: biztosítja, hogy UI vezérlőket UI-szálról olvassunk/írjunk ---
    Private Function OnUI(Of T)(fn As Func(Of T)) As T
        If Me.InvokeRequired Then
            Return CType(Me.Invoke(fn), T)
        Else
            Return fn()
        End If
    End Function

    Private Async Sub ExportalasTXTbe(sender As Object, e As EventArgs)
        ' timer leáll
        Dim wasRunning As Boolean = (timerFrissites IsNot Nothing AndAlso timerFrissites.Enabled)
        If wasRunning Then timerFrissites.Stop()

        Try
            ' UI-szálon készíts snapshotot a ListView-ból
            Dim snap = MakeSnapshot()
            Dim content As String = BuildTxtFromSnapshot(snap)

            ' Fájlnév bekérése KÜLÖN STA szálon, owner NÉLKÜL
            Dim path As String = ShowSaveFileDialogSta(
            Sub(d)
                d.Title = "Rendszerinformációk mentése TXT-be"
                d.Filter = "Szövegfájl (*.txt)|*.txt"
                d.RestoreDirectory = True
                d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                d.FileName = $"Rendszerinfo_{DateTime.Now:yyyyMMdd_HHmm}.txt"
            End Sub)

            If String.IsNullOrEmpty(path) Then Return

            ' Lemezírás háttérben
            Await RunSafeExport(Of String)(
            Async Function(p As String) As Task
                Await Task.Run(Sub() System.IO.File.WriteAllText(p, content, System.Text.Encoding.UTF8))

                BiztonsagosFrissites(statusLabel, Sub(c) c.Text = "Export sikeres: " & p)
            End Function,
            path)

        Catch ex As Exception
            BiztonsagosFrissites(statusLabel, Sub(c)
                                                  c.Text = "Export hiba: " & ex.Message
                                                  c.ForeColor = Color.Red
                                              End Sub)
            MessageBox.Show("TXT export hiba:" & vbCrLf & ex.ToString(), "Export hiba",
                        MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            If wasRunning Then timerFrissites.Start()
            Me.UseWaitCursor = False
        End Try
    End Sub
    Private Function BuildTxtFromSnapshot(snap As SnapshotType) As String
        Dim sb As New System.Text.StringBuilder()

        If snap Is Nothing Then Return ""
        sb.AppendLine(snap.Header.Trim())
        sb.AppendLine()
        sb.AppendLine("Élő szenzoradatok:")
        For Each row In snap.Rows
            sb.AppendLine(String.Join(" | ", row))
        Next

        Return sb.ToString()
    End Function



    ' --- Export belső DTO ---
    Private Class SnapshotType
        Public Header As String
        Public Rows As List(Of String())
        Public Sub New()
            Rows = New List(Of String())()
        End Sub
    End Class


    Private Function Unwrap(ex As Exception) As String
        Dim sb As New StringBuilder()
        Dim i = 0, cur = ex
        While cur IsNot Nothing AndAlso i < 6
            sb.AppendLine($"[{i}] {cur.GetType().Name}: {cur.Message}")
            cur = cur.InnerException : i += 1
        End While
        Return sb.ToString()
    End Function

    Private Function GetEmbeddedBytes(resourceName As String) As Byte()
        Using s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            If s Is Nothing Then Throw New FileNotFoundException("Hiányzó erőforrás: " & resourceName)
            Using ms As New MemoryStream()
                s.CopyTo(ms)
                Return ms.ToArray()
            End Using
        End Using
    End Function

    ' --- Életút ---
    Private Async Sub FormRendszerInfo_Shown(sender As Object, e As EventArgs) Handles Me.Shown
        If Not timerFrissites.Enabled Then
            timerFrissites.Interval = 5000
            timerFrissites.Start()
        End If
        Await FrissitesAsync()
        Task.Run(Sub() ModDiagnosztika.TrySendSystemProfile(computer))

    End Sub

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        If e.CloseReason = CloseReason.UserClosing Then
            e.Cancel = True
            formElrejtve = True
            Me.Hide()
            Return
        End If

        ' Teljes bezárás
        If timerFrissites IsNot Nothing Then
            timerFrissites.Stop()
            timerFrissites.Dispose()
            timerFrissites = Nothing
        End If
        MyBase.OnFormClosing(e)
    End Sub



    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then
            Me.Close()
        End If
        MyBase.OnKeyDown(e)
    End Sub

    ' Biztonságos vezérlőfrissítés bármilyen típushoz
    Private Sub BiztonsagosFrissites(Of T As Control)(ctrl As T, frissito As Action(Of T))
        If ctrl Is Nothing OrElse ctrl.IsDisposed OrElse Not ctrl.IsHandleCreated Then Return
        If ctrl.InvokeRequired Then
            Try
                ctrl.Invoke(Sub() frissito(ctrl))
            Catch ex As Exception
                Logger.Log("⚠ Invoke hiba: " & ex.Message)
            End Try
        Else
            Try
                frissito(ctrl)
            Catch ex As Exception
                Logger.Log("⚠ UI frissítés hiba: " & ex.Message)
            End Try
        End If
    End Sub
    ' Segéd: pillanatfelvétel az UI-ról (UI-szálon hívd!)
    Private Function MakeSnapshot() As SnapshotType
        Dim snap As New SnapshotType()

        ' --- Fejléc: itt azt rakj bele, amit ma a fejlécen mutatsz ---
        snap.Header =
        "Rendszerinformáció" & Environment.NewLine &
        "Program: " & System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion & Environment.NewLine &
        "Generálva: " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

        ' --- Sorok a ListView-ból (Hardver | Szenzor | Érték | Típus) ---
        If lvAdatok IsNot Nothing Then
            For Each it As ListViewItem In lvAdatok.Items
                Dim c0 As String = it.Text
                Dim c1 As String = If(it.SubItems.Count > 1, it.SubItems(1).Text, "")
                Dim c2 As String = If(it.SubItems.Count > 2, it.SubItems(2).Text, "")
                Dim c3 As String = If(it.SubItems.Count > 3, it.SubItems(3).Text, "")
                snap.Rows.Add(New String() {c0, c1, c2, c3})
            Next
        End If

        Return snap
    End Function


    Private Async Function RunSafeExport(Of T)(
     work As Func(Of String, Task),
     path As String) As Task

        Me.UseWaitCursor = True
        Dim oldText As String = statusLabel.Text
        Try
            statusLabel.Text = "Export folyamatban…"
            Await work(path)
            statusLabel.Text = "Export kész: " & path
        Catch ex As Exception
            statusLabel.Text = "Export hiba: " & ex.Message
            statusLabel.ForeColor = Color.Red
            Throw
        Finally
            Me.UseWaitCursor = False
        End Try
    End Function

    Private Function ShowSaveFileDialogSta(configure As Action(Of SaveFileDialog)) As String
        Dim chosen As String = Nothing
        Dim t As New Threading.Thread(
        Sub()
            Using dlg As New SaveFileDialog()
                If configure IsNot Nothing Then configure(dlg)
                If dlg.ShowDialog() = DialogResult.OK Then
                    chosen = dlg.FileName
                End If
            End Using
        End Sub)
        t.IsBackground = True
        t.SetApartmentState(Threading.ApartmentState.STA)
        t.Start()
        t.Join()
        Return chosen
    End Function


End Class
