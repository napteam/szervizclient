' --- SlowdownAnnouncer.vb (segédfüggvény, beteheted pl. UserLogService modul végére) ---
Module SlowdownAnnouncer
    Private lastPost As DateTime = DateTime.MinValue
    Private lastMsg As String = ""
    Private lastCpu As Double, lastMem As Double, lastDisk As Double, lastQ As Double

    ' Konfiguráció (szerver beállításokra támaszkodik, ha elérhető)
    Public Property RefractoryMinutes As Integer = Math.Max(1, SettingsService.Beallitasok.SlowdownRefractoryMinutes) ' pl. 10
    Public Property MinChangeCpuPct As Double = 5.0   ' csak akkor írjuk ki, ha ennyinél nagyobbat változott
    Public Property MinChangeMemMB As Double = 200.0  ' memória változás küszöb
    Public Property MinChangeDiskPct As Double = 3.0  ' lemez %
    Public Property MinChangeQ As Double = 0.1        ' queue

    Public Sub Announce(avgCpu As Double, avgMemMB As Double, avgDisk As Double, avgQ As Double)
        ' 0) Játék mód esetén NÉMA (ha be van kapcsolva a „mute” mód)
        If GameMode.IsGameLikely(TryGetCpuUsageSafe()) AndAlso avgCpu < 95 Then Exit Sub

        Dim now As DateTime = DateTime.Now
        Dim refractory As TimeSpan = TimeSpan.FromMinutes(RefractoryMinutes)

        ' 1) Ha túl gyakran jönne: csak akkor engedjük át, ha ÉRDEMIBEN változott
        Dim cpuDiff = Math.Abs(avgCpu - lastCpu)
        Dim memDiff = Math.Abs(avgMemMB - lastMem)
        Dim diskDiff = Math.Abs(avgDisk - lastDisk)
        Dim qDiff = Math.Abs(avgQ - lastQ)

        Dim changed As Boolean =
            cpuDiff >= MinChangeCpuPct OrElse
            memDiff >= MinChangeMemMB OrElse
            diskDiff >= MinChangeDiskPct OrElse
            qDiff >= MinChangeQ

        If (now - lastPost) < refractory AndAlso Not changed Then
            ' se idő, se változás → NEM írunk ki semmit
            Exit Sub
        End If

        ' 2) Üzenet összeállítás
        Dim msg = $"ℹ️ Lassulás átlagok | CPU={avgCpu:0.0}% | Mem={avgMemMB:0}MB | Disk={avgDisk:0.0}% | Q={avgQ:0.0}"

        ' 3) Duplázás ellen: ha teljesen ugyanaz, felesleges
        If msg = lastMsg AndAlso (now - lastPost) < refractory Then Exit Sub

        ' 4) Kimenet: belső log + UserLog (téma-színnel)
        UserLogService.DevTrace(msg)  ' technikai a fejlesztői logba
        UserLogService.UserInfo("✔ A rendszer figyelés alatt van – minden rendben.") ' 25+ mp ritkítás miatt nem spammel

        ' 5) Állapot mentése
        lastMsg = msg : lastPost = now
        lastCpu = avgCpu : lastMem = avgMemMB : lastDisk = avgDisk : lastQ = avgQ
        If avgCpu > 80 OrElse avgDisk > 80 OrElse avgQ >= 1 Then
            UserLogService.UserWarn("Nagy terhelést észleltünk – ha akadozik, zárj be pár programot.", force:=True)
        End If
    End Sub

    Private Function TryGetCpuUsageSafe() As Double
        Try
            Return TrayApp.Current?.GetCurrentCpuUsage()
        Catch
            Return 0
        End Try
    End Function
End Module
