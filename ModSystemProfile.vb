Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Net.Http
Imports System.Net.NetworkInformation
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms
Imports System.Management
Imports LibreHardwareMonitor.Hardware
Imports Microsoft.Win32
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Module ModSystemProfile

    ' --- Szerver végpont + API kulcs ---
    Private Const Endpoint As String = "https://www.nap-team.hu/szerviz-api/system_profile_upsert.php"
    Private Const ApiKey As String = "SzuPeRTitK0s123!"   ' TODO: vidd ki biztonságos tárolóba

    ' --- Egylövéses indításkori guard ---
    Private _sysProfSentAtStartup As Integer = 0

    ' --- Idempotencia (payload-hash + debounce) ---
    Private _lastPayloadHash As Integer = 0
    Private _lastSentUtc As DateTime = Date.MinValue
    Private ReadOnly _debounce As TimeSpan = TimeSpan.FromSeconds(5)

    ' --- Reusable HttpClient (lustán) ---
    Private ReadOnly _httpLazy As New Lazy(Of HttpClient)(
        Function()
            Dim c = New HttpClient()
            c.Timeout = TimeSpan.FromSeconds(20)
            Return c
        End Function)

    Private ReadOnly Property Http As HttpClient
        Get
            Return _httpLazy.Value
        End Get
    End Property

    ' =========================================================
    ' Publikus hívások
    ' =========================================================

    ' Indításkor egyszer küldi (guard-olt)
    Public Async Function SendSysProfAtStartupOnceAsync() As Task
        If Interlocked.Exchange(_sysProfSentAtStartup, 1) = 1 Then Return
        Await SendSystemProfileAsync(origin:="startup")
    End Function

    ' Fő publikus küldő – visszaadja, sikerült-e
    Public Async Function SendSystemProfileAsync(origin As String,
                                                 Optional force As Boolean = False) As Task(Of Boolean)
        Dim comp As Computer = LhmHost.Computer
        If comp Is Nothing Then
            Logger.Log($"[SysProf] LhmHost.Current = Nothing, küldés kihagyva (origin={origin})")
            Return False
        End If

        ' DTO → JSON
        Dim dto = Await BuildDtoAsync(comp)
        If String.IsNullOrWhiteSpace(dto.gep_azonosito) Then
            Logger.Log($"[SysProf] Azonosító hiányzik, küldés kihagyva (origin={origin})")
            Return False
        End If

        Dim json As String = BuildJsonFromDto(dto)
        Dim payloadHash As Integer = json.GetHashCode()

        ' Idempotencia: ugyanaz a payload rövid időn belül → elnyeljük (ha nem force)
        Dim nowUtc = DateTime.UtcNow
        Dim isDup As Boolean = (payloadHash = _lastPayloadHash) AndAlso ((nowUtc - _lastSentUtc) < _debounce)
        If Not force AndAlso isDup Then
            Logger.Log($"[SysProf] ⏭️ Dupla upsert elnyelve (origin={origin}, debounce={_debounce.TotalSeconds}s)")
            Return True
        End If

        Dim ok = Await TrySendSystemProfile(json, origin, payloadHash)
        If ok Then
            _lastPayloadHash = payloadHash
            _lastSentUtc = nowUtc
            Logger.Log($"✔ SystemProfile elküldve (origin={origin}).")
        Else
            Logger.Log($"⚠ SystemProfile küldés sikertelen (origin={origin}).")
        End If
        Return ok
    End Function

    ' Kompatibilitási wrapper (ha valahol ezt hívtad már)
    Public Async Function TrySendSystemProfile(comp As Computer,
                                               Optional origin As String = "manual") As Task(Of Boolean)
        If comp Is Nothing Then Return False
        ' LhmHost nélkül is működjön:
        Dim dto = Await BuildDtoAsync(comp)
        Dim json = BuildJsonFromDto(dto)
        Dim hash = json.GetHashCode()
        Return Await TrySendSystemProfile(json, origin, hash)
    End Function

    ' =========================================================
    ' Belső: HTTP POST
    ' =========================================================
    Private Async Function TrySendSystemProfile(json As String,
                                                origin As String,
                                                payloadHash As Integer) As Task(Of Boolean)
        Try
            ' Fejlécek – mindig tisztán állítjuk
            Dim hdr = Http.DefaultRequestHeaders
            If hdr.Contains("X-API-Key") Then hdr.Remove("X-API-Key")
            hdr.Add("X-API-Key", ApiKey)

            If hdr.Contains("X-Origin") Then hdr.Remove("X-Origin")
            hdr.Add("X-Origin", origin)

            If hdr.Contains("X-Payload-Hash") Then hdr.Remove("X-Payload-Hash")
            hdr.Add("X-Payload-Hash", payloadHash.ToString())

            Dim req = New StringContent(json, Encoding.UTF8, "application/json")

            Logger.Log($"[SysProf] → {Endpoint} (origin={origin}, hash={payloadHash})")
            Logger.Log($"[SysProf] Sent: {json}")

            Dim resp = Await Http.PostAsync(Endpoint, req)
            Dim body = Await resp.Content.ReadAsStringAsync()
            Logger.Log($"[SysProf] HTTP {CInt(resp.StatusCode)} - {body}")
            Return resp.IsSuccessStatusCode
        Catch ex As Exception
            Logger.Log("❌ TrySendSystemProfile hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' =========================================================
    ' DTO + JSON építés
    ' =========================================================

    ' A PHP pontos mezőneveihez igazított DTO
    Private Class DriveDto
        Public Property letter As String
        Public Property model As String
        Public Property total_gb As Decimal
        Public Property free_gb As Decimal
        Public Property type As String
        Public Property format As String
    End Class

    Private Class SystemProfileDto
        Public Property gep_azonosito As String
        Public Property os_name As String
        Public Property os_build As String
        Public Property motherboard As String
        Public Property cpu_model As String
        Public Property ram_total_gb As Decimal?
        Public Property gpu_list As List(Of String)
        Public Property drive_list As List(Of DriveDto)
        Public Property net_list As List(Of String)
        Public Property app_version As String
    End Class

    ' A szervernek küldött JSON-t ezzel állítjuk elő – nullok kimaradnak
    Private Function BuildJsonFromDto(dto As SystemProfileDto) As String
        Dim root As New JObject From {
            {"gep_azonosito", dto.gep_azonosito}
        }

        If Not String.IsNullOrWhiteSpace(dto.os_name) Then root("os_name") = dto.os_name
        If Not String.IsNullOrWhiteSpace(dto.os_build) Then root("os_build") = dto.os_build
        If Not String.IsNullOrWhiteSpace(dto.motherboard) Then root("motherboard") = dto.motherboard
        If Not String.IsNullOrWhiteSpace(dto.cpu_model) Then root("cpu_model") = dto.cpu_model
        If dto.ram_total_gb.HasValue Then root("ram_total_gb") = dto.ram_total_gb.Value.ToString(CultureInfo.InvariantCulture)
        If Not String.IsNullOrWhiteSpace(dto.app_version) Then root("app_version") = dto.app_version

        If dto.gpu_list IsNot Nothing AndAlso dto.gpu_list.Count > 0 Then
            root("gpu_list") = JArray.FromObject(dto.gpu_list)
        End If
        If dto.net_list IsNot Nothing AndAlso dto.net_list.Count > 0 Then
            root("net_list") = JArray.FromObject(dto.net_list)
        End If
        If dto.drive_list IsNot Nothing AndAlso dto.drive_list.Count > 0 Then
            root("drive_list") = JArray.FromObject(dto.drive_list)
        End If

        Return root.ToString(Formatting.None)
    End Function

    ' DTO felépítése (LHM + Win/NET API-k)
    Private Async Function BuildDtoAsync(comp As Computer) As Task(Of SystemProfileDto)
        Dim dto As New SystemProfileDto With {
            .gep_azonosito = Await ClientConfigModule.GetClientIdAsync(),
            .gpu_list = New List(Of String),
            .drive_list = New List(Of DriveDto),
            .net_list = New List(Of String),
            .app_version = SafeGetFileVersion()
        }

        ' OS név + build (Registry)
        Try
            Using k = Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows NT\CurrentVersion")
                Dim product = CStr(k.GetValue("ProductName", "Windows"))
                Dim display = CStr(k.GetValue("DisplayVersion", ""))
                Dim build = CStr(k.GetValue("CurrentBuild", "0"))
                Dim ubr = CStr(k.GetValue("UBR", "0"))
                dto.os_name = (product & If(String.IsNullOrWhiteSpace(display), "", " " & display)).Trim()
                dto.os_build = $"{build}.{ubr}"
            End Using
        Catch
        End Try

        ' Alaplap (WMI)
        Try
            Dim q = New ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard")
            For Each mo As ManagementObject In q.Get()
                Dim man As String = If(TryCast(mo("Manufacturer"), String), "").Trim()
                Dim prod As String = If(TryCast(mo("Product"), String), "").Trim()
                Dim mb = $"{man} {prod}".Trim()
                If Not String.IsNullOrWhiteSpace(mb) Then
                    dto.motherboard = mb
                    Exit For
                End If
            Next
        Catch
        End Try

        ' RAM össz (GB)
        Try
            dto.ram_total_gb = CDec(Math.Round(My.Computer.Info.TotalPhysicalMemory / (1024.0 ^ 3), 2))
        Catch
        End Try

        ' CPU + GPU (LibreHardwareMonitor)
        Try
            For Each hw In comp.Hardware
                Try : hw.Update() : Catch : End Try
                If hw.HardwareType = HardwareType.Cpu Then
                    dto.cpu_model = hw.Name
                ElseIf hw.HardwareType = HardwareType.GpuAmd OrElse
                       hw.HardwareType = HardwareType.GpuNvidia OrElse
                       hw.HardwareType = HardwareType.GpuIntel Then
                    If Not dto.gpu_list.Contains(hw.Name) Then dto.gpu_list.Add(hw.Name)
                End If
            Next
        Catch
        End Try

        ' Meghajtók (DriveInfo) – ha kell pontos modell, később tehetünk rá WMI-t
        Try
            For Each d In DriveInfo.GetDrives()
                If d.IsReady AndAlso (d.DriveType = DriveType.Fixed OrElse d.DriveType = DriveType.Removable) Then
                    dto.drive_list.Add(New DriveDto With {
                        .letter = d.Name.TrimEnd("\"c),
                        .model = d.VolumeLabel,
                        .total_gb = CDec(Math.Round(d.TotalSize / (1024.0 ^ 3), 2)),
                        .free_gb = CDec(Math.Round(d.AvailableFreeSpace / (1024.0 ^ 3), 2)),
                        .type = d.DriveType.ToString(),
                        .format = d.DriveFormat
                    })
                End If
            Next
        Catch
        End Try

        ' Hálózati adapterek
        Try
            For Each ni In NetworkInterface.GetAllNetworkInterfaces()
                If ni.NetworkInterfaceType <> NetworkInterfaceType.Loopback AndAlso
                   ni.OperationalStatus = OperationalStatus.Up Then
                    dto.net_list.Add($"{ni.Name} — {ni.Description}")
                End If
            Next
        Catch
        End Try

        Return dto
    End Function

    Private Function SafeGetFileVersion() As String
        Try
            Return FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion
        Catch
            Return Nothing
        End Try
    End Function

End Module

