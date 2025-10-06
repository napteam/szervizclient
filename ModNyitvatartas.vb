Imports System.Drawing
Imports System.Globalization
Imports System.Linq
Imports System.Net.Http
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Public Module ModNyitvatartas

    ' --- Beállítások ---
    Private ReadOnly NyitvatartasApiUrl As String = apiUrl & "nyitvatartas.php" ' pl.: https://www.nap-team.hu/szerviz-api/nyitvatartas.php
    Private ReadOnly CacheIdoPerc As Integer = 5

    ' --- Cache ---
    Private _rules As List(Of NapSzabaly) = Nothing
    Private _kivetelNapok As List(Of KivetelNap) = Nothing
    Private _lastLoad As DateTime = DateTime.MinValue
    Private _lastRawJson As String = Nothing
    Private _nyitLekeresFolyamatban As Integer = 0
    ' Manuális override (karbantartás, vész): ha nem Nothing, felülírja a számított státuszt
    ' True = kényszerített ELÉRHETŐ, False = kényszerített NEM elérhető
    Private _manualOverride As Boolean? = Nothing

    ' Esemény: akkor is szóljon, ha a payload ténylegesen megváltozott
    Public Event NyitvatartasValtozott()
    ' --- ModNyitvatartas modul tetején (Segédek) ---
    Private ReadOnly _dateFormats As String() = {
    "yyyy-MM-dd",
    "yyyy-MM-dd HH:mm:ss",
    "yyyy-MM-ddTHH:mm:ss",
    "yyyy-MM-ddTHH:mm:ssK"
}

    Private ReadOnly _pollTimer As New System.Windows.Forms.Timer()
    Private ReadOnly _rnd As New Random()
    Private ReadOnly ServiceTzId As String = "Central Europe Standard Time" ' CET/CEST Windows ID
    Private ReadOnly ServiceTzi As TimeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById(ServiceTzId)
    Private Function NowService() As DateTime
        ' Mindig a SZERVIZ (Budapest) idejét használjuk a számításhoz
        Return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ServiceTzi)
    End Function


    Private Function TryParseApiDate(s As String, ByRef dtLocalInServiceTz As DateTime) As Boolean
        If String.IsNullOrWhiteSpace(s) Then Return False
        Dim raw As DateTime
        If Not DateTime.TryParseExact(
        s.Trim(),
        _dateFormats,
        CultureInfo.InvariantCulture,
        DateTimeStyles.AllowWhiteSpaces Or DateTimeStyles.RoundtripKind,
        raw) Then Return False

        Select Case raw.Kind
            Case DateTimeKind.Utc
                dtLocalInServiceTz = TimeZoneInfo.ConvertTimeFromUtc(raw, ServiceTzi)
            Case DateTimeKind.Local
                dtLocalInServiceTz = TimeZoneInfo.ConvertTime(raw, TimeZoneInfo.Local, ServiceTzi)
            Case Else ' Unspecified → tekintsük a SZERVIZ helyi idejének
                dtLocalInServiceTz = raw
        End Select
        Return True
    End Function

    Public Sub InitNyitvatartasPolling()
        RemoveHandler _pollTimer.Tick, AddressOf Poll_Tick
        AddHandler _pollTimer.Tick, AddressOf Poll_Tick
        ReschedulePoll() ' első ütemezés
        _pollTimer.Start()
    End Sub

    ' --- Típusok ---
    Private Class NapSzabaly
        Public Property dow As Integer   ' 1=hétfő ... 7=vasárnap
        Public Property nyit As String   ' "HH:mm"
        Public Property zar As String    ' "HH:mm"
        Public Property aktiv As Boolean
        Public Property megjegyzes As String
    End Class

    Private Class KivetelNap
        Public Property datum As String      ' "yyyy-MM-dd"
        Public Property zart As Boolean      ' True = teljes nap zárva
        Public Property nyit As String       ' "HH:mm" vagy ""
        Public Property zar As String        ' "HH:mm" vagy ""
        Public Property megjegyzes As String
    End Class

    Private Class NyitvatartasPayload
        Public Property szabalyok As List(Of NapSzabaly)
        Public Property kivetelnapok As List(Of KivetelNap)
    End Class

    ' Publikus, csak olvasható pillanatkép (debug/diagnosztika célra)
    Public ReadOnly Property LastRules As IReadOnlyList(Of Object)
        Get
            If _rules Is Nothing Then Return Array.Empty(Of Object)
            Return _rules.Select(Function(r) New With {r.dow, r.nyit, r.zar, r.aktiv, r.megjegyzes}).ToList()
        End Get
    End Property
    Public ReadOnly Property LastExceptions As IReadOnlyList(Of Object)
        Get
            If _kivetelNapok Is Nothing Then Return Array.Empty(Of Object)
            Return _kivetelNapok.Select(Function(k) New With {k.datum, k.zart, k.nyit, k.zar, k.megjegyzes}).ToList()
        End Get
    End Property

    ' --- Publikus API ---

    ''' <summary>
    ''' A chat elérhető-e MOST. Manuális override felülírja a számítást.
    ''' </summary>
    Public Function ChatElerhetoMost() As Boolean
        If _manualOverride.HasValue Then Return _manualOverride.Value

        Dim now As DateTime = NowService()
        EnsureLoaded().GetAwaiter().GetResult()

        ' Kivételnap?
        Dim k = KivetelMost(now)
        If k IsNot Nothing Then
            If k.zart Then Return False

            ' Rugalmas értelmezés: ha csak az egyik kitöltött
            Dim nyitE As String = If(String.IsNullOrWhiteSpace(k.nyit), "00:00", k.nyit)
            Dim zarE As String = If(String.IsNullOrWhiteSpace(k.zar), "23:59", k.zar)

            Return OraKozott(now, nyitE, zarE)
        End If

        ' Alap szabály
        If _rules Is Nothing OrElse _rules.Count = 0 Then
            ' Fallback: H–P 10:00–18:00
            Return (now.DayOfWeek >= DayOfWeek.Monday AndAlso now.DayOfWeek <= DayOfWeek.Friday) AndAlso
                   OraKozott(now, "10:00", "18:00")
        End If

        Dim r = NapiSzabaly(now)
        If r Is Nothing OrElse Not r.aktiv Then Return False

        Return OraKozott(now, r.nyit, r.zar)
    End Function

    ' 5 perc ha nyitva, 15 perc ha zárva + jitter (0–30s / 0–60s)
    Private Sub ReschedulePoll(Optional was304 As Boolean = False)
        Dim isOpen = ChatElerhetoMost()
        Dim baseMs = If(isOpen, 5 * 60 * 1000, 15 * 60 * 1000)
        If was304 Then baseMs = CInt(baseMs * 1.5) ' kímélő hosszabbítás, ha nem változott
        Dim jitter = If(isOpen, _rnd.Next(0, 30_000), _rnd.Next(0, 60_000))
        _pollTimer.Interval = baseMs + jitter
        Try : Logger.Log($"⏱️ Nyitvatartás poll újraütemezve: {_pollTimer.Interval \ 1000} mp") : Catch : End Try
    End Sub
    Private Async Sub Poll_Tick(sender As Object, e As EventArgs)
        _pollTimer.Stop()
        Dim before = _lastRawJson
        Await EnsureLoaded() ' ez már single-flight-olt a kódodban
        Dim notModified = (before IsNot Nothing AndAlso _lastRawJson IsNot Nothing AndAlso before.Equals(_lastRawJson, StringComparison.Ordinal))
        ReschedulePoll(was304:=notModified)
    End Sub
    ''' <summary>
    ''' Visszaadja az aktuális napra érvényes idősávot (nyit, zár), figyelve kivételnapra.
    ''' Ha nincs sáv (zárva), Nothing-öket ad vissza.
    ''' </summary>
    Public Function AktuálisIdosav(Optional refTime As DateTime? = Nothing) As (nyit As DateTime?, zar As DateTime?)
        Dim now = If(refTime.HasValue, refTime.Value, NowService())
        EnsureLoaded().GetAwaiter().GetResult()

        ' Kivételnap felülír
        Dim k = KivetelMost(now)
        If k IsNot Nothing Then
            If k.zart Then Return (Nothing, Nothing)

            Dim nyitE As String = If(String.IsNullOrWhiteSpace(k.nyit), "00:00", k.nyit)
            Dim zarE As String = If(String.IsNullOrWhiteSpace(k.zar), "23:59", k.zar)

            Return (CombineToday(now, nyitE), CombineTodayForEnd(now, nyitE, zarE))
        End If

        Dim r = NapiSzabaly(now)
        If r Is Nothing OrElse Not r.aktiv OrElse String.IsNullOrWhiteSpace(r.nyit) OrElse String.IsNullOrWhiteSpace(r.zar) Then
            Return (Nothing, Nothing)
        End If

        Return (CombineToday(now, r.nyit), CombineTodayForEnd(now, r.nyit, r.zar))
    End Function

    ''' <summary>
    ''' Mikor következik a KÖVETKEZŐ váltás (nyitás vagy zárás)?
    ''' </summary>
    Public Function KovetkezoValtas(Optional refTime As DateTime? = Nothing) As (ido As DateTime?, tipus As String)
        Dim now = If(refTime.HasValue, refTime.Value, NowService())
        EnsureLoaded().GetAwaiter().GetResult()

        ' Ha most nyitva:
        If ChatElerhetoMost() Then
            Dim sáv = AktuálisIdosav(now)
            If sáv.zar.HasValue AndAlso sáv.zar.Value > now Then
                Return (sáv.zar.Value, "zárás")
            End If
        End If

        ' Következő nyitás keresése a következő 14 napban
        For i = 0 To 14
            Dim d = now.Date.AddDays(i)
            Dim k = KivetelMost(d)
            If k IsNot Nothing Then
                If Not k.zart Then
                    Dim ny As String = If(String.IsNullOrWhiteSpace(k.nyit), "00:00", k.nyit)
                    Dim zr As String = If(String.IsNullOrWhiteSpace(k.zar), "23:59", k.zar)
                    Dim nyit = CombineDateTime(d, ny)
                    If nyit.HasValue AndAlso nyit.Value > now Then
                        Return (nyit.Value, "nyitás")
                    End If
                End If
                Continue For
            End If

            Dim r = NapiSzabaly(d)
            If r IsNot Nothing AndAlso r.aktiv AndAlso Not String.IsNullOrWhiteSpace(r.nyit) AndAlso Not String.IsNullOrWhiteSpace(r.zar) Then
                Dim nyit = CombineDateTime(d, r.nyit)
                ' ha átnyúló sáv és még éjfél előtt vagyunk, kezeljük külön – de a "nyitás" mindig a nyit időpont
                If nyit > now Then Return (nyit, "nyitás")
            End If
        Next

        Return (Nothing, "")
    End Function

    ''' <summary>
    ''' Emberi olvasású státusz: "Most: ELÉRHETŐ ✅ (zárás ma 18:00)", vagy "Most: NEM elérhető ⛔ (köv. nyitás holnap 10:00)".
    ''' </summary>
    Public Function EmberiStatusz(Optional refTime As DateTime? = Nothing) As String
        Dim now = If(refTime.HasValue, refTime.Value, NowService())
        Dim el = ChatElerhetoMost()
        If el Then
            Dim sáv = AktuálisIdosav(now)
            Dim z = If(sáv.zar.HasValue, sáv.zar.Value.ToString("HH:mm"), "—")
            Return $"Most: ELÉRHETŐ ✅  (zárás: {z})"
        Else
            Dim kov = KovetkezoValtas(now)
            If kov.ido.HasValue Then
                Dim label As String = NapLabel(now.Date, kov.ido.Value.Date)
                Return $"Most: NEM elérhető ⛔  (köv. nyitás: {label} {kov.ido.Value:HH:mm})"
            Else
                Return "Most: NEM elérhető ⛔"
            End If
        End If
    End Function

    ''' <summary>
    ''' Cache érvénytelenítés (következő hívás frissen tölt).
    ''' </summary>
    Public Sub InvalidateCache()
        _lastLoad = DateTime.MinValue
    End Sub

    ''' <summary>
    ''' Kényszerített frissítés (async).
    ''' </summary>
    Public Async Function ForceRefreshAsync() As Task
        _lastLoad = DateTime.MinValue
        Await EnsureLoaded()
    End Function

    ''' <summary>
    ''' Manuális override be/ki. (Nothing = kikapcsolva)
    ''' </summary>
    Public Sub SetManualOverride(value As Boolean?)
        _manualOverride = value
    End Sub

    ''' <summary>
    ''' Nyitvatartás kártya kirakása (mostani státusszal és következő váltással).
    ''' </summary>
    Public Sub HozzaadNyitvatartas(parent As Control, theme As ThemeManager.ThemeColors)
        EnsureLoaded().GetAwaiter().GetResult()

        Dim panel As New Panel With {
            .Dock = DockStyle.Top,
            .Padding = New Padding(10),
            .Height = 180,
            .BackColor = theme.PanelBackColor
        }

        Dim lblTitle As New Label With {
            .Text = "🕒 Nyitvatartás",
            .Font = New Font("Segoe UI", 11, FontStyle.Bold),
            .AutoSize = True,
            .ForeColor = theme.ForeColor
        }
        panel.Controls.Add(lblTitle)

        Dim y As Integer = lblTitle.Bottom + 6

        Dim hetfoPentek = GetSor("H–P", GetIdoSav(1, 5))
        hetfoPentek.Location = New Point(10, y) : panel.Controls.Add(hetfoPentek) : y = hetfoPentek.Bottom + 2

        Dim szombat = GetSor("Szo", GetIdoSav(6, 6))
        szombat.Location = New Point(10, y) : panel.Controls.Add(szombat) : y = szombat.Bottom + 2

        Dim vasarnap = GetSor("Vas", GetIdoSav(7, 7))
        vasarnap.Location = New Point(10, y) : panel.Controls.Add(vasarnap) : y = vasarnap.Bottom + 8

        ' Jelenlegi státusz + következő váltás
        Dim elerheto = ChatElerhetoMost()
        Dim kov = KovetkezoValtas()

        Dim info As String
        If elerheto Then
            info = "Most: ELÉRHETŐ ✅"
            If kov.ido.HasValue AndAlso kov.tipus = "zárás" Then
                info &= $"  (zárás: {kov.ido.Value:HH:mm})"
            End If
        Else
            info = "Most: NEM elérhető ⛔"
            If kov.ido.HasValue AndAlso kov.tipus = "nyitás" Then
                info &= $"  (köv. nyitás: {NapLabel(NowService().Date, kov.ido.Value.Date)} {kov.ido.Value:HH:mm})"
            End If
        End If

        Dim lblNow As New Label With {
            .AutoSize = True,
            .ForeColor = If(elerheto, Color.ForestGreen, Color.IndianRed),
            .Font = New Font("Segoe UI", 10, FontStyle.Bold),
            .Text = info
        }
        lblNow.Location = New Point(10, y)
        panel.Controls.Add(lblNow)


        ' HozzaadNyitvatartas végén, lblNow után:
        Dim kMa = KivetelMost(NowService())
        If kMa IsNot Nothing Then
            Dim note As String
            If kMa.zart Then
                note = "Ma: kivételnap – ZÁRVA" & If(Not String.IsNullOrWhiteSpace(kMa.megjegyzes), $" ({kMa.megjegyzes})", "")
            Else
                Dim ny = If(String.IsNullOrWhiteSpace(kMa.nyit), "00:00", kMa.nyit)
                Dim zr = If(String.IsNullOrWhiteSpace(kMa.zar), "23:59", kMa.zar)
                note = $"Ma: kivételnap – {ny}-{zr}" & If(Not String.IsNullOrWhiteSpace(kMa.megjegyzes), $" ({kMa.megjegyzes})", "")
            End If

            Dim lblExc As New Label With {
        .AutoSize = True,
        .ForeColor = Color.DimGray,
        .Font = New Font("Segoe UI", 9, FontStyle.Italic),
        .Text = note
    }
            lblExc.Location = New Point(10, lblNow.Bottom + 2)
            panel.Controls.Add(lblExc)
            panel.Height = lblExc.Bottom + 10
        End If



        parent.Controls.Add(panel)
        panel.BringToFront()
    End Sub

    ' --- Segédek ---

    Private Function GetSor(felirat As String, ertek As String) As Label
        Return New Label With {
            .AutoSize = True,
            .Font = New Font("Segoe UI", 10, FontStyle.Regular),
            .ForeColor = SystemColors.ControlText,
            .Text = $"{felirat}: {ertek}"
        }
    End Function

    Private Function GetIdoSav(dowFrom As Integer, dowTo As Integer) As String
        EnsureLoaded().GetAwaiter().GetResult()
        Dim sb As New List(Of String)
        For d = dowFrom To dowTo
            Dim r = _rules?.FirstOrDefault(Function(x) x.dow = d AndAlso x.aktiv)
            If r Is Nothing OrElse String.IsNullOrWhiteSpace(r.nyit) OrElse String.IsNullOrWhiteSpace(r.zar) Then
                sb.Add("zárva")
            Else
                sb.Add($"{r.nyit}-{r.zar}")
            End If
        Next
        Dim distinct = sb.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If distinct.Count = 1 Then Return distinct(0)
        Return "vegyes"
    End Function

    Private Function HetiNapSzam(d As DayOfWeek) As Integer
        ' Monday=1 ... Sunday=7
        Dim i = CInt(d)
        Return If(i = 0, 7, i)
    End Function

    Private Function OraKozott(now As DateTime, nyitStr As String, zarStr As String) As Boolean
        If String.IsNullOrWhiteSpace(nyitStr) OrElse String.IsNullOrWhiteSpace(zarStr) Then Return False
        Dim nyit As TimeSpan, zar As TimeSpan
        If Not TimeSpan.TryParse(nyitStr, nyit) Then Return False
        If Not TimeSpan.TryParse(zarStr, zar) Then Return False

        Dim t = now.TimeOfDay
        If nyit <= zar Then
            ' normál (pl. 10:00–18:00)
            Return t >= nyit AndAlso t <= zar
        Else
            ' éjfélbe átnyúló (pl. 20:00–02:00)
            Return (t >= nyit) OrElse (t <= zar)
        End If
    End Function

    ' Kivételnap az adott dátumra (pontos napra illesztve)
    ' Kivételnap az adott dátumra (időtől függetlenül, csak nap egyezés)
    Private Function KivetelMost(d As DateTime) As KivetelNap
        If _kivetelNapok Is Nothing OrElse _kivetelNapok.Count = 0 Then Return Nothing
        For Each k In _kivetelNapok
            Dim kd As DateTime
            If TryParseApiDate(k.datum, kd) AndAlso kd.Date = d.Date Then
                Return k
            End If
        Next
        Return Nothing
    End Function

    ' Az adott nap szabálya
    Private Function NapiSzabaly(d As DateTime) As NapSzabaly
        If _rules Is Nothing Then Return Nothing
        Dim dow = HetiNapSzam(d.DayOfWeek)
        Return _rules.FirstOrDefault(Function(x) x.dow = dow)
    End Function

    ' A mai naphoz "összefűzi" az időpontot (nyit) – egyszerű "ma HH:mm"
    Private Function CombineToday(baseTime As DateTime, hhmm As String) As DateTime?
        Dim ts As TimeSpan
        If Not TimeSpan.TryParse(hhmm, ts) Then Return Nothing
        Return baseTime.Date.Add(ts)
    End Function

    ' A zár időpontnál kezeli az éjfélbe átnyúlást (ha zar < nyit → +1 nap)
    Private Function CombineTodayForEnd(baseTime As DateTime, nyit As String, zar As String) As DateTime?
        Dim tNyit, tZar As TimeSpan
        If Not TimeSpan.TryParse(nyit, tNyit) Then Return Nothing
        If Not TimeSpan.TryParse(zar, tZar) Then Return Nothing
        Dim day = baseTime.Date
        If tZar >= tNyit Then
            Return day.Add(tZar)
        Else
            Return day.AddDays(1).Add(tZar)
        End If
    End Function

    Private Function CombineDateTime(d As DateTime, hhmm As String) As DateTime?
        Dim ts As TimeSpan
        If Not TimeSpan.TryParse(hhmm, ts) Then Return Nothing
        Return d.Date.Add(ts)
    End Function

    Private Function NapLabel(ma As DateTime, cel As DateTime) As String
        If cel = ma Then Return "ma"
        If cel = ma.AddDays(1) Then Return "holnap"
        Return cel.ToString("yyyy.MM.dd")
    End Function
    Private nyitvaInFlight As Integer = 0
    Private Async Function EnsureLoaded() As Task

        If Interlocked.Exchange(nyitvaInFlight, 1) = 1 Then Return
        Try ' Cache még érvényes?
            If _rules IsNot Nothing AndAlso (DateDiff(DateInterval.Minute, _lastLoad, NowService()) < CacheIdoPerc) Then
                Return
            End If

            Dim prevJson = _lastRawJson

            Try
                Using http As New HttpClient()
                    http.Timeout = TimeSpan.FromSeconds(8)
                    Logger.Log("🌐 Nyitvatartás API hívás indul: " & NyitvatartasApiUrl)
                    Dim resp = Await http.GetStringAsync(NyitvatartasApiUrl).ConfigureAwait(False)
                    Logger.Log("✅ Nyitvatartás API válasz érkezett, hossz: " & resp.Length)
                    _lastRawJson = resp

                    Dim obj = JsonConvert.DeserializeObject(Of NyitvatartasPayload)(resp)
                    If obj IsNot Nothing AndAlso obj.szabalyok IsNot Nothing Then
                        _rules = obj.szabalyok
                        _kivetelNapok = If(obj.kivetelnapok IsNot Nothing, obj.kivetelnapok, New List(Of KivetelNap))
                        Logger.Log("📅 Nyitvatartás szabályok betöltve: " & _rules.Count & " db")
                        Logger.Log("🎯 Kivételnapok betöltve: " & _kivetelNapok.Count & " db") ' ← ÚJ
                    Else
                        AlapertelmezettBeallitas()
                    End If
                End Using
            Catch
                AlapertelmezettBeallitas()
            End Try

            Dim changed As Boolean =
    (prevJson Is Nothing AndAlso _lastRawJson IsNot Nothing) OrElse
    (prevJson IsNot Nothing AndAlso _lastRawJson IsNot Nothing AndAlso
     Not String.Equals(prevJson, _lastRawJson, StringComparison.Ordinal))
            _lastLoad = NowService()

            If changed Then
                Logger.Log("🔄 Nyitvatartás adatok megváltoztak → esemény kiváltva.")
                ' Eseményt próbáld thread-safe módon emelni a UI-ra ha szükséges
                RaiseEvent NyitvatartasValtozott()
            End If
        Finally
            Interlocked.Exchange(nyitvaInFlight, 0)
        End Try
    End Function


    Private Sub AlapertelmezettBeallitas()
        ' H–P 10–18, Szo/Vas zárva
        _rules = New List(Of NapSzabaly) From {
            New NapSzabaly With {.dow = 1, .nyit = "10:00", .zar = "18:00", .aktiv = True},
            New NapSzabaly With {.dow = 2, .nyit = "10:00", .zar = "18:00", .aktiv = True},
            New NapSzabaly With {.dow = 3, .nyit = "10:00", .zar = "18:00", .aktiv = True},
            New NapSzabaly With {.dow = 4, .nyit = "10:00", .zar = "18:00", .aktiv = True},
            New NapSzabaly With {.dow = 5, .nyit = "10:00", .zar = "18:00", .aktiv = True},
            New NapSzabaly With {.dow = 6, .nyit = "", .zar = "", .aktiv = False},
            New NapSzabaly With {.dow = 7, .nyit = "", .zar = "", .aktiv = False}
        }
        _kivetelNapok = New List(Of KivetelNap)
        _lastRawJson = Nothing
        Logger.Log("⚠️ Alapértelmezett nyitvatartás beállítva (API hiba vagy nincs adat).")
    End Sub

End Module

