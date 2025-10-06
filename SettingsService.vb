Imports System.Globalization
Imports System.IO
Imports System.Net.Http
Imports System.Security.Cryptography.Xml
Imports System.Security.Policy
Imports System.Windows.Forms
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports System.Linq

Public Class SettingsService
    Public ReadOnly Property PremiumUgyfel As Boolean
        Get
            If Beallitasok Is Nothing Then Return False

            Dim datumStr = Beallitasok.EloFizetesErvenyesEddig
            If String.IsNullOrWhiteSpace(datumStr) Then
                ' Ha egyszer már aktív volt és cache-ből jön, akkor tartsuk meg
                Return _voltValahaPremium
            End If

            Dim dt As DateTime
            If DateTime.TryParse(datumStr, dt) Then
                _voltValahaPremium = dt > DateTime.Now
                Return _voltValahaPremium
            End If

            Return False
        End Get
    End Property


    Private _voltValahaPremium As Boolean = False

    Private lastUploadedJson As String = Nothing
    Private lastUploadUtc As DateTime = DateTime.MinValue
    Public Shared ReadOnly settingsPath As String = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NapTeamClient", "settings.json")
    Public Property UtolsoLejartFigyelesNap As Date = Date.MinValue
    Public Shared Property Beallitasok As AppSettings
    Public Property CpuGpuGrafikonUzemmod As TriSwitch.SwitchStateEnum
    Private Shared _isApplyingServerSettings As Boolean = False
    Private Shared _isSyncInProgress As Boolean = False
    Private Shared ReadOnly httpClient As New Net.Http.HttpClient()
    ' BETÖLTÉS
    Public Shared Async Function Betolt() As Task(Of Boolean)

        If Not File.Exists(settingsPath) Then
            ' Alap beállítások
            Dim alap = New AppSettings With {
            .MutassaAReklamot = 1,
            .MutassonFigyelmeztetest = 1,
                   .Hangjelzes = 1,
            .StartMenukep = True,
            .TemaIndex = 2, ' Windows alapértelmezett
            .GrafikonUzemmod = 0,         ' ← prémium nélkül Ki
            .Grafikonok = 0,
            .Naplozas = 0,
            .Optimalizalas = 0,
            .OptimalizalasIntervallum = "", ' üres vagy -1
            .IdopontFoglalas = 0,
            .LopottGepKereses = 0,
            .AutomatikusMentes = 0,
            .Statisztika = 0,
            .UgyfelChat = 0,
            .Tavsegitseg = 0,
            .ReszletesHardverDiagnosztika = 0,
            .GamerMod = 2
        }

            ' Csak akkor engedélyezz prémium funkciókat, ha tényleg prémium
            If PremiumStatus.IsPremium Then
                alap.GrafikonUzemmod = 1
                alap.Grafikonok = 1
                alap.Naplozas = 1
                alap.Optimalizalas = 1
                alap.OptimalizalasIntervallum = 1 ' Hetente
                alap.IdopontFoglalas = 1
                alap.LopottGepKereses = 1
                alap.AutomatikusMentes = 1
                alap.Statisztika = 1
                alap.UgyfelChat = 1
                alap.Tavsegitseg = 1
                alap.ReszletesHardverDiagnosztika = 1
            End If

            Beallitasok = alap
            Ments()
            Return True
        End If
        If File.Exists(settingsPath) AndAlso
       String.Equals(File.ReadAllText(settingsPath).Trim(), "null", StringComparison.OrdinalIgnoreCase) Then
            Logger.Log("⚠️ A settings.json tartalma 'null' – törlés és új letöltés.")
            Try : File.Delete(settingsPath) : Catch : End Try
        End If

        Dim dir = Path.GetDirectoryName(settingsPath)
        If Not Directory.Exists(dir) Then Directory.CreateDirectory(dir)

        Try
            _isApplyingServerSettings = True
            Dim siker As Boolean = Await LetoltSzerverrol().ConfigureAwait(False)

            If siker AndAlso Beallitasok IsNot Nothing Then
                Dim root As JObject = JObject.FromObject(Beallitasok)

                ' --- Teljes szerver json mentése cache-be ---
                File.WriteAllText(settingsPath, root.ToString(Formatting.Indented),
                              New System.Text.UTF8Encoding(False))
                Logger.Log("✅ Beállítások letöltve és teljes cache-be mentve.")

                ' --- Futás közbeni példány szűrése ---
                root.Remove("PremiumUgyfel")
                root.Remove("EloFizetesErvenyesEddig")
                If root("Elemek") IsNot Nothing Then
                    CType(root("Elemek"), JObject).Remove("PremiumUgyfel")
                    CType(root("Elemek"), JObject).Remove("EloFizetesErvenyesEddig")
                End If
                Beallitasok = root.ToObject(Of AppSettings)()

                Return True
            End If

            ' Ha nincs szerver, próbálunk cache-ből...
            If File.Exists(settingsPath) Then
                Try
                    Beallitasok = JsonConvert.DeserializeObject(Of AppSettings)(File.ReadAllText(settingsPath))
                    Logger.Log("⚠️ Szerver nem elérhető, helyi cache betöltve.")
                    Return False
                Catch
                    Beallitasok = New AppSettings()
                    Logger.Log("❌ Cache sérült – üres config.")
                    Return False
                End Try
            Else
                Beallitasok = New AppSettings()
                Logger.Log("❌ Nincs sem szerver, sem cache – üres config indul.")
                Return False
            End If
        Catch ex As Exception
            Beallitasok = New AppSettings()
            Logger.LogHiba("Betolt", ex)
            Return False
        Finally
            _isApplyingServerSettings = False
        End Try

    End Function






    Private Shared Function NormalizeJsonForCompare(json As String) As String
        If String.IsNullOrWhiteSpace(json) Then Return ""

        Try
            Dim token As JToken = JToken.Parse(json)

            ' 1) Szerver-tulajdonú kulcsok mindig kikerülnek
            RemoveKeys(token, {"PremiumUgyfel", "EloFizetesErvenyesEddig"})

            ' 2) Elemeken belüli LastModified-ek kikerülnek (csak zaj)
            RemoveNestedLastModified(token)

            ' 3) Rendezzük a property-ket név szerint, hogy stabil legyen a diff
            token = SortProperties(token)

            ' 4) Kompakt string
            Return token.ToString(Formatting.None)

        Catch
            ' Ha bármi félremegy (rossz JSON stb.), inkább egy trimmelt “nyers” visszaadás,
            ' hogy ne omoljon el a mentés.
            Return json.Trim()
        End Try
    End Function

    ' --- Segédfüggvények ---

    ' Több kulcsot is eltávolít gyökérszinten és az "Elemek" alatt is, ha léteznek
    Private Shared Sub RemoveKeys(root As JToken, keys As IEnumerable(Of String))
        Dim obj = TryCast(root, JObject)
        If obj IsNot Nothing Then
            For Each k In keys
                If obj(k) IsNot Nothing Then obj.Property(k).Remove()
            Next
            ' Elemek szint
            Dim elemek = TryCast(obj("Elemek"), JObject)
            If elemek IsNot Nothing Then
                For Each k In keys
                    If elemek(k) IsNot Nothing Then elemek.Property(k).Remove()
                Next
            End If
        End If
    End Sub

    ' Elemek.*.LastModified eltávolítása
    Private Shared Sub RemoveNestedLastModified(root As JToken)
        Dim obj = TryCast(root, JObject)
        If obj Is Nothing Then Return
        Dim elemek = TryCast(obj("Elemek"), JObject)
        If elemek Is Nothing Then Return

        For Each prop In elemek.Properties().ToList()
            Dim entry = TryCast(prop.Value, JObject)
            If entry IsNot Nothing AndAlso entry("LastModified") IsNot Nothing Then
                entry.Property("LastModified").Remove()
            End If
        Next
    End Sub

    ' Rekurzívan rendezi az összes JObject property-jét név szerint
    Private Shared Function SortProperties(token As JToken) As JToken
        If TypeOf token Is JObject Then
            Dim jo = DirectCast(token, JObject)
            Dim sorted = New JObject(
            jo.Properties() _
              .OrderBy(Function(p) p.Name, StringComparer.Ordinal) _
              .Select(Function(p) New JProperty(p.Name, SortProperties(p.Value)))
        )
            Return sorted

        ElseIf TypeOf token Is JArray Then
            Dim ja = DirectCast(token, JArray)
            Dim newArr As New JArray()
            For Each itm In ja
                newArr.Add(SortProperties(itm))
            Next
            Return newArr
        End If

        Return token
    End Function





    Public Shared Async Function Ments() As Task
        If _isApplyingServerSettings Then
            Logger.Log("⏸ Ments() kihagyva: épp szerver beállításokat alkalmazunk.")
            Return
        End If

        If _isSyncInProgress Then
            Logger.Log("⏸ Ments() kihagyva: már folyamatban van egy mentés/szinkron.")
            UserLogService.Update("💾 Beállítások mentése folyamatban...", Color.LightSlateGray)

            Return
        End If

        SzinkronizalElemek()

        If Beallitasok Is Nothing Then
            Logger.Log("❌ Ments() megszakítva: Beallitasok = Nothing – nem írunk ki nullt!")
            Return
        End If

        Try
            _isSyncInProgress = True
            Logger.Log("🔔 Ments() metódus elindult")

            ' --- JSON előállítás (TELJES és SZŰRT külön)
            Dim rootFull As JObject = JObject.FromObject(Beallitasok)
            Dim rootForServer As JObject = CType(rootFull.DeepClone(), JObject) ' csak szerverre

            ' 🔒 Csak szerverre ne menjenek ezek a kulcsok:
            Dim serverOwnedKeys = New String() {"PremiumUgyfel", "EloFizetesErvenyesEddig"}

            ' Eltávolítás a szerveres példányból
            For Each k In serverOwnedKeys
                If rootForServer(k) IsNot Nothing Then
                    rootForServer(k).Parent.Remove()
                    Logger.Log($"🔒 {k} mező eltávolítva a JSON-ból (csak szerver szinkron előtt).")
                End If
            Next

            If TypeOf rootForServer("Elemek") Is JObject Then
                Dim e = CType(rootForServer("Elemek"), JObject)
                For Each k In serverOwnedKeys
                    If e(k) IsNot Nothing Then
                        e.Property(k).Remove()
                        Logger.Log($"🔒 {k} mező eltávolítva az Elemek közül (csak szerver szinkron előtt).")
                    End If
                Next
            End If

            ' --- JSON stringek
            Dim prettyJson As String = rootFull.ToString(Formatting.Indented)
            Dim compactJson As String = rootForServer.ToString(Formatting.None)

            If String.IsNullOrWhiteSpace(compactJson) OrElse compactJson = "null" Then
                Logger.Log("❌ Ments() megszakítva: JSON 'null' – nem írunk fájlba / nem töltünk fel!")
                Return
            End If

            ' --- Összehasonlítás a cache-sel
            Dim existingNorm As String = ""
            If File.Exists(settingsPath) Then
                existingNorm = NormalizeJsonForCompare(File.ReadAllText(settingsPath))
            End If
            Dim candidateNorm As String = NormalizeJsonForCompare(prettyJson)

            If existingNorm = candidateNorm Then
                Logger.Log("✅ Nincs érdemi változás – fájlírás és szerver szinkron kihagyva.")
                Return
            End If

            ' --- Biztonsági mentés
            If File.Exists(settingsPath) Then
                Dim backupPath = settingsPath & ".bak"
                Try
                    File.Copy(settingsPath, backupPath, True)
                    Logger.Log("📦 Biztonsági mentés készült: " & backupPath)
                Catch ex As Exception
                    Logger.Log("⚠️ Biztonsági mentés nem készült: " & ex.Message)
                End Try
            End If

            ' --- Írás fájlba (TELJES JSON)
            Dim mappa = Path.GetDirectoryName(settingsPath)
            If Not Directory.Exists(mappa) Then Directory.CreateDirectory(mappa)
            Dim enc = New System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=False)
            File.WriteAllText(settingsPath, prettyJson, enc)
            Logger.Log("💾 settings.json frissítve (TELJES).")

            ' --- Feltöltés szerverre (SZŰRT)
            Await SyncToServerAsync(compactJson)
            Logger.Log("🌐 Beállítások szinkronizálva a szerverrel (SZŰRT).")

            Logger.Log("🔔 Ments() metódus vége sikeresen")
        Catch ex As Exception
            Logger.LogHiba("Ments", ex)
        Finally
            _isSyncInProgress = False
        End Try
    End Function





    Public Shared Async Function EllenorizEsSzinkronizal() As Task
        Try
            ' 1. Letöltés szerverről
            Dim siker = Await LetoltSzerverrol()

            ' 2. Ha sikerült, mentsük újra a letöltött beállításokat
            If siker Then
                Await Ments()
            End If

        Catch ex As Exception
            Logger.Log("❌ EllenorizEsSzinkronizal hiba: " & ex.Message)
            LogHiba("EllenorizEsSzinkronizal", ex)
        End Try
    End Function


    Private Shared Async Function SyncToServerAsync(json As String) As Task
        Try
            Logger.Log("🌐 SyncToServer elindult")

            Dim fullSettings As JObject = JObject.Parse(json)
            fullSettings.Remove("PremiumUgyfel")
            fullSettings.Remove("EloFizetesErvenyesEddig")
            If TypeOf fullSettings("Elemek") Is JObject Then
                Dim e = CType(fullSettings("Elemek"), JObject)
                e.Remove("PremiumUgyfel")
                e.Remove("EloFizetesErvenyesEddig")
            End If

            Dim adat = New With {
            .mac = NetworkHelper.GetPrimaryMacAddress(),
            .settings = fullSettings
        }

            Dim req As New Net.Http.HttpRequestMessage(HttpMethod.Post, "https://www.nap-team.hu/szerviz-api/mentes_settings.php")
            req.Headers.TryAddWithoutValidation("Authorization", "Bearer SzuPeRTitK0s123!")
            req.Content = New Net.Http.StringContent(JsonConvert.SerializeObject(adat), Text.Encoding.UTF8, "application/json")

            Dim resp = Await httpClient.SendAsync(req).ConfigureAwait(False)
            Dim body = Await resp.Content.ReadAsStringAsync().ConfigureAwait(False)

            Logger.Log("🌐 Szerver válasz státusz: " & resp.StatusCode.ToString())
            Logger.Log("Válasz: " & body)

            If Not resp.IsSuccessStatusCode Then Throw New Exception("Szerver hiba: " & body)

            Logger.Log("✅ Beállítások feltöltve a szerverre")
        Catch ex As Exception
            Logger.Log("❌ SyncToServer hiba: " & ex.Message)
            LogHiba("SyncToServer", ex)
        End Try
    End Function




    Private Shared Sub LogHiba(forras As String, ex As Exception)
        Try
            Dim logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "NapTeamClient", "debug_log.txt")

            Dim logDir = Path.GetDirectoryName(logPath)
            If Not Directory.Exists(logDir) Then Directory.CreateDirectory(logDir)

            File.AppendAllText(logPath, $"[{forras}()] ❌ Hiba: {ex.Message}{Environment.NewLine}")
        Catch
            ' Ha ez is elhasal, ne dobjon tovább hibát.
        End Try
    End Sub
    Public Shared Async Function LetoltSzerverrol() As Task(Of Boolean)
        Try
            Dim url = "https://www.nap-team.hu/szerviz-api/load_settings_json.php?mac=" &
                  Uri.EscapeDataString(NetworkHelper.GetPrimaryMacAddress())
            Dim client As New Net.Http.HttpClient()
            Dim request As New Net.Http.HttpRequestMessage(HttpMethod.Get, url)
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer SzuPeRTitK0s123!")
            Dim response = Await client.SendAsync(request)

            If response.IsSuccessStatusCode Then
                Dim json = Await response.Content.ReadAsStringAsync()
                Logger.Log("Szerver válasz LetoltSzerverrol(): " & json)

                Dim szerverBeallitasok As AppSettings = Nothing
                Try
                    szerverBeallitasok = JsonConvert.DeserializeObject(Of AppSettings)(json)
                Catch ex As Exception
                    Logger.Log("❌ JSON deszerializálási hiba LetoltSzerverrol(): " & ex.Message)
                    Return False
                End Try

                If szerverBeallitasok IsNot Nothing Then
                    ' 👉 Általános beállítások
                    SettingsService.Beallitasok = szerverBeallitasok

                    ' 📧 Ellenőrzés: ha a helyi fájl tartalma eltér a szervertől
                    If File.Exists(SettingsService.settingsPath) Then
                        Dim localJsonStr = File.ReadAllText(SettingsService.settingsPath).Trim()
                        If localJsonStr.ToLower() <> "null" Then
                            Try
                                Dim localObj = JsonConvert.DeserializeObject(Of AppSettings)(localJsonStr)
                                Dim serverObj = SettingsService.Beallitasok

                                Dim elteres = False
                                For Each key In serverObj.Elemek.Keys
                                    Dim szerverErtek As String = If(serverObj.Elemek(key).Ertek?.ToString(), "")
                                    Dim helyiErtek As String = If(localObj.Elemek.ContainsKey(key),
                                    If(localObj.Elemek(key).Ertek?.ToString(), ""), "")
                                    If szerverErtek <> helyiErtek Then
                                        elteres = True
                                        Exit For
                                    End If
                                Next

                                If elteres Then
                                    Logger.Log("⚠️ A helyi settings.json lényegi értékei eltérnek a szervertől – kézi módosítás vagy szerverfrissítés történt.")
                                End If
                            Catch ex As Exception
                                Logger.Log("❌ Hiba összehasonlítás során: " & ex.Message)
                            End Try
                        End If
                    End If

                    ' --- Prémium státusz frissítése mindig a PremiumStatus modulba ---
                    If Not String.IsNullOrWhiteSpace(szerverBeallitasok.EloFizetesErvenyesEddig) Then
                        PremiumStatus.SetLejarDatum(szerverBeallitasok.EloFizetesErvenyesEddig)
                    Else
                        PremiumStatus.SetLejarDatum("") ' nincs prémium dátum
                    End If

                    ' Szerver a főnök → PremiumUgyfel beállítása
                    ' (ha a szerver false-t ad, akkor ott is lejártnak számít)
                    Dim isPremium = szerverBeallitasok.PremiumUgyfel AndAlso PremiumStatus.PremiumUgyfel

                    ' --- UI frissítés a PremiumStatus alapján ---
                    Dim dashboard = Application.OpenForms().OfType(Of FormDashboard)().FirstOrDefault()
                    If dashboard IsNot Nothing Then
                        Await dashboard.FrissitsPremiumFeliratAsync(
                        isPremium,
                        PremiumStatus.GetLejarDatumDisplay()
                    )
                    End If

                    Return True
                Else
                    Logger.Log("❌ Szerver válasz deszerializálása sikertelen.")
                    Return False
                End If

            Else
                Logger.Log("❌ Nem sikerült letölteni a szerverről: " & response.StatusCode.ToString())
                Return False
            End If
        Catch ex As Exception
            Logger.Log("❌ Hiba LetoltSzerverrol(): " & ex.Message)
            Return False
        End Try
    End Function







    ' --- Segédfüggvény: validáció ---
    Private Shared Function IsValidSettingEntryErtek(ertek As Object) As Boolean
        If ertek Is Nothing Then Return True
        If TypeOf ertek Is String _
        OrElse TypeOf ertek Is Integer _
        OrElse TypeOf ertek Is Int64 _
        OrElse TypeOf ertek Is Boolean _
        OrElse TypeOf ertek Is Date Then Return True
        If TypeOf ertek Is Dictionary(Of String, Object) Then
            Dim dict = DirectCast(ertek, Dictionary(Of String, Object))
            If dict.ContainsKey("Azonosito") OrElse dict.ContainsKey("Elemek") Then Return False
            Return True
        End If
        Logger.Log($"⚠️ Nem elfogadható típus az értéknél: {ertek?.GetType().ToString()} - Tartalom: {If(ertek?.ToString(), "null")}")
        Return False
    End Function







    Private Shared Sub SzinkronizalElemek()
        FrissitElem("Azonosito", SettingsService.Beallitasok.Azonosito)
        FrissitElem("Nev", SettingsService.Beallitasok.Nev)
        FrissitElem("Tipus", SettingsService.Beallitasok.Tipus)
        FrissitElem("MutassaAReklamot", SettingsService.Beallitasok.MutassaAReklamot)
        FrissitElem("MutassonFigyelmeztetest", SettingsService.Beallitasok.MutassonFigyelmeztetest)
        FrissitElem("ElfogadottFeltetelVerzio", SettingsService.Beallitasok.ElfogadottFeltetelVerzio)
        FrissitElem("Optimalizalas", SettingsService.Beallitasok.Optimalizalas)
        FrissitElem("OptimalizalasIntervallum", SettingsService.Beallitasok.OptimalizalasIntervallum)
        FrissitElem("GamerMod", SettingsService.Beallitasok.GamerMod)
        ' 🔒 Csak akkor frissítsük, ha ténylegesen különbözik
        Dim kulcs = "LastOptimalizalasRun"
        Dim aktualisErtekStr = If(SettingsService.Beallitasok.Elemek.ContainsKey(kulcs),
        SettingsService.Beallitasok.Elemek(kulcs).Ertek?.ToString(), Nothing)

        Dim aktualisDatum As DateTime
        Dim siker = DateTime.TryParse(aktualisErtekStr, aktualisDatum)
        Dim ujDatum = SettingsService.Beallitasok.LastOptimalizalasRun

        If Not siker OrElse aktualisDatum <> ujDatum Then
            FrissitElem(kulcs, ujDatum.ToString("o"))
        End If
        FrissitElem("GamerMod", SettingsService.Beallitasok.GamerMod)
    End Sub


    Private Shared Sub FrissitElem(kulcs As String, ujErtek As Object)
        If kulcs = "PremiumUgyfel" Then Return
        If Not SettingsService.Beallitasok.Elemek.ContainsKey(kulcs) Then
            SettingsService.Beallitasok.Elemek(kulcs) = New AppSettings.SettingEntry With {
            .Ertek = ujErtek,
            .LastModified = DateTime.Now
        }
            Return
        End If

        Dim jelenlegi = SettingsService.Beallitasok.Elemek(kulcs)
        Dim regi = If(jelenlegi.Ertek, "").ToString()
        Dim uj = If(ujErtek, "").ToString()

        If regi <> uj Then
            jelenlegi.Ertek = ujErtek
            jelenlegi.LastModified = DateTime.Now
        End If
    End Sub

    Public Shared Sub VisszaallitPropertykAzElemekbol()
        Dim elemek = SettingsService.Beallitasok.Elemek
        Try
            If elemek.ContainsKey("Azonosito") Then SettingsService.Beallitasok.Azonosito = CStr(elemek("Azonosito").Ertek)
            If elemek.ContainsKey("Nev") Then SettingsService.Beallitasok.Nev = CStr(elemek("Nev").Ertek)
            If elemek.ContainsKey("Tipus") Then SettingsService.Beallitasok.Tipus = CStr(elemek("Tipus").Ertek)
            If elemek.ContainsKey("MutassaAReklamot") Then SettingsService.Beallitasok.MutassaAReklamot = Convert.ToInt32(elemek("MutassaAReklamot").Ertek)
            If elemek.ContainsKey("MutassonFigyelmeztetest") Then SettingsService.Beallitasok.MutassonFigyelmeztetest = Convert.ToInt32(elemek("MutassonFigyelmeztetest").Ertek)

            If elemek.ContainsKey("ElfogadottFeltetelVerzio") Then SettingsService.Beallitasok.ElfogadottFeltetelVerzio = CStr(elemek("ElfogadottFeltetelVerzio").Ertek)
            If elemek.ContainsKey("Optimalizalas") Then SettingsService.Beallitasok.Optimalizalas = Convert.ToInt32(elemek("Optimalizalas").Ertek)
            If elemek.ContainsKey("OptimalizalasIntervallum") Then
                ' Csak integerként!
                Dim tmp As Integer = 1 ' alapértelmezett: heti
                Dim raw = elemek("OptimalizalasIntervallum").Ertek
                If Not Integer.TryParse(raw?.ToString(), tmp) Then tmp = 1
                SettingsService.Beallitasok.OptimalizalasIntervallum = tmp
            End If
            If elemek.ContainsKey("LastOptimalizalasRun") Then
                Dim dt As DateTime
                If DateTime.TryParse(elemek("LastOptimalizalasRun").Ertek?.ToString(), dt) Then
                    SettingsService.Beallitasok.LastOptimalizalasRun = dt
                End If
            End If
            If elemek.ContainsKey("GamerMod") Then
                SettingsService.Beallitasok.GamerMod = Convert.ToBoolean(elemek("GamerMod").Ertek)
            End If
            If elemek.ContainsKey("GamerMod") Then
                Dim v As Integer
                If Integer.TryParse(elemek("GamerMod").Ertek?.ToString(), v) Then
                    SettingsService.Beallitasok.GamerMod = v
                End If
            End If
        Catch ex As Exception
            Logger.Log("⚠️ Hiba a visszaállítás közben: " & ex.Message)
        End Try
    End Sub

    ' ================================
    '  AKKU FIGYELMEZTETÉS – PREFERENCIÁK
    '  Elemek-ben tároljuk:
    '    - BatteryWarnIgnore            (Boolean)
    '    - BatteryWarnSnoozeUntil       (ISO 8601 string, pl. 2025-09-21T12:34:56.0000000+02:00)
    ' ================================
    Public Shared Property BatteryWarnIgnore As Boolean
        Get
            If Beallitasok Is Nothing OrElse Beallitasok.Elemek Is Nothing Then Return False
            If Not Beallitasok.Elemek.ContainsKey("BatteryWarnIgnore") Then Return False
            Dim raw = Beallitasok.Elemek("BatteryWarnIgnore").Ertek?.ToString()
            Dim b As Boolean
            Return Boolean.TryParse(raw, b) AndAlso b
        End Get
        Set(value As Boolean)
            FrissitElem("BatteryWarnIgnore", value)
        End Set
    End Property

    Public Shared Property BatteryWarnSnoozeUntil As Date?
        Get
            If Beallitasok Is Nothing OrElse Beallitasok.Elemek Is Nothing Then Return Nothing
            If Not Beallitasok.Elemek.ContainsKey("BatteryWarnSnoozeUntil") Then Return Nothing
            Dim raw = Beallitasok.Elemek("BatteryWarnSnoozeUntil").Ertek?.ToString()
            If String.IsNullOrWhiteSpace(raw) Then Return Nothing
            Dim dt As DateTime
            If DateTime.TryParse(raw, dt) Then Return dt
            Return Nothing
        End Get
        Set(value As Date?)
            If value.HasValue Then
                FrissitElem("BatteryWarnSnoozeUntil", value.Value.ToString("o"))
            Else
                ' töröljük / üresre állítjuk
                FrissitElem("BatteryWarnSnoozeUntil", Nothing)
            End If
        End Set
    End Property

    ' Kényelmi metódusok:
    Public Shared Sub SnoozeBatteryWarn(days As Integer)
        BatteryWarnSnoozeUntil = Date.Now.AddDays(days)
        ' mentés mehet async-ben, nem blokkoljuk az UI-t
        Dim _t As Threading.Tasks.Task = Ments()
    End Sub

    Public Shared Sub DisableBatteryWarn(Optional disable As Boolean = True)
        BatteryWarnIgnore = disable
        Dim _t As Threading.Tasks.Task = Ments()
    End Sub

    ' Használható egy if-ben:
    Public Shared Function IsBatteryWarnSuppressed() As Boolean
        If BatteryWarnIgnore Then Return True
        Dim untilDt = BatteryWarnSnoozeUntil
        If untilDt.HasValue AndAlso Date.Now < untilDt.Value Then Return True
        Return False
    End Function

End Class
