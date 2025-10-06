Imports System.IO
Imports System.Threading
Imports System.Windows.Forms
Imports LibreHardwareMonitor.Hardware
Imports System.Linq
Imports System.Reflection
Imports System.Drawing
Imports LhmComputer = LibreHardwareMonitor.Hardware.Computer
Public Class TemperatureMonitor
    Private ReadOnly _computer As LibreHardwareMonitor.Hardware.Computer

    Private ReadOnly _trayIcon As NotifyIcon
    Private monitoringThread As Thread
    Private monitoring As Boolean = False

    Private temperatureHistory As New List(Of Tuple(Of DateTime, String, Double))
    Private Const MaxHistoryCount As Integer = 300
    Private tulMelegedettSzamlalo As Integer = 0
    Private wasHot As Boolean = False
    Private lastCpuAvgLogUtc As DateTime = DateTime.MinValue
    Private ReadOnly stopEvent As New ManualResetEvent(False)

    ' UI-invoker a háttérszálról felugró ablakhoz
    Private ReadOnly uiInvoker As New Control()

    ' Központi cooldown minden túlmelegedés-értesítéshez (NotifyForm)
    Private lastNotifyUtc As DateTime = DateTime.MinValue
    Private ReadOnly notifyCooldown As TimeSpan = TimeSpan.FromMinutes(2)

    Public Sub New(sharedComputer As Computer, sharedIcon As NotifyIcon)
        _computer = sharedComputer
        _trayIcon = sharedIcon
        uiInvoker.CreateControl() ' biztos UI handle az Invoke-hoz
    End Sub

    Private _gamerHeadroom As Boolean = False
    Public Sub SetGamerThermalHeadroom(enable As Boolean)
        _gamerHeadroom = enable
    End Sub

    Public Sub StartMonitoring()
        If monitoring Then Return
        monitoring = True
        stopEvent.Reset()
        monitoringThread = New Thread(AddressOf MonitorTemperatures) With {
            .IsBackground = True,
            .Name = "TemperatureMonitor"
        }
        monitoringThread.Start()
        Logger.Log("▶ TemperatureMonitor.StartMonitoring elindult")
    End Sub

    Public Sub StopMonitoring()
        If Not monitoring Then Return
        monitoring = False
        stopEvent.Set() ' jelezzük a futó ciklusnak

        Dim t = monitoringThread
        monitoringThread = Nothing

        If t IsNot Nothing AndAlso t.IsAlive Then
            If Not t.Join(1500) Then
                Logger.Log("⏱ TemperatureMonitor: szál nem állt le időben, megszakítjuk a várakozást.")
                Try : t.Interrupt() : Catch : End Try
            End If
        End If

        Logger.Log("⏹ TemperatureMonitor.StopMonitoring befejezve")
    End Sub

    Private Sub MonitorTemperatures()
        Logger.LogSync("▶ Hőmérsékletfigyelés elindult (TemperatureMonitor)")
        Dim ciklusSzamlalo As Integer = 0
        Const HOM_TULSOKSZOR As Integer = 3

        Try
            While monitoring
                If stopEvent.WaitOne(0) Then Exit While

                ciklusSzamlalo += 1
                Dim mostLogolunk As Boolean = (ciklusSzamlalo = 1 OrElse ciklusSzamlalo Mod 25 = 0)

                Dim compRef As Computer = If(_computer, LhmHost.Computer)
                If mostLogolunk Then
                    Logger.LogSync($"🧪 Monitor ciklus – compRef IsNothing: {compRef Is Nothing}, Hardware darabszám: {If(compRef?.Hardware?.Count, -1)}")
                End If

                ' Ha nincs LHM példány, CPU-terhelés alapján várunk
                If compRef Is Nothing Then
                    Logger.LogSync("❌ TemperatureMonitor: nincs elérhető LHM példány (_computer és Host.Current is Nothing)")
                    Dim delayMs As Integer = 5000
                    Try
                        Dim cpuLoad As Single = TrayApp.Current?.GetCurrentCpuUsage()
                        If cpuLoad > 70 Then
                            delayMs = 15000
                        ElseIf cpuLoad > 40 Then
                            delayMs = 10000
                        Else
                            delayMs = 5000
                        End If
                        If mostLogolunk Then
                            Logger.LogSync($"🌡 CPU terheltség alapján ciklushossz: {delayMs} ms (CPU: {cpuLoad:0.0}%)")
                            UserLogService.Update($"🧠 CPU terhelés: {cpuLoad:0.0}%", Color.LightBlue)
                        End If
                    Catch ex As Exception
                        Logger.Log($"⚠ CPU terheltség lekérési hiba (TemperatureMonitor adaptív várakozás): {ex.Message}")
                    End Try

                    If stopEvent.WaitOne(delayMs) Then Exit While
                    Continue While
                End If

                Dim readings As New List(Of Tuple(Of String, HardwareType, String, Double))()

                If stopEvent.WaitOne(0) Then Exit While

                If Not HardwareSync.TryEnterLhmGate(0) Then
                    If mostLogolunk Then Logger.LogSync("🟡 LHM kapu foglalt – monitor ciklus átengedve (kímélés)")
                    If stopEvent.WaitOne(2000) Then Exit While
                    Continue While
                End If

                Try
                    SyncLock HardwareSync.LhmLock
                        If compRef.Hardware Is Nothing OrElse compRef.Hardware.Count = 0 Then
                            If mostLogolunk Then Logger.LogSync("⚠ TemperatureMonitor: nincs elérhető hardverelem (Hardware üres)")
                        Else
                            Dim CollectTemps As Action(Of IHardware) = Nothing
                            CollectTemps = Sub(node As IHardware)
                                               If node Is Nothing Then Exit Sub
                                               If stopEvent.WaitOne(0) Then Exit Sub
                                               Try
                                                   node.Update()
                                               Catch ex As Exception
                                                   Logger.LogSync($"❌ LHM hiba frissítés közben: {ex.Message} | Hardver: {node.Name} ({node.HardwareType})")
                                                   Exit Sub
                                               End Try

                                               If node.Sensors IsNot Nothing Then
                                                   For Each sensor As ISensor In node.Sensors
                                                       If stopEvent.WaitOne(0) Then Exit For
                                                       If sensor Is Nothing Then Continue For
                                                       If sensor.SensorType <> SensorType.Temperature Then Continue For
                                                       If Not sensor.Value.HasValue Then Continue For

                                                       If mostLogolunk AndAlso node.HardwareType = HardwareType.Cpu Then
                                                           Dim n As String = If(sensor?.Name, String.Empty)
                                                           Dim isDistance = n.IndexOf("distance", StringComparison.OrdinalIgnoreCase) >= 0
                                                           Dim isCoreMax = n.IndexOf("core max", StringComparison.OrdinalIgnoreCase) >= 0
                                                           Dim isCoreAvg = n.IndexOf("core average", StringComparison.OrdinalIgnoreCase) >= 0
                                                           Dim isPackage = n.IndexOf("package", StringComparison.OrdinalIgnoreCase) >= 0
                                                           If Not isDistance AndAlso (isCoreMax OrElse isCoreAvg OrElse isPackage) Then
                                                               Logger.LogSync($"📈 {sensor.Name}: {sensor.Value.Value:0.0} °C")
                                                           End If
                                                       End If

                                                       readings.Add(Tuple.Create(node.Name, node.HardwareType, sensor.Name, CDbl(sensor.Value.Value)))
                                                   Next
                                               End If

                                               If node.SubHardware IsNot Nothing Then
                                                   For Each ch As IHardware In node.SubHardware
                                                       If stopEvent.WaitOne(0) Then Exit For
                                                       CollectTemps(ch)
                                                   Next
                                               End If
                                           End Sub

                            For Each hw As IHardware In compRef.Hardware
                                If stopEvent.WaitOne(0) Then Exit For
                                CollectTemps(hw)
                            Next
                        End If
                    End SyncLock
                Catch ex As Exception
                    Logger.LogSync("❌ LHM olvasási hiba (MonitorTemperatures): " & ex.Message)
                Finally
                    HardwareSync.ExitLhmGate()
                End Try

                If mostLogolunk Then Logger.LogSync($"ℹ️ TemperatureMonitor ciklus végén readings.Count = {readings.Count}")

                ' Történet
                If readings.Count > 0 Then
                    Dim nowTs = DateTime.Now
                    SyncLock temperatureHistory
                        For Each r In readings
                            temperatureHistory.Add(Tuple.Create(nowTs, r.Item3, r.Item4))
                        Next
                        If temperatureHistory.Count > MaxHistoryCount Then
                            Dim over = temperatureHistory.Count - MaxHistoryCount
                            If over > 0 AndAlso over <= temperatureHistory.Count Then
                                temperatureHistory.RemoveRange(0, over)
                            End If
                        End If
                    End SyncLock
                End If

                ' 60 mp-enként CPU átlag log
                If readings.Count > 0 Then
                    Dim nowUtc = DateTime.UtcNow
                    If (nowUtc - lastCpuAvgLogUtc).TotalSeconds >= 60 Then
                        Dim coreAvg = readings.
                            Where(Function(t) t.Item2 = HardwareType.Cpu AndAlso t.Item3 IsNot Nothing AndAlso t.Item3.IndexOf("Core Average", StringComparison.OrdinalIgnoreCase) >= 0).
                            Select(Function(t) t.Item4).
                            Cast(Of Double?)().
                            FirstOrDefault()

                        Dim avgToLog As Double?
                        If coreAvg.HasValue Then
                            avgToLog = coreAvg.Value
                        Else
                            Dim cpuAvgList = readings.
                                Where(Function(t) t.Item2 = HardwareType.Cpu AndAlso t.Item3 IsNot Nothing AndAlso t.Item3.IndexOf("Distance", StringComparison.OrdinalIgnoreCase) < 0 AndAlso t.Item3.IndexOf("Package", StringComparison.OrdinalIgnoreCase) < 0).
                                Select(Function(t) t.Item4).
                                ToList()
                            If cpuAvgList.Count > 0 Then avgToLog = cpuAvgList.Average()
                        End If

                        If avgToLog.HasValue Then
                            Logger.LogSync($"🌡 CPU átlaghőmérséklet (1p): {avgToLog.Value:0.0} °C")
                            Try : UserLogService.Update($"🌡 CPU átlag: {avgToLog.Value:0.0} °C", Color.LightBlue) : Catch : End Try
                            lastCpuAvgLogUtc = nowUtc
                        End If
                    End If
                End If

                ' Információs log (max érték preferálva)
                If mostLogolunk AndAlso readings.Count > 0 Then
                    Dim cpuReadings = readings.Where(Function(t) t.Item2 = HardwareType.Cpu).ToList()
                    Dim prefer = cpuReadings.Where(Function(t) t.Item3.ToLower().Contains("core max")).ToList()
                    If prefer.Count = 0 Then prefer = cpuReadings.Where(Function(t) t.Item3.ToLower().Contains("package")).ToList()
                    If prefer.Count = 0 Then prefer = cpuReadings

                    For Each r In prefer.Take(3)
                        If r.Item4 >= 70 Then
                            Logger.LogSync($"🌡 {r.Item1} | {r.Item3}: {r.Item4:0.0} °C")
                        End If
                    Next

                    Dim maxCpu = prefer.Select(Function(t) t.Item4).DefaultIfEmpty().Max()
                    If maxCpu > 0 Then
                        UserLogService.Update($"🌡 CPU hőmérséklet: {maxCpu:0.0} °C", Color.LightBlue)
                    End If
                End If

                ' --- Túlmelegedés logika ---
                Dim maxCpuVal As Double = Double.NaN
                Dim cpuReadVals = readings.Where(Function(t) t.Item2 = HardwareType.Cpu).Select(Function(t) t.Item4).ToList()
                If cpuReadVals.Count > 0 Then maxCpuVal = cpuReadVals.Max()

                ' Dinamikus küszöbök
                Dim limitWarn As Double = If(_gamerHeadroom, 99.0, 85.0)   ' gamer: 99, normál: 85
                Dim limitCool As Double = limitWarn - If(_gamerHeadroom, 2.0, 5.0)

                ' számláló
                If Not Double.IsNaN(maxCpuVal) AndAlso maxCpuVal >= limitWarn Then
                    tulMelegedettSzamlalo += 1
                Else
                    tulMelegedettSzamlalo = 0
                End If

                If tulMelegedettSzamlalo >= HOM_TULSOKSZOR Then
                    If Not wasHot Then wasHot = True

                    ' >>> csak a NotifyForm (központi cooldownnal) <<<
                    ShowOverheatWarning($"⚠ CPU túlmelegedés: {maxCpuVal:0.0} °C")
                Else
                    ' Visszahűlés hiszterézissel
                    If wasHot AndAlso Not Double.IsNaN(maxCpuVal) AndAlso maxCpuVal < limitCool Then
                        wasHot = False
                    End If
                End If

                If stopEvent.WaitOne(5000) Then Exit While
            End While

        Catch ex As Threading.ThreadInterruptedException
            ' csendes kilépés
        Catch ex As Exception
            Logger.LogSync("❌ TemperatureMonitor végzetes hiba: " & ex.ToString())
        End Try
    End Sub

    ' Csak a dashboard státusz frissítéséhez hagytam meg (jelenleg nem hívjuk értesítéshez)
    Private Sub UpdateDashboardStatus(msg As String, severe As Boolean)
        Try
            Dim app = TrayApp.Current
            If app Is Nothing Then Return
            Dim mi = app.GetType().GetMethod("UpdateDashboardWarning", BindingFlags.Instance Or BindingFlags.NonPublic)
            If mi IsNot Nothing Then
                mi.Invoke(app, New Object() {msg, severe})
            End If
        Catch ex As Exception
            Logger.Log($"⚠ UpdateDashboardStatus hiba: {ex.Message}")
        End Try
    End Sub

    Private Sub ShowOverheatWarning(msg As String)
        Dim nowUtc = DateTime.UtcNow
        SyncLock Me
            If (nowUtc - lastNotifyUtc) < notifyCooldown Then
                Logger.Log("ℹ️ Túlmelegedés észlelve, de cooldown aktív – értesítés nem ismétlődik.")
                Exit Sub
            End If
            lastNotifyUtc = nowUtc
        End SyncLock

        Logger.Log("⚠ [Figyelmeztetés] " & msg)

        Try
            If uiInvoker.IsHandleCreated Then
                uiInvoker.BeginInvoke(
                    Sub()
                        Dim nf As New NotifyForm(msg)
                        nf.ShowNotification()
                    End Sub)
            Else
                ShowTrayNotification(msg) ' fallback
            End If
        Catch
            ShowTrayNotification(msg)
        End Try
    End Sub

    Private Sub ShowTrayNotification(uzenet As String)
        Try
            If _trayIcon IsNot Nothing AndAlso _trayIcon.Visible Then
                _trayIcon.BalloonTipTitle = "NAP-TEAM Szervizfigyelő"
                _trayIcon.BalloonTipText = uzenet
                _trayIcon.BalloonTipIcon = ToolTipIcon.Warning
                _trayIcon.ShowBalloonTip(5000)
            Else
                Logger.LogSync("🔔 (Tray nincs/lemaradt) " & uzenet)
            End If
        Catch ex As Exception
            Logger.LogSync("❌ Buborék megjelenítési hiba: " & ex.ToString())
        End Try
    End Sub
End Class
