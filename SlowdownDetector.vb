' SlowdownDetector.vb (váz)
Imports System.Diagnostics
Imports LibreHardwareMonitor.Hardware

Public Class SlowdownDetector
    Private ReadOnly cpuTotal As New PerformanceCounter("Processor", "% Processor Time", "_Total")
    Private ReadOnly memAvail As New PerformanceCounter("Memory", "Available MBytes")
    Private ReadOnly diskTime As New PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total")
    Private ReadOnly diskQueue As New PerformanceCounter("PhysicalDisk", "Avg. Disk Queue Length", "_Total")

    Private ReadOnly samplesCpu As New Queue(Of Single)
    Private ReadOnly samplesMem As New Queue(Of Single)
    Private ReadOnly samplesDisk As New Queue(Of Single)
    Private ReadOnly samplesQueue As New Queue(Of Single)

    Private lastAlert As DateTime = DateTime.MinValue
    Private Const SAMPLE_SEC = 5
    Private Const MAX_SAMPLES = 12 ' ≈ 60 mp
    Private lastSummary As DateTime = DateTime.MinValue
    Private ReadOnly timer As New System.Windows.Forms.Timer() With {.Interval = SAMPLE_SEC * 1000}

    Private summaryEveryMin As Integer = 30
    Private refractoryMin As Integer = 10


    Public Event OnSlowdownDetected(reason As String, details As String)

    Public Sub New()
        AddHandler timer.Tick, AddressOf TickMeasure
        cpuTotal.NextValue()
        diskTime.NextValue()
        diskQueue.NextValue()
        ReloadConfig() ' induláskor egyszer
    End Sub

    Public Sub Start()
        timer.Start()
    End Sub
    Public Sub [Stop]()
        timer.Stop()
    End Sub



    Private Function AvgVal(q As Queue(Of Single)) As Single
        If q Is Nothing OrElse q.Count = 0 Then Return 0.0F
        Dim s As Single = 0.0F
        For Each v As Single In q
            s += v
        Next
        Return s / q.Count
    End Function
    ' === Dinamikus beállítás olvasás (könnyű, hívhatjuk akár minden Tick-ben) ===
    Private Sub ReloadConfig()
        Try
            ' Fallback értékek, ha nincs kulcs
            Dim s = SettingsService.Beallitasok
            Dim newSummary = If(s?.SlowdownSummaryMinutes > 0, s.SlowdownSummaryMinutes, 30)
            Dim newRefr = If(s?.SlowdownRefractoryMinutes > 0, s.SlowdownRefractoryMinutes, 10)

            If newSummary <> summaryEveryMin OrElse newRefr <> refractoryMin Then
                summaryEveryMin = newSummary
                refractoryMin = newRefr
                Logger.Log($"⚙️ SlowdownDetector beállítások frissítve: Summary={summaryEveryMin} min, Refractory={refractoryMin} min")
            End If
        Catch
            ' ha bármi gond van, marad a cache-elt érték
        End Try
    End Sub

    Private Sub Enqueue(q As Queue(Of Single), v As Single)
        q.Enqueue(v)
        If q.Count > MAX_SAMPLES Then q.Dequeue()
    End Sub
    Private Function Avg(q As Queue(Of Single)) As Single
        If q.Count = 0 Then Return 0
        Return q.Average()
    End Function

    Private Sub TickMeasure(sender As Object, e As EventArgs)
        ' Olvassuk be dinamikusan a beállításokat (nagyon olcsó művelet)
        ReloadConfig()

        Dim cpu = cpuTotal.NextValue()
        Dim mem = memAvail.NextValue()
        Dim dsk = diskTime.NextValue()
        Dim que = diskQueue.NextValue()

        samplesCpu.Enqueue(cpu)
        If samplesCpu.Count > MAX_SAMPLES Then samplesCpu.Dequeue()
        samplesMem.Enqueue(mem)
        If samplesMem.Count > MAX_SAMPLES Then samplesMem.Dequeue()
        samplesDisk.Enqueue(dsk)
        If samplesDisk.Count > MAX_SAMPLES Then samplesDisk.Dequeue()
        samplesQueue.Enqueue(que)
        If samplesQueue.Count > MAX_SAMPLES Then samplesQueue.Dequeue()

        ' --- Összefoglaló log ritkán (dinamikus percben) ---
        Dim now = DateTime.Now
        If (now - lastSummary).TotalMinutes >= summaryEveryMin Then
            SlowdownAnnouncer.Announce(
     avgCpu:=Avg(samplesCpu),
     avgMemMB:=Avg(samplesMem),
     avgDisk:=Avg(samplesDisk),
     avgQ:=Avg(samplesQueue))

        End If

        ' --- Riasztás (anti-spam: dinamikus refrakter) ---
        If (now - lastAlert).TotalMinutes < refractoryMin Then Return

        Dim reasons As New List(Of String)
        If Avg(samplesCpu) > 85 AndAlso samplesCpu.Count >= 6 Then reasons.Add($"Magas CPU terhelés (átlag {Avg(samplesCpu):0}%)")
        If Avg(samplesMem) < 500 AndAlso samplesMem.Count >= 3 Then reasons.Add($"Kevés szabad memória (átlag {Avg(samplesMem):0} MB)")
        If (Avg(samplesDisk) > 80 OrElse Avg(samplesQueue) > 2) AndAlso samplesDisk.Count >= 4 Then
            reasons.Add($"Intenzív lemezhasználat (Disk {Avg(samplesDisk):0}%, Queue {Avg(samplesQueue):0.0})")
        End If

        If reasons.Count > 0 Then
            lastAlert = now
            Logger.Log("⚠️ Lassulás észlelve → " & String.Join(" | ", reasons))
            RaiseEvent OnSlowdownDetected("Rendszer lassulás észlelve", String.Join(" | ", reasons))
        End If
    End Sub
End Class
