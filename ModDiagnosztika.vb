Imports System.IO
Imports System.Text
Imports System.Management
Imports System.Security.Cryptography
Imports System.Net
Imports LibreHardwareMonitor.Hardware
Imports iTextSharp.text
Imports iTextSharp.text.pdf
Imports Newtonsoft.Json
Imports System.Windows.Forms.DataVisualization.Charting
Imports IO = System.IO
Public Module ModDiagnosztika
    Private Const SEND_SYSINFO_LEGACY As Boolean = False
    ' === Állandó számlálók: csak akkor jelezzen, ha a probléma többször vagy tartósan fennáll ===
    Private cpuMelegSzamlalo As Integer = 0
    Private gpuMelegSzamlalo As Integer = 0
    Private ramTulterheltSzamlalo As Integer = 0
    Private tarhelyFigyelmeztetesSzamlalo As Integer = 0
    Private smartFigySzamlalo As Integer = 0
    Private ventiFigySzamlalo As Integer = 0

    ' === Utolsó figyelmeztetés ideje (percben vizsgáljuk, hogy ne spammeljen) ===
    Private lastCpuWarnTime As DateTime = DateTime.MinValue
    Private lastGpuWarnTime As DateTime = DateTime.MinValue
    Private lastRamWarnTime As DateTime = DateTime.MinValue
    Private lastTarhelyWarnTime As DateTime = DateTime.MinValue
    Private lastSmartWarnTime As DateTime = DateTime.MinValue
    Private lastVentiWarnTime As DateTime = DateTime.MinValue
    Public Class DiagnosztikaEredmeny
        Public Property StatuszSzoveg As String
        Public Property Hibak As List(Of String)
        Public Property Figyelmeztetesek As List(Of String)
        Public Property Javaslatok As List(Of String)
        Public Property TeljesRiport As String
        Public Property KritikusHibaHashLista As List(Of String) ' szerverre küldéshez


    End Class

    Private ReadOnly localFile As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "diagnosztika_kritikus_hibak.json")
    Private ReadOnly szerverUrl As String = "https://www.nap-team.hu/szerviz-api/diagnosztika_hibak.php"
    Private hibakKuldesNaplo As New Dictionary(Of String, DateTime)


    ' === Telemetria: rendszerprofil szerverre ===
    Private ReadOnly sysinfoUrl As String = "https://www.nap-team.hu/szerviz-api/rendszerinfo.php"
    Private ReadOnly sysinfoStateFile As String =
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                 "NapTeamClient", "sysinfo_state.json")

    Public Class DriveLite
        Public Property Name As String
        Public Property Type As String
        Public Property Format As String
        Public Property TotalGB As Double
        Public Property FreeGB As Double
    End Class

    Public Class SystemProfile
        Public Property Version As Integer = 1
        Public Property TimestampUtc As String
        Public Property AppVersion As String
        Public Property DeviceId As String     ' SHA256(MachineGuid+MAC)
        Public Property MacMasked As String    ' XX:XX:..:YY (maszkolt)
        Public Property OS As String
        Public Property UptimeMinutes As Long
        Public Property Motherboard As String
        Public Property Cpu As String
        Public Property Gpus As List(Of String)
        Public Property TotalRamMB As Long
        Public Property Drives As List(Of DriveLite)
    End Class

    Private Class SysinfoState
        Public Property LastHash As String
        Public Property LastSentUtc As DateTime
    End Class

    Private Function ReadMachineGuid() As String
        Try
            Using rk = Microsoft.Win32.Registry.LocalMachine.
            OpenSubKey("SOFTWARE\Microsoft\Cryptography", False)
                Return CStr(rk.GetValue("MachineGuid", ""))
            End Using
        Catch
            Return ""
        End Try
    End Function

    Private Function MaskMac(mac As String) As String
        ' 12 hex → XX:XX:..:YY
        mac = mac.Replace("-", "").Replace(":", "")
        If mac.Length <> 12 Then Return ""
        Return mac.Substring(0, 2) & ":" & mac.Substring(2, 2) & ":**:**:**:" & mac.Substring(10, 2)
    End Function

    Private Function MakeDeviceId(mac As String) As String
        Dim mg = ReadMachineGuid()
        Return Sha256((mg & "|" & mac).ToLowerInvariant())
    End Function

    Public Function CollectSystemProfile(comp As Computer) As SystemProfile
        Dim prof As New SystemProfile()
        prof.TimestampUtc = DateTime.UtcNow.ToString("s")
        prof.AppVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion

        ' OS + uptime
        Try
            Dim reg = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows NT\CurrentVersion")
            Dim productName = CStr(reg.GetValue("ProductName", "Windows"))
            Dim displayVersion = CStr(reg.GetValue("DisplayVersion", ""))
            Dim build = CStr(reg.GetValue("CurrentBuild", "")) & "." & reg.GetValue("UBR", "0").ToString()
            prof.OS = productName & If(displayVersion <> "", " " & displayVersion, "") & $" (build {build})"
        Catch
            prof.OS = Environment.OSVersion.ToString()
        End Try
        Try
            prof.UptimeMinutes = CLng(Environment.TickCount64 \ 1000 \ 60)
        Catch
            prof.UptimeMinutes = 0
        End Try

        ' Azonosítók
        Dim mac = TryGetMacAddress()
        prof.DeviceId = MakeDeviceId(mac)
        prof.MacMasked = MaskMac(mac)

        ' Alaplap
        Try
            Dim q As New System.Management.ManagementObjectSearcher("SELECT Product FROM Win32_BaseBoard")
            For Each mo As System.Management.ManagementObject In q.Get()
                prof.Motherboard = CStr(mo("Product"))
                Exit For
            Next
        Catch
            prof.Motherboard = ""
        End Try

        ' CPU / GPU-k (csak nevek, szenzorolvasás nem kell)
        Dim cpu As String = ""
        Dim gpus As New List(Of String)
        Try
            If comp IsNot Nothing Then
                SyncLock HardwareSync.LhmLock
                    For Each hw In comp.Hardware
                        If hw.HardwareType = HardwareType.Cpu Then cpu = hw.Name
                        If hw.HardwareType = HardwareType.GpuAmd OrElse
                       hw.HardwareType = HardwareType.GpuNvidia OrElse
                       hw.HardwareType = HardwareType.GpuIntel Then
                            gpus.Add(hw.Name)
                        End If
                    Next
                End SyncLock
            End If
        Catch
        End Try
        prof.Cpu = cpu
        prof.Gpus = gpus

        ' RAM összesen
        Try
            prof.TotalRamMB = CLng(My.Computer.Info.TotalPhysicalMemory \ 1024 \ 1024)
        Catch
            prof.TotalRamMB = 0
        End Try

        ' Meghajtók
        prof.Drives = New List(Of DriveLite)
        Try
            For Each d In IO.DriveInfo.GetDrives()
                If d.IsReady Then
                    prof.Drives.Add(New DriveLite With {
                    .Name = d.Name.TrimEnd("\"c),
                    .Type = d.DriveType.ToString(),
                    .Format = d.DriveFormat,
                    .TotalGB = Math.Round(d.TotalSize / 1024.0 / 1024 / 1024, 1),
                    .FreeGB = Math.Round(d.AvailableFreeSpace / 1024.0 / 1024 / 1024, 1)
                })
                End If
            Next
        Catch
        End Try

        Return prof
    End Function

    Private Function HardwareFingerprint(p As SystemProfile) As String
        ' Csak a HW-lényeg: alaplap+CPU+GPU lista+RAM+drive jelleg
        Dim sb As New Text.StringBuilder()
        sb.AppendLine(p.Motherboard)
        sb.AppendLine(p.Cpu)
        sb.AppendLine(String.Join("|", p.Gpus))
        sb.AppendLine(p.TotalRamMB.ToString())
        If p.Drives IsNot Nothing Then
            For Each d In p.Drives.OrderBy(Function(x) x.Name)
                sb.AppendLine($"{d.Type}:{d.Format}:{Math.Round(d.TotalGB)}")
            Next
        End If
        Return Sha256(sb.ToString())
    End Function

    Public Sub TrySendSystemProfile(comp As Computer, Optional force As Boolean = False)
        If Not SEND_SYSINFO_LEGACY Then
            Logger.Log("ℹ️ SysInfo (legacy) kikapcsolva – ModSystemProfile használatos.")
            Exit Sub
        End If
        Try
            Dim p = CollectSystemProfile(comp)
            Dim hwHash = HardwareFingerprint(p)

            ' állapot betöltés
            Dim state As New SysinfoState With {.LastHash = "", .LastSentUtc = DateTime.MinValue}
            Try
                If IO.File.Exists(sysinfoStateFile) Then
                    state = JsonConvert.DeserializeObject(Of SysinfoState)(IO.File.ReadAllText(sysinfoStateFile))
                End If
            Catch
            End Try

            Dim age = If(state.LastSentUtc = DateTime.MinValue, TimeSpan.MaxValue, DateTime.UtcNow - state.LastSentUtc)
            Dim shouldSend As Boolean = force OrElse (state.LastHash <> hwHash) OrElse (age > TimeSpan.FromDays(1))

            If Not shouldSend Then
                Logger.Log("ℹ️ SysInfo: nincs változás / 24 órán belül, nem küldünk.")
                Return
            End If

            ' küldés
            Dim payload = JsonConvert.SerializeObject(p)
            Dim req = DirectCast(Net.WebRequest.Create(sysinfoUrl), Net.HttpWebRequest)
            req.Method = "POST"
            req.ContentType = "application/json; charset=utf-8"
            req.Timeout = 5000

            Dim bytes = Text.Encoding.UTF8.GetBytes(payload)
            Using st = req.GetRequestStream()
                st.Write(bytes, 0, bytes.Length)
            End Using
            Using resp = DirectCast(req.GetResponse(), Net.HttpWebResponse)
                Logger.Log("✔ SysInfo elküldve: " & resp.StatusCode.ToString())
            End Using

            ' állapot mentése
            Try
                Dim dir = IO.Path.GetDirectoryName(sysinfoStateFile)
                If Not IO.Directory.Exists(dir) Then IO.Directory.CreateDirectory(dir)
                IO.File.WriteAllText(sysinfoStateFile,
                JsonConvert.SerializeObject(New SysinfoState With {.LastHash = hwHash, .LastSentUtc = DateTime.UtcNow}))
            Catch
            End Try

        Catch ex As Exception
            Logger.Log("⚠ SysInfo küldés hiba: " & ex.Message)
        End Try
    End Sub




    Public Function FuttassDiagnosztikat(
    comp As Computer,
    Optional mac As String = "",
    Optional pauseTemp As Action = Nothing,
    Optional resumeTemp As Action = Nothing
) As DiagnosztikaEredmeny

        ' Jelöljük: diagnosztika fut
        HardwareSync.MarkDiagStart()

        ' Próbáljuk meg kivenni a "kaput": ha nem sikerül, LHM szenzorokat kihagyjuk
        Dim tookGate As Boolean = HardwareSync.TryEnterLhmGate(5000)
        If Not tookGate Then
            Logger.Log("⚠ Diagnosztika: LHM kapu foglalt → részletes szenzorolvasás kihagyva ebben a körben.")
        End If

        ' Hőmérséklet-monitor pauzálása a diag idejére (ha van)
        Dim didPause As Boolean = False
        Try
            If pauseTemp IsNot Nothing Then
                Try
                    pauseTemp()
                    didPause = True
                    Logger.Log("⏸ Hőmérsékletfigyelő leállítva diagnosztika idejére.")
                Catch ex As Exception
                    Logger.Log("⚠ Timer leállítás hiba: " & ex.Message)
                End Try
            End If

            Dim eredmeny As New DiagnosztikaEredmeny With {
            .Hibak = New List(Of String)(),
            .Figyelmeztetesek = New List(Of String)(),
            .Javaslatok = New List(Of String)(),
            .KritikusHibaHashLista = New List(Of String)()
        }

            '-------------------- DIAG TÖRZS KEZDETE --------------------
            Dim sb As New StringBuilder()
            sb.AppendLine("----- Hardverdiagnosztika Riport -----")
            sb.AppendLine($"Időpont: {DateTime.Now:yyyy.MM.dd. HH:mm:ss}")
            sb.AppendLine($"Felhasználó: {Environment.UserName}, Gép: {Environment.MachineName}")
            If Not String.IsNullOrWhiteSpace(mac) Then sb.AppendLine($"MAC: {mac}")

            ' OS / uptime
            Try
                Dim osVer = Environment.OSVersion.ToString()
                Dim uptMin As Double = 0
                Try : uptMin = Environment.TickCount64 / 1000 / 60 : Catch : End Try
                sb.AppendLine($"Windows verzió: {osVer} | Uptime: {uptMin:N0} perc")
            Catch : End Try

            ' 1) CPU hőmérséklet (csak ha kaptunk kaput)
            Dim cpuTemp As Double? = Nothing
            If tookGate Then
                Try
                    SyncLock HardwareSync.LhmLock
                        cpuTemp = EllenorizCpuHomerseklet(comp)
                    End SyncLock
                Catch ex As Exception
                    Logger.Log("⚠ CPU hőmérséklet olvasási hiba (LHM): " & ex.Message)
                End Try
            End If

            If cpuTemp.HasValue Then
                If cpuTemp > 90 Then cpuMelegSzamlalo += 1 Else cpuMelegSzamlalo = 0
                If cpuMelegSzamlalo >= 3 AndAlso (DateTime.Now - lastCpuWarnTime).TotalMinutes >= 10 Then
                    eredmeny.Hibak.Add($"A processzor hőmérséklete tartósan túl magas: {cpuTemp:0.0} °C.")
                    eredmeny.Javaslatok.Add("Azonnal ajánlott a gépet átvizsgáltatni, tisztítani!")
                    lastCpuWarnTime = DateTime.Now
                End If
                sb.AppendLine($"CPU átlaghőmérséklet: {cpuTemp:0.0} °C")
            Else
                If Not tookGate Then
                    sb.AppendLine("CPU hőmérséklet: kihagyva (LHM kapu foglalt).")
                Else
                    Dim msg = "Nem sikerült leolvasni a processzor hőmérsékletét."
                    If Not eredmeny.Figyelmeztetesek.Contains(msg) Then eredmeny.Figyelmeztetesek.Add(msg)
                    sb.AppendLine("CPU hőmérséklet nem olvasható.")
                End If
            End If

            ' 2) GPU hőmérséklet (csak ha kaptunk kaput)
            Dim gpuTemp As Double? = Nothing
            If tookGate Then
                Try
                    SyncLock HardwareSync.LhmLock
                        gpuTemp = EllenorizGpuHomerseklet(comp)
                    End SyncLock
                Catch ex As Exception
                    Logger.Log("⚠ GPU hőmérséklet olvasási hiba (LHM): " & ex.Message)
                End Try
            End If

            If gpuTemp.HasValue Then
                If gpuTemp > 90 Then gpuMelegSzamlalo += 1 Else gpuMelegSzamlalo = 0
                If gpuMelegSzamlalo >= 3 AndAlso (DateTime.Now - lastGpuWarnTime).TotalMinutes >= 5 Then
                    eredmeny.Hibak.Add($"A videokártya hőmérséklete tartósan túl magas: {gpuTemp:0.0} °C.")
                    eredmeny.Javaslatok.Add("Azonnal ajánlott a gépet pormentesíteni, GPU hűtést ellenőrizni!")
                    lastGpuWarnTime = DateTime.Now
                ElseIf gpuTemp > 80 AndAlso gpuMelegSzamlalo = 1 Then
                    eredmeny.Figyelmeztetesek.Add($"A videokártya hőmérséklete magas: {gpuTemp:0.0} °C.")
                End If
                sb.AppendLine($"GPU átlaghőmérséklet: {gpuTemp:0.0} °C")
            ElseIf Not tookGate Then
                sb.AppendLine("GPU hőmérséklet: kihagyva (LHM kapu foglalt).")
            End If

            ' 3) RAM (nem LHM)
            Dim ramInfo = EllenorizRam()
            If ramInfo IsNot Nothing Then
                sb.AppendLine($"Memória használat: {ramInfo.UsedPercent:0.0}% ({ramInfo.UsedMb:N0} MB / {ramInfo.TotalMb:N0} MB)")
                If ramInfo.UsedPercent > 90 Then ramTulterheltSzamlalo += 1 Else ramTulterheltSzamlalo = 0
                If ramTulterheltSzamlalo >= 3 AndAlso (DateTime.Now - lastRamWarnTime).TotalMinutes >= 5 Then
                    eredmeny.Hibak.Add($"A RAM tartósan túlterhelt ({ramInfo.UsedPercent:0.0}%).")
                    eredmeny.Javaslatok.Add("Érdemes lehet bővíteni a memóriát, vagy bezárni fölösleges programokat.")
                    lastRamWarnTime = DateTime.Now
                ElseIf ramInfo.UsedPercent > 80 AndAlso ramTulterheltSzamlalo = 1 Then
                    eredmeny.Figyelmeztetesek.Add($"A RAM használat magas ({ramInfo.UsedPercent:0.0}%).")
                End If
            End If

            ' 4) Tárhely (DriveInfo → NEM LHM, ne lockold)
            Try
                Dim hddFigy = EllenorizTarhelyeket(comp)
                Dim vanTarhelyFigy As Boolean = False
                If hddFigy IsNot Nothing Then
                    For Each msg In hddFigy
                        sb.AppendLine(msg)
                        Dim low = msg.ToLowerInvariant()
                        If low.Contains("hiba") OrElse low.Contains("rossz") Then
                            eredmeny.Hibak.Add(msg)
                        ElseIf low.Contains("kevés") Then
                            vanTarhelyFigy = True
                        End If
                    Next
                End If
                If vanTarhelyFigy Then tarhelyFigyelmeztetesSzamlalo += 1 Else tarhelyFigyelmeztetesSzamlalo = 0
                If tarhelyFigyelmeztetesSzamlalo >= 3 AndAlso (DateTime.Now - lastTarhelyWarnTime).TotalMinutes >= 10 Then
                    eredmeny.Figyelmeztetesek.Add("Tartósan kevés szabad hely az egyik meghajtón. Érdemes adatokat törölni vagy áthelyezni.")
                    lastTarhelyWarnTime = DateTime.Now
                End If
            Catch ex As Exception
                Logger.Log("⚠ Tárhely ellenőrzés hiba: " & ex.Message)
            End Try

            ' 5) S.M.A.R.T. (WMI → NEM LHM, ne lockold)
            Dim vanSmartHiba As Boolean = False
            Try
                For Each smartRes In EllenorizSmartStatuszok()
                    sb.AppendLine(smartRes)
                    Dim low = smartRes.ToLowerInvariant()
                    If low.Contains("ok") Then
                        ' ok
                    ElseIf low.Contains("rossz") OrElse low.Contains("hiba") Then
                        vanSmartHiba = True
                    Else
                        eredmeny.Figyelmeztetesek.Add(smartRes)
                    End If
                Next
            Catch ex As Exception
                Logger.Log("⚠ SMART ellenőrzés hiba: " & ex.Message)
            End Try

            If vanSmartHiba Then smartFigySzamlalo += 1 Else smartFigySzamlalo = 0
            If smartFigySzamlalo >= 2 AndAlso (DateTime.Now - lastSmartWarnTime).TotalMinutes >= 30 Then
                eredmeny.Hibak.Add("Tartós S.M.A.R.T. probléma észlelve az egyik meghajtón. Javasolt mielőbbi adatmentés és szerviz.")
                lastSmartWarnTime = DateTime.Now
            End If

            ' 6) Ventilátorok (LHM → csak ha kaptunk kaput)
            If tookGate Then
                Try
                    Dim venti As Dictionary(Of String, Double) = Nothing
                    SyncLock HardwareSync.LhmLock
                        venti = EllenorizVentilatorokat(comp)
                    End SyncLock

                    If venti IsNot Nothing Then
                        Dim alacsony = venti.Where(Function(v) v.Value < 500.0R).ToList()
                        For Each kv In venti
                            sb.AppendLine($"{kv.Key}: {kv.Value:N0} RPM")
                        Next
                        If alacsony.Count > 0 Then ventiFigySzamlalo += 1 Else ventiFigySzamlalo = 0
                        If ventiFigySzamlalo >= 3 AndAlso (DateTime.Now - lastVentiWarnTime).TotalMinutes >= 10 Then
                            For Each kv In alacsony
                                eredmeny.Figyelmeztetesek.Add($"Tartósan alacsony ventilátor fordulatszám: {kv.Key} = {kv.Value:N0} RPM.")
                            Next
                            lastVentiWarnTime = DateTime.Now
                        End If
                    End If
                Catch ex As Exception
                    Logger.Log("⚠ Ventilátor ellenőrzés hiba: " & ex.Message)
                End Try
            Else
                sb.AppendLine("Ventilátor-állapot: kihagyva (LHM kapu foglalt).")
            End If

            ' 7) Akkumulátor (nem LHM)
            Dim akksi = EllenorizAkkumulator()
            If akksi IsNot Nothing Then
                sb.AppendLine($"Akkumulátor: {akksi.WearLevel}% elhasználódás, {akksi.CycleCount} ciklus")
                If akksi.WearLevel > 20 Then eredmeny.Figyelmeztetesek.Add($"Az akkumulátor elhasználódott ({akksi.WearLevel}% elhasználódás).")
                If akksi.CycleCount > 500 Then eredmeny.Figyelmeztetesek.Add($"Az akkumulátor sok töltési ciklust futott ({akksi.CycleCount} db).")
            End If

            ' 8) Aktív hálózatok (nem LHM)
            Try
                Dim nics = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                For Each nic In nics
                    If nic.OperationalStatus = Net.NetworkInformation.OperationalStatus.Up Then
                        sb.AppendLine($"Aktív hálózat: {nic.Name} | {nic.GetPhysicalAddress()}")
                    End If
                Next
            Catch : End Try

            ' 9) Alaplap szenzorok (LHM → csak ha kaptunk kaput)
            If tookGate Then
                Try
                    SyncLock HardwareSync.LhmLock
                        For Each hw In comp.Hardware
                            If hw.HardwareType = HardwareType.Motherboard Then
                                hw.Update()
                                For Each s In hw.Sensors
                                    If s.SensorType = SensorType.Temperature AndAlso s.Value.HasValue Then
                                        Dim ertek = s.Value.Value
                                        sb.AppendLine($"Alaplap hőmérséklet: {ertek} °C")
                                        If ertek > 80 Then
                                            eredmeny.Hibak.Add($"Az alaplap túlmelegedett: {ertek:0.0} °C.")
                                            eredmeny.Javaslatok.Add("Érdemes átnézni a ház hűtését vagy a ventilátorokat.")
                                        ElseIf ertek > 70 Then
                                            eredmeny.Figyelmeztetesek.Add($"Az alaplap hőmérséklete magas: {ertek:0.0} °C.")
                                        End If
                                    End If
                                Next
                            End If
                        Next
                    End SyncLock
                Catch ex As Exception
                    sb.AppendLine("⚠ Hiba az alaplap szenzorainak ellenőrzésekor: " & ex.Message)
                End Try
            Else
                sb.AppendLine("Alaplap szenzorok: kihagyva (LHM kapu foglalt).")
            End If

            ' 10) Összegző státusz
            If eredmeny.Hibak.Count = 0 AndAlso eredmeny.Figyelmeztetesek.Count = 0 Then
                eredmeny.StatuszSzoveg = "Jelenleg minden rendben! A gép állapota jó."
            ElseIf eredmeny.Hibak.Count > 0 Then
                eredmeny.StatuszSzoveg = "Hibát találtunk! Ajánlott szervizünket felkeresni."
            Else
                eredmeny.StatuszSzoveg = "Néhány figyelmeztetést találtunk, itt vannak a részletek:"
            End If

            ' 11) Hash lista
            Dim hashSet As New HashSet(Of String)
            If String.IsNullOrEmpty(mac) Then mac = TryGetMacAddress()
            For Each hiba In eredmeny.Hibak
                hashSet.Add(Sha256MacHiba(mac, hiba))
            Next
            eredmeny.KritikusHibaHashLista = hashSet.ToList()

            ' 12) Riport szöveg + log
            eredmeny.TeljesRiport = sb.ToString()
            Logger.Log(vbCrLf & "========= DIAGNOSZTIKA JELENTÉS =========")
            Logger.Log(eredmeny.TeljesRiport.Trim())
            Logger.Log("========= VÉGE =========" & vbCrLf)

            Return eredmeny

        Finally
            ' Kapu elengedése ELŐTT ne indítsd újra a hőmérő szálat!
            If tookGate Then
                Try : HardwareSync.ExitLhmGate() : Catch : End Try
            End If

            ' Hőmérsékletfigyelő visszaindítása
            If didPause AndAlso resumeTemp IsNot Nothing Then
                Try
                    resumeTemp()
                    Logger.Log("▶ Hőmérsékletfigyelő újraindítva diagnosztika után.")
                Catch ex As Exception
                    Logger.Log("⚠ Timer újraindítás hiba: " & ex.Message)
                End Try
            End If

            HardwareSync.MarkDiagEnd()
        End Try
    End Function


    ' --- SEGÉD FÜGGVÉNYEK ugyanazok mint nálad! ---
    ' Itt csak azokhoz nyúltam, amik hash-t vagy MAC-et kezeltek

    ''' <summary>
    ''' SHA256 hash generátor (egységes használat!)
    ''' </summary>
    Public Function Sha256(text As String) As String
        Using sha = System.Security.Cryptography.SHA256.Create()
            Dim bytes = System.Text.Encoding.UTF8.GetBytes(text)
            Dim hash = sha.ComputeHash(bytes)
            Return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    ''' <summary>
    ''' Elsődleges MAC cím lekérdezése, csak valódi címet ad vissza
    ''' </summary>
    Public Function TryGetMacAddress() As String
        Try
            For Each nic In Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                If nic.OperationalStatus = Net.NetworkInformation.OperationalStatus.Up AndAlso
                   nic.NetworkInterfaceType <> Net.NetworkInformation.NetworkInterfaceType.Loopback AndAlso
                   nic.GetPhysicalAddress().ToString().Length = 12 Then
                    Return String.Join(":", Enumerable.Range(0, 6).Select(Function(i) nic.GetPhysicalAddress().ToString().Substring(i * 2, 2)))
                End If
            Next
        Catch
        End Try
        Return ""
    End Function

    ''' <summary>
    ''' Kritikus hibák szerverre jelentése (hash + local deduplikáció)
    ''' </summary>
    Public Sub MentsKritikusHibakatSzerverre(hibak As List(Of String), mac As String)
        If hibak Is Nothing OrElse hibak.Count = 0 Then Exit Sub

        Dim marKuldettem As New List(Of String)
        If File.Exists(localFile) Then
            Try
                marKuldettem = JsonConvert.DeserializeObject(Of List(Of String))(File.ReadAllText(localFile))
            Catch
                marKuldettem = New List(Of String)
            End Try
        End If

        Dim hashok = hibak.Select(Function(h) Sha256MacHiba(mac, h)).ToList()

        For i = 0 To hibak.Count - 1
            If Not marKuldettem.Contains(hashok(i)) Then
                Try
                    Dim req = DirectCast(WebRequest.Create(szerverUrl), HttpWebRequest)
                    req.Method = "POST"
                    req.ContentType = "application/json"
                    req.Timeout = 4000
                    Dim obj = New With {.mac = mac, .hiba = hibak(i), .hash = hashok(i), .date = DateTime.Now.ToString("s")}
                    Dim data = System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(obj))
                    Using reqStream = req.GetRequestStream()
                        reqStream.Write(data, 0, data.Length)
                    End Using
                    Using resp = req.GetResponse()
                        marKuldettem.Add(hashok(i))
                        File.WriteAllText(localFile, JsonConvert.SerializeObject(marKuldettem))
                    End Using
                Catch ex As Exception
                    ' Sikertelen, majd legközelebb újra próbálja
                End Try
            End If
        Next
    End Sub
    ' --- SEGÉD FÜGGVÉNYEK ---

    Public Function EllenorizCpuHomerseklet(comp As LibreHardwareMonitor.Hardware.Computer) As Double?
        If comp Is Nothing Then Return Nothing

        For attempt = 1 To 3
            Dim preferred As New List(Of Double)
            Dim anyTemps As New List(Of Double)

            For Each hw In comp.Hardware
                If hw.HardwareType = LibreHardwareMonitor.Hardware.HardwareType.Cpu Then
                    Try : hw.Update() : Catch : End Try
                    For Each s In hw.Sensors
                        If s.SensorType = LibreHardwareMonitor.Hardware.SensorType.Temperature AndAlso s.Value.HasValue Then
                            Dim n = (If(s.Name, "")).ToLowerInvariant()
                            anyTemps.Add(s.Value.Value)
                            If n.Contains("package") OrElse n.Contains("core max") OrElse n.Contains("core average") _
                           OrElse n.Contains("tctl") OrElse n.Contains("tdie") Then
                                preferred.Add(s.Value.Value)
                            End If
                        End If
                    Next
                End If
            Next

            If preferred.Count > 0 Then Return preferred.Average()
            If anyTemps.Count > 0 Then Return anyTemps.Average()

            Threading.Thread.Sleep(80)
        Next

        Return Nothing
    End Function

    Public Function LekerdezStorageInfo(comp As Computer) As String
        Dim sb As New StringBuilder()
        Try
            Dim talaltLibreStorage As Boolean = False

            If comp IsNot Nothing Then
                SyncLock HardwareSync.LhmLock
                    For Each hw In comp.Hardware
                        If hw.HardwareType = HardwareType.Storage Then
                            hw.Update()
                            sb.AppendLine($"[{hw.Name}]")
                            Dim vanSensor As Boolean = False
                            For Each s In hw.Sensors
                                If s.SensorType = SensorType.Temperature OrElse (s.SensorType = SensorType.Load AndAlso s.Name.ToLower().Contains("wear")) Then
                                    sb.AppendLine($"  {s.Name}: {s.Value} {If(s.SensorType = SensorType.Temperature, "°C", "%")}")
                                    vanSensor = True
                                End If
                            Next
                            If Not vanSensor Then sb.AppendLine("  ⚠ Nem érhető el szenzor információ.")
                            sb.AppendLine()
                            talaltLibreStorage = True
                        End If
                    Next
                End SyncLock
            End If

            ' Ha nem talált semmit Libre-ből → próbálkozzunk DriveInfo-val
            If Not talaltLibreStorage Then


                Try
                    Dim drives = DriveInfo.GetDrives()

                    For Each d In drives
                        If d.IsReady Then
                            sb.AppendLine($"{d.Name} - {d.DriveType} - {d.DriveFormat}")
                            sb.AppendLine($"  Méret: {FormatBytes(d.TotalSize)}")
                            sb.AppendLine($"  Szabad hely: {FormatBytes(d.AvailableFreeSpace)}")
                            sb.AppendLine()
                        End If
                    Next

                    If sb.ToString().Trim() = "" Then
                        sb.AppendLine("⚠ Nem található háttértár információ.")
                    End If

                Catch ex2 As Exception
                    sb.AppendLine("⚠ Hiba a DriveInfo lekérdezés közben: " & ex2.Message)
                End Try
            End If

        Catch ex As Exception
            sb.AppendLine("⚠ Hiba a háttértár ellenőrzése közben: " & ex.Message)
        End Try

        Return sb.ToString()
    End Function

    Private Function FormatBytes(bytes As Long) As String
        If bytes >= 1L << 30 Then
            Return (bytes / (1L << 30)).ToString("0.0") & " GB"
        ElseIf bytes >= 1L << 20 Then
            Return (bytes / (1L << 20)).ToString("0.0") & " MB"
        Else
            Return bytes & " B"
        End If
    End Function



    Public Function EllenorizGpuHomerseklet(comp As Computer) As Double?
        Dim gpuTemps As New List(Of Double)
        Try
            For Each hw In comp.Hardware
                If hw.HardwareType = HardwareType.GpuNvidia Or hw.HardwareType = HardwareType.GpuAmd Then
                    hw.Update()
                    For Each sensor In hw.Sensors
                        If sensor.SensorType = SensorType.Temperature AndAlso sensor.Value.HasValue Then
                            gpuTemps.Add(sensor.Value.Value)
                        End If
                    Next
                End If
            Next
            If gpuTemps.Count > 0 Then Return gpuTemps.Average()
        Catch
        End Try
        Return Nothing
    End Function

    Public Class RamInfo
        Public Property TotalMb As Double
        Public Property UsedMb As Double
        Public Property UsedPercent As Double
    End Class
    Public Function EllenorizRam() As RamInfo
        Try
            Dim info = My.Computer.Info
            Dim totalMb = info.TotalPhysicalMemory / 1024 / 1024
            Dim availMb = info.AvailablePhysicalMemory / 1024 / 1024
            Dim usedMb = totalMb - availMb
            Dim percent = 100.0 * usedMb / totalMb
            Return New RamInfo With {.TotalMb = totalMb, .UsedMb = usedMb, .UsedPercent = percent}
        Catch
            Return Nothing
        End Try
    End Function

    Public Function EllenorizTarhelyeket(comp As Computer) As List(Of String)
        Dim res As New List(Of String)
        Try
            For Each d In DriveInfo.GetDrives()
                If d.IsReady AndAlso d.DriveType = DriveType.Fixed Then
                    Dim freePercent = 100.0 * d.AvailableFreeSpace / d.TotalSize
                    If freePercent < 10 Then
                        res.Add($"{d.Name} meghajtón nagyon kevés a szabad hely: {freePercent:0.0}%")
                    ElseIf freePercent < 20 Then
                        res.Add($"{d.Name} meghajtón kevés a szabad hely: {freePercent:0.0}%")
                    End If
                End If
            Next
        Catch
        End Try
        Return res
    End Function

    Public Function EllenorizSmartStatuszok() As List(Of String)
        Dim list As New List(Of String)
        Try
            Dim searcher As New ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive")
            For Each disk As ManagementObject In searcher.Get()
                Dim name = disk("Model")?.ToString()
                Dim status = disk("Status")?.ToString()
                If Not String.IsNullOrEmpty(status) AndAlso status.ToLower().Contains("ok") Then
                    list.Add($"[{name}] SMART: OK")
                ElseIf Not String.IsNullOrEmpty(status) Then
                    list.Add($"[{name}] SMART: {status}")
                Else
                    list.Add($"[{name}] SMART állapot nem elérhető.")
                End If
            Next
        Catch
            list.Add("SMART állapot olvasása sikertelen.")
        End Try
        Return list
    End Function

    Public Function EllenorizVentilatorokat(comp As Computer) As Dictionary(Of String, Double)
        Dim res As New Dictionary(Of String, Double)
        Try
            For Each hw In comp.Hardware
                hw.Update()
                For Each sensor In hw.Sensors
                    If sensor.SensorType = SensorType.Fan AndAlso sensor.Value.HasValue Then
                        res(sensor.Name) = sensor.Value.Value
                    End If
                Next
            Next
        Catch
        End Try
        Return res
    End Function

    ' Akkumulátor infók (csak ha laptop):
    Public Class AkkuInfo
        Public Property CycleCount As Integer
        Public Property WearLevel As Integer
    End Class

    Public Function EllenorizAkkumulator() As AkkuInfo
        Try
            Dim searcher As New ManagementObjectSearcher("SELECT * FROM Win32_Battery")
            For Each bat As ManagementObject In searcher.Get()
                Dim wear As Integer = 0
                Dim cycle As Integer = 0
                If bat.Properties("DesignCapacity") IsNot Nothing AndAlso bat.Properties("FullChargeCapacity") IsNot Nothing Then
                    Dim design = Convert.ToInt32(bat("DesignCapacity"))
                    Dim full = Convert.ToInt32(bat("FullChargeCapacity"))
                    If design > 0 Then
                        wear = CInt(100 - (full * 100.0 / design))
                    End If
                End If
                If bat.Properties("CycleCount") IsNot Nothing Then
                    cycle = Convert.ToInt32(bat("CycleCount"))
                End If
                Return New AkkuInfo With {.WearLevel = wear, .CycleCount = cycle}
            Next
        Catch
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' Hibaüzenetből hash generálása (MAC+hiba szöveg)
    ''' </summary>


    ''' <summary>
    ''' Kritikus hiba szerverre küldése (POST) – nem duplikál!
    ''' </summary>
    Public Sub KulddHibakatSzerverre(mac As String, hibak As List(Of String), hashok As List(Of String), szerverUrl As String)
        If hibak Is Nothing OrElse hibak.Count = 0 Then Return
        Dim localFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NapTeamClient_reported_hashes.json")
        Dim kuldendo As New List(Of Integer)
        Dim marKuldettem As New HashSet(Of String)
        Try
            If File.Exists(localFile) Then
                marKuldettem = Newtonsoft.Json.JsonConvert.DeserializeObject(Of HashSet(Of String))(File.ReadAllText(localFile))
            End If
        Catch
        End Try

        For i = 0 To hibak.Count - 1
            If Not marKuldettem.Contains(hashok(i)) Then
                ' Küldd el!
                Try
                    Dim req = DirectCast(WebRequest.Create(szerverUrl), HttpWebRequest)
                    req.Method = "POST"
                    req.ContentType = "application/json"
                    req.Timeout = 4000
                    Dim obj = New With {.mac = mac, .hiba = hibak(i), .hash = hashok(i), .date = DateTime.Now.ToString("s")}
                    Dim data = Encoding.UTF8.GetBytes(Newtonsoft.Json.JsonConvert.SerializeObject(obj))
                    Using reqStream = req.GetRequestStream()
                        reqStream.Write(data, 0, data.Length)
                    End Using
                    Using resp = req.GetResponse()
                        ' OK, elmentjük lokálisan is
                        marKuldettem.Add(hashok(i))
                        File.WriteAllText(localFile, Newtonsoft.Json.JsonConvert.SerializeObject(marKuldettem))
                    End Using
                Catch ex As Exception
                    ' Hiba esetén nem írom bele a hash-t, legközelebb újra próbálja
                End Try
            End If
        Next
    End Sub




    ' A fájlelérési ütközések elkerülésére használhatsz alias-t:
    ' Imports IO = System.IO
    ' és akkor IO.File.Exists(...)

    Public Sub ExportDiagnosztikaPDF(szoveg As String, filePath As String, Optional chartPng As Byte() = Nothing)
        Dim logoPath As String = Path.Combine(Application.StartupPath, "nap-team.jpg")
        Dim doc As New iTextSharp.text.Document(iTextSharp.text.PageSize.A4, 38, 38, 40, 38)
        Using fs As New IO.FileStream(filePath, IO.FileMode.Create)
            Dim writer = iTextSharp.text.pdf.PdfWriter.GetInstance(doc, fs)
            doc.Open()

            ' --- Fejléc (logo opcionális) ---
            Dim header As New iTextSharp.text.pdf.PdfPTable(2)
            header.WidthPercentage = 100
            header.SetWidths({0.16F, 0.84F})

            Dim logoCell As New iTextSharp.text.pdf.PdfPCell() With {
            .Border = 0,
            .BackgroundColor = New iTextSharp.text.BaseColor(0, 100, 221),
            .HorizontalAlignment = iTextSharp.text.Element.ALIGN_CENTER,
            .VerticalAlignment = iTextSharp.text.Element.ALIGN_MIDDLE,
            .PaddingTop = 6, .PaddingBottom = 6, .PaddingLeft = 6, .PaddingRight = 6
        }
            If IO.File.Exists(logoPath) Then
                Dim logoImg = iTextSharp.text.Image.GetInstance(logoPath)
                logoImg.ScaleToFit(62, 62)
                logoCell.AddElement(logoImg)
            End If

            Dim fejlecSzoveg = "NAP-TEAM SZERVIZ - Hardverdiagnosztikai riport" & vbCrLf &
                           "Készítette: Nap-Team szerviz - Nehéz Attila Péter ev." & vbCrLf &
                           "Web: www.nap-team.hu   Tel: +36 20 320 6357" & vbCrLf &
                           "Program: NAP-TEAM Szervizasszisztens   Verzió: " &
                           Diagnostics.FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion & vbCrLf &
                           "Generálva: " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

            Dim fontFeher = iTextSharp.text.FontFactory.GetFont("Calibri", 11, iTextSharp.text.Font.BOLD, iTextSharp.text.BaseColor.WHITE)
            Dim textCell As New iTextSharp.text.pdf.PdfPCell(New iTextSharp.text.Phrase(fejlecSzoveg, fontFeher)) With {
            .Border = 0,
            .BackgroundColor = New iTextSharp.text.BaseColor(0, 100, 221),
            .HorizontalAlignment = iTextSharp.text.Element.ALIGN_LEFT,
            .VerticalAlignment = iTextSharp.text.Element.ALIGN_MIDDLE,
            .PaddingTop = 8, .PaddingBottom = 8, .PaddingLeft = 10
        }

            header.AddCell(logoCell)
            header.AddCell(textCell)
            doc.Add(header)

            doc.Add(New iTextSharp.text.Paragraph(" "))
            doc.Add(New iTextSharp.text.pdf.draw.LineSeparator(1.0F, 100.0F, iTextSharp.text.BaseColor.GRAY,
                                                          iTextSharp.text.Element.ALIGN_CENTER, -2))
            doc.Add(New iTextSharp.text.Paragraph(" "))

            Dim fontTorzs = iTextSharp.text.FontFactory.GetFont("Calibri", 11, iTextSharp.text.BaseColor.BLACK)
            doc.Add(New iTextSharp.text.Paragraph(szoveg, fontTorzs))

            If chartPng IsNot Nothing AndAlso chartPng.Length > 0 Then
                Dim pdfImg = iTextSharp.text.Image.GetInstance(chartPng)
                pdfImg.ScaleToFit(500, 280)
                pdfImg.Alignment = iTextSharp.text.Element.ALIGN_CENTER
                doc.Add(New iTextSharp.text.Paragraph("Hőmérséklet grafikon:"))
                doc.Add(pdfImg)
            End If

            doc.Close()
        End Using
    End Sub





    ' Kritikus hibák szerverre jelentése (hash + local deduplikáció)
    ' EZT A RÉSZT TELJESEN TÖRÖLD A MODULODBÓL!
    Public Sub KritikusHibakJelentes(hibak As List(Of String))
        If hibak Is Nothing OrElse hibak.Count = 0 Then Exit Sub

        Dim mac = TryGetMacAddress()
        If String.IsNullOrEmpty(mac) Then Exit Sub
        Dim szerverUrl = "https://www.nap-team.hu/szerviz-api/diagnosztika_hibak.php"
        Dim localFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NapTeamClient", "diagnosztika_hibak.json")

        Dim hashok = hibak.Select(Function(h) Sha256MacHiba(mac, h)).ToList()
        Dim marKuldettem As New List(Of String)
        If File.Exists(localFile) Then
            Try
                marKuldettem = Newtonsoft.Json.JsonConvert.DeserializeObject(Of List(Of String))(File.ReadAllText(localFile))
            Catch
                marKuldettem = New List(Of String)
            End Try
        End If

        For i = 0 To hibak.Count - 1
            If Not marKuldettem.Contains(hashok(i)) Then
                Try
                    Dim req = DirectCast(WebRequest.Create(szerverUrl), HttpWebRequest)
                    req.Method = "POST"
                    req.ContentType = "application/json"
                    req.Timeout = 4000
                    Dim obj = New With {.mac = mac, .hiba = hibak(i), .hash = hashok(i), .date = DateTime.Now.ToString("s")}
                    Dim data = Encoding.UTF8.GetBytes(Newtonsoft.Json.JsonConvert.SerializeObject(obj))
                    Using reqStream = req.GetRequestStream()
                        reqStream.Write(data, 0, data.Length)
                    End Using
                    Using resp = req.GetResponse()
                        marKuldettem.Add(hashok(i))
                        File.WriteAllText(localFile, Newtonsoft.Json.JsonConvert.SerializeObject(marKuldettem))
                    End Using
                Catch ex As Exception
                    ' Ha nem sikerül, legközelebb újra próbálja
                End Try
            End If
        Next
    End Sub


    ' Helper: SHA1 hash generátor


    ' Helper: elsődleges MAC cím lekérdezése


    Public Function Sha256MacHiba(mac As String, hiba As String) As String
        Dim bemenet = mac.Trim().ToLowerInvariant().Replace("-", ":") & "|" & hiba.Trim()
        Using sha = System.Security.Cryptography.SHA256.Create()
            Dim bytes = System.Text.Encoding.UTF8.GetBytes(bemenet)
            Dim hash = sha.ComputeHash(bytes)
            Return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    ' ====== HARDVER HISTORY & GRAFIKON FUNKCIÓK ======
    ' CPU/GPU hőmérséklet előzmények és Chart támogatás

    ' 1. Adatstruktúra az előzményekhez
    Public Class HomersekletEntry
        Public Property Timestamp As DateTime
        Public Property CpuTemp As Double?
        Public Property GpuTemp As Double?
    End Class

    ' 2. History tároló (memóriában, napi váltásnál törlődik)
    Private ReadOnly HomersekletHistory As New List(Of HomersekletEntry)

    ' 3. Új mérés hozzáadása
    Public Sub AddHomersekletHistory(cpu As Double?, gpu As Double?)
        HomersekletHistory.Add(New HomersekletEntry With {
        .Timestamp = DateTime.Now,
        .CpuTemp = cpu,
        .GpuTemp = gpu
    })
        ' Tartsa csak az utolsó 24 órát memóriában (felesleges a régebbit őrizni)
        Dim cutoff = DateTime.Now.AddHours(-24)
        If HomersekletHistory.Count > 1000 Then
            HomersekletHistory.RemoveAll(Function(x) x.Timestamp < cutoff)
        End If
    End Sub

    ' 4. Előzmény lekérdezése időintervallum szerint
    Public Function GetHomersekletHistory(fromTime As DateTime, toTime As DateTime) As List(Of HomersekletEntry)
        Return HomersekletHistory.Where(Function(x) x.Timestamp >= fromTime AndAlso x.Timestamp <= toTime).ToList()
    End Function

    ' 5. Chart feltöltése (Chart kontroll, melyen "CPU" és "GPU" sorozat van)
    Public Sub FrissitHomersekletChart(chart As DataVisualization.Charting.Chart, fromMinute As Integer)
        Dim fromTime = DateTime.Now.AddMinutes(-fromMinute)
        Dim adat = GetHomersekletHistory(fromTime, DateTime.Now)
        chart.Series("CPU").Points.Clear()
        chart.Series("GPU").Points.Clear()
        For Each entry In adat
            If entry.CpuTemp.HasValue Then
                chart.Series("CPU").Points.AddXY(entry.Timestamp.ToString("HH:mm:ss"), entry.CpuTemp.Value)
            End If
            If entry.GpuTemp.HasValue Then
                chart.Series("GPU").Points.AddXY(entry.Timestamp.ToString("HH:mm:ss"), entry.GpuTemp.Value)
            End If
        Next
        chart.ChartAreas(0).RecalculateAxesScale()
    End Sub

    ' 6. Automatikus adatgyűjtés (Timer-rel hívható)
    Public Sub TimerHomersekletTick(comp As Computer)
        Dim cpu = EllenorizCpuHomerseklet(comp)
        Dim gpu = EllenorizGpuHomerseklet(comp)
        AddHomersekletHistory(cpu, gpu)
    End Sub

    ' ====== VÉGE: HARDVER HISTORY & GRAFIKON ======

End Module
