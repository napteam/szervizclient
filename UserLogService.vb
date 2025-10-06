Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

Module UserLogService

    '--- BELSŐ ELEMEK ---
    Private host As Panel                 ' a teljes sáv
    Private marquee As MarqueeLabel       ' gördülő szöveg
    Private WithEvents tipsTimer As New Timer With {.Interval = 20000}
    Private lastUpdate As DateTime = DateTime.MinValue

    '--- BEÁLLÍTÁSOK ---
    Public Property DarkModeAktiv As Boolean = True

    '--- SZERVER / CACHE ---
    Private Const TIPS_API As String = "https://www.nap-team.hu/szerviz-api/get_tips.php"
    Private Const REFRESH_HOURS As Integer = 6
    Private ReadOnly cachePath As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "napteam_client", "tips_cache.json")
    Private lastServerFetch As DateTime = DateTime.MinValue
    Private lastEtag As String = Nothing

    ' ========= HELYI ALAP TIPPEK (FALLBACK) =========
    Private ReadOnly tippekAltalanos As New List(Of String) From {
        "🔐 Tipp: Készíts biztonsági mentést minden hónapban!",
        "🧼 Tipp: Évente egyszer érdemes kitakarítani a gépet belülről!",
        "📚 Tipp: A rendszeres újraindítás sok furcsa hibát megelőz.",
        "🧠 Tipp: A túl sok böngészőfül memóriazabáló – zárd be, amit nem használsz!",
        "🔍 Tipp: Futtass vírusellenőrzést legalább havonta egyszer!",
        "💨 Tipp: Ha melegszik a gép, ideje a hőpasztázásnak és tisztításnak.",
        "🛠️ Tipp: A rendszeres karbantartás meghosszabbítja a géped élettartamát.",
        "📊 Tipp: Nézd meg az indítási programokat – lehet, hogy túl sok fut egyszerre.",
        "🧹 Tipp: Takarítsd az ideiglenes fájlokat – gyorsabb lesz a Windows.",
        "🔎 Tipp: Gyanús felugrók? Zárd be és jelezd a szerviznek.",
        "💾 Tipp: 8–16 GB RAM a kényelmes hétköznapi használathoz ideális.",
        "⚡ Tipp: SSD-re váltva látványosan gyorsul a gép.",
        "🌐 Tipp: Ritkán használt böngészőbővítményeket kapcsold ki.",
        "🔊 Tipp: Furcsa zaj a gépből? Lehet ventilátor vagy HDD – érdemes ránézni.",
        "🔋 Tipp: Laptopnál 20–80% közti töltöttség kíméli az akkumulátort.",
        "🧩 Tipp: Csak megbízható forrásból telepíts programokat.",
        "🧯 Tipp: Ha ismeretlen e-mail csatolmányt kapsz, NE nyisd meg azonnal.",
        "📦 Tipp: Nagy frissítések után érdemes újraindítani a gépet.",
        "🧑‍💻 Tipp: Ha bizonytalan vagy, inkább kérdezz – segítünk!",
        "⭐ Tipp: Ha elégedett vagy, egy értékelés sokat segít nekünk 🙂"
    }

    ' Ösztönző prémium tippek (CSAK alap felhasználónak)
    Private ReadOnly tippekPremiumOsztonzo As New List(Of String) From {
        "💛 Prémium: Egy kattintásos hardverdiagnosztika – tudd meg azonnal, minden rendben-e.",
        "💛 Prémium: Élő chat és képküldés – gyors segítség anélkül, hogy elhoznád a gépet.",
        "💛 Prémium: Gyors optimalizálás – kézzelfogható gyorsulás pár perc alatt.",
        "💛 Prémium: Elsőbbségi szervizidőpont – soron kívül fogadunk.",
        "💛 Prémium: Exkluzív kedvezmények és ajánlatok – csak tagoknak.",
        "💛 Prémium: Háttérellenőrzések – időben szólunk az SSD elhasználódásról vagy SMART hibáról.",
        "💛 Prémium: Rendszeres egészségjelentések a gépedről.",
        "💛 Prémium: Távsegítség (RustDesk) – bejelentkezünk és megoldjuk.",
        "💛 Prémium: Kevesebb macera, több biztonság – mi figyelünk a részletekre.",
        "💛 Prémium: Kiemelt támogatás – személyes kapcsolattartás.",
        "💛 Prémium: Böngésző-tisztítás és bővítményellenőrzés riasztással.",
        "💛 Prémium: Automatikus emlékeztetők tisztításra és karbantartásra.",
        "💛 Prémium: Arany ikon és jelvény – a szoftver is jelzi a státuszod.",
        "💛 Prémium: Nyugalom, hogy a géped jó kezekben van."
    }

    '--- AKTÍV LISTA + ÁLLAPOT ---
    Private rnd As New Random()
    Private tippek As New List(Of String)
    Private linkMap As New Dictionary(Of String, String)(StringComparer.Ordinal)
    Private tipIndex As Integer = 0
    Private lastShown As New Queue(Of Integer)
    Private Const noRepeatWindow As Integer = 5

    '============================================================================
    '  LÉTREHOZÁS
    '============================================================================
    Public Sub InitLog(parent As Control)
        Try
            Logger.Log("🟦 InitLog() indul")
            If parent Is Nothing OrElse parent.IsDisposed Then
                Logger.Log("⚠️ InitLog: parent Nothing/Disposed → kilépés")
                Exit Sub
            End If

            ' --- UI létrehozás ---
            If host Is Nothing OrElse host.IsDisposed Then
                Logger.Log("🧩 Host panel létrehozása")
                host = New Panel With {
                    .Height = 28,
                    .AutoSize = False,
                    .BackColor = Color.Transparent,
                    .Margin = New Padding(0),
                    .Padding = New Padding(8, 2, 8, 2),
                    .Anchor = AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Top,
                    .Tag = "no-theme"
                }
                AddHandler host.Paint,
                    Sub(s As Object, e As PaintEventArgs)
                        Dim p = DirectCast(s, Panel)
                        Dim pr = p.Parent
                        If pr IsNot Nothing AndAlso pr.BackgroundImage IsNot Nothing Then
                            Dim offset As Point = p.Location
                            e.Graphics.DrawImage(pr.BackgroundImage,
                                                 New Rectangle(0, 0, p.Width, p.Height),
                                                 New Rectangle(offset.X, offset.Y, p.Width, p.Height),
                                                 GraphicsUnit.Pixel)
                        End If
                    End Sub
                AddHandler host.Resize,
                    Sub()
                        If marquee IsNot Nothing AndAlso Not marquee.IsDisposed Then
                            marquee.Width = host.ClientSize.Width - host.Padding.Horizontal
                            marquee.Height = host.ClientSize.Height - host.Padding.Vertical
                        End If
                    End Sub
            End If

            If marquee Is Nothing OrElse marquee.IsDisposed Then
                Logger.Log("🧩 MarqueeLabel létrehozása")
                marquee = New MarqueeLabel With {
                    .Dock = DockStyle.None,
                    .Left = host.Padding.Left,
                    .Top = host.Padding.Top,
                    .Width = host.ClientSize.Width - host.Padding.Horizontal,
                    .Height = host.ClientSize.Height - host.Padding.Vertical,
                    .BackColor = Color.FromArgb(0, 51, 102),
                    .TextColor = Color.White,
                    .ScrollSpeed = 2,
                    .Gap = 60,
                    .PauseOnHover = True,
                    .Tag = "no-theme"
                }
                host.Controls.Add(marquee)
                AddHandler marquee.Click, AddressOf Marquee_Click
            End If

            If Not parent.Controls.Contains(host) Then
                parent.Controls.Add(host)
                Logger.Log("🧩 Host panel hozzáadva a parenthez")
            End If

            ' --- helyi lista + időzítő ---
            InitTipsLocal()
            If Not tipsTimer.Enabled Then
                tipsTimer.Start()
                Logger.Log("⏱️ tipsTimer elindítva (20s)")
            End If

            Dim ignoreTask As Task = RefreshTipsAsync()
            Logger.Log("🌐 Első szerverfrissítés elindítva (fire-and-forget)")
        Catch ex As Exception
            Logger.Log("❌ InitLog hiba: " & ex.Message)
        End Try
    End Sub

    ' Helyi fallback lista + prémium ösztönző
    Private Sub InitTipsLocal()
        Logger.Log("📦 InitTipsLocal() – helyi tippek inicializálása")
        tippek = New List(Of String)(tippekAltalanos)
        linkMap.Clear()
        If Not PremiumStatus.IsPremium Then
            tippek.AddRange(tippekPremiumOsztonzo)
            Logger.Log("📦 Hozzáadva prémium ösztönzők (felhasználó: alap)")
        End If
        tippek = tippek.OrderBy(Function(__) rnd.Next()).ToList()
        tipIndex = 0
        lastShown.Clear()
        Logger.Log("📦 Helyi lista kész. Elemek: " & tippek.Count)
    End Sub

    ' ========= Kattintás =========
    Private Sub Marquee_Click(sender As Object, e As EventArgs)
        Try
            If marquee Is Nothing Then Exit Sub
            Dim txt = marquee.Text
            If String.IsNullOrWhiteSpace(txt) Then Exit Sub

            Logger.Log("🖱️ Marquee_Click – '" & txt & "'")

            Dim link As String = Nothing
            If linkMap.TryGetValue(txt, link) AndAlso Not String.IsNullOrWhiteSpace(link) Then
                Logger.Log("🔗 Link a tipphez → megnyitás: " & link)
                Process.Start(New ProcessStartInfo(link) With {.UseShellExecute = True})
                Exit Sub
            End If

            If Not PremiumStatus.IsPremium AndAlso txt.TrimStart().StartsWith("💛 Prémium") Then
                Dim azonosito As String = SettingsService.Beallitasok?.Azonosito
                If Not String.IsNullOrWhiteSpace(azonosito) Then
                    Dim url As String = UrlGenerator.GenerateSecureUrl(azonosito)
                    Logger.Log("🔗 Prémium CTA (alap user) → aláírt URL: " & url)
                    Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                Else
                    Dim pub As String = "https://www.nap-team.hu/premium-szerviz-tagsag/"
                    Logger.Log("🔗 Prémium CTA (nincs azonosító) → publikus URL: " & pub)
                    Process.Start(New ProcessStartInfo(pub) With {.UseShellExecute = True})
                End If
            End If
        Catch ex As Exception
            Logger.Log("❌ Marquee_Click hiba: " & ex.Message)
        End Try
    End Sub

    Public Function GetLabel() As Control
        Return If(host IsNot Nothing AndAlso Not host.IsDisposed, CType(host, Control), Nothing)
    End Function

    '============================================================================
    '  KÜLSŐ API
    '============================================================================
    Public Sub Update(szoveg As String,
                  Optional szin As Color = Nothing,
                  Optional marqueeOn As Boolean = True)

        If marquee Is Nothing OrElse marquee.IsDisposed Then Exit Sub

        ' --- ezek kellenek a log-duplikáció szűréshez ---
        Static lastTxt As String = Nothing
        Static lastCol As Color = Color.Empty

        Dim doWork As Action =
        Sub()
            ' Alap: MINDIG fehér szöveg
            If szin = Color.Empty Then szin = Color.White

            Try : marquee.TextColor = szin : Catch : End Try
            Try : marquee.ForeColor = szin : Catch : End Try

            marquee.Text = szoveg
            lastUpdate = DateTime.Now
            If marqueeOn Then marquee.Start() Else marquee.[Stop]()

            ' Csak változáskor logoljunk
            If szoveg <> lastTxt OrElse szin <> lastCol Then
                Logger.Log($"🖊️ Update(): '{szoveg}', szín={szin}, running={marqueeOn}")
                lastTxt = szoveg
                lastCol = szin
            End If
        End Sub

        If marquee.InvokeRequired Then marquee.BeginInvoke(doWork) Else doWork()
    End Sub



    Public Sub EnableTicker(enable As Boolean, Optional speed As Integer = 2, Optional gap As Integer = 60)
        If marquee Is Nothing OrElse marquee.IsDisposed Then Exit Sub
        marquee.ScrollSpeed = Math.Max(1, speed)
        marquee.Gap = Math.Max(20, gap)
        If enable Then marquee.Start() Else marquee.[Stop]()
        Logger.Log($"⚙️ EnableTicker(enable={enable}, speed={marquee.ScrollSpeed}, gap={marquee.Gap})")
    End Sub

    Public Sub SetTips(lista As List(Of String))
        tippek = lista
        linkMap.Clear()
        tipIndex = 0
        lastShown.Clear()
        Logger.Log("✳️ SetTips() – külső lista beállítva. Elemek: " & If(lista IsNot Nothing, lista.Count, 0))
    End Sub

    Public Sub ForceRefreshTips()
        Logger.Log("🔄 ForceRefreshTips() hívás")
        Dim ignoreTask As Task = RefreshTipsAsync(True)
    End Sub

    '============================================================================
    '  TIPPEK IDŐZÍTŐ
    '============================================================================
    Private Sub tipsTimer_Tick(sender As Object, e As EventArgs) Handles tipsTimer.Tick
        If marquee Is Nothing Then Exit Sub

        If (DateTime.Now - lastServerFetch).TotalHours >= REFRESH_HOURS Then
            Logger.Log("⏱️ Tick: ideje frissíteni a szerverről")
            Dim ignoreTask As Task = RefreshTipsAsync()
        End If

        If (DateTime.Now - lastUpdate).TotalSeconds < 20 Then Exit Sub
        If tippek Is Nothing OrElse tippek.Count = 0 Then
            Logger.Log("⚠️ Tick: tippek lista üres")
            Exit Sub
        End If

        Dim nextIdx As Integer = tipIndex
        Dim tries As Integer = 0
        Do While lastShown.Contains(nextIdx) AndAlso tries < tippek.Count
            nextIdx = (nextIdx + 1) Mod tippek.Count
            tries += 1
        Loop
        tipIndex = (nextIdx + 1) Mod tippek.Count

        lastShown.Enqueue(nextIdx)
        While lastShown.Count > noRepeatWindow
            lastShown.Dequeue()
        End While

        Dim tipp = tippek(nextIdx)

        UserTip(tipp)
    End Sub

    '============================================================================
    '  SZERVER KOMMUNIKÁCIÓ + CACHE
    '============================================================================
    Private Async Function RefreshTipsAsync(Optional force As Boolean = False) As Task
        Logger.Log("🌐 RefreshTipsAsync(force=" & force.ToString() & ") indul")
        Try
            lastServerFetch = DateTime.Now

            Dim cached As TipsCache = LoadCacheObj()
            If Not force AndAlso cached IsNot Nothing AndAlso cached.Items IsNot Nothing AndAlso cached.Items.Count > 0 Then
                Logger.Log("📄 Cache betöltve (ETag=" & If(cached.ETag, "null") & ", items=" & cached.Items.Count & ") – átmeneti megjelenítés")
                InitTipsFromServerList(cached.Items, cached.LinkMap)
            End If

            Dim clid As String = SettingsService.Beallitasok?.Azonosito
            Dim isPrem As Integer = If(PremiumStatus.IsPremium, 1, 0)
            Dim locale As String = "hu"
            If String.IsNullOrWhiteSpace(clid) Then
                Logger.Log("⚠️ Nincs Azonosito (clid) – szerverlekérés kihagyva")
                Return
            End If

            Using cli As New HttpClient()
                cli.Timeout = TimeSpan.FromSeconds(10)
                Dim url = $"{TIPS_API}?clid={Uri.EscapeDataString(clid)}&premium={isPrem}&locale={Uri.EscapeDataString(locale)}"
                Dim req As New HttpRequestMessage(HttpMethod.Get, url)
                If Not String.IsNullOrEmpty(lastEtag) Then
                    req.Headers.TryAddWithoutValidation("If-None-Match", lastEtag)
                    Logger.Log("📨 If-None-Match küldve: " & lastEtag)
                End If

                Logger.Log("➡️ HTTP GET: " & url)
                Dim resp = Await cli.SendAsync(req)
                Logger.Log("⬅️ HTTP státusz: " & CInt(resp.StatusCode).ToString() & " " & resp.StatusCode.ToString())

                If resp.StatusCode = Net.HttpStatusCode.NotModified Then
                    Logger.Log("✅ 304 Not Modified – cache marad")
                    If cached IsNot Nothing AndAlso cached.Items IsNot Nothing AndAlso cached.Items.Count > 0 Then
                        InitTipsFromServerList(cached.Items, cached.LinkMap)
                    End If
                    Return
                End If

                resp.EnsureSuccessStatusCode()
                Dim et As String = If(resp.Headers.ETag IsNot Nothing, resp.Headers.ETag.Tag, Nothing)
                If Not String.IsNullOrEmpty(et) Then Logger.Log("🧾 ETag kapott: " & et)
                Dim body As String = Await resp.Content.ReadAsStringAsync()

                Dim items As List(Of String)
                Dim links As Dictionary(Of String, String)
                ParseTipsJson(body, PremiumStatus.IsPremium, items, links)
                Logger.Log("🧩 Parse kész – items=" & If(items IsNot Nothing, items.Count, 0) & ", links=" & If(links IsNot Nothing, links.Count, 0))

                If items IsNot Nothing AndAlso items.Count > 0 Then
                    InitTipsFromServerList(items, links)
                    SaveCacheObj(items, links, et)
                    lastEtag = et
                    Logger.Log("💾 Cache mentve (items=" & items.Count & ", ETag=" & If(et, "null") & ")")
                ElseIf cached IsNot Nothing AndAlso cached.Items IsNot Nothing AndAlso cached.Items.Count > 0 Then
                    Logger.Log("↩️ Üres szerverválasz → visszaállás cache-re")
                    InitTipsFromServerList(cached.Items, cached.LinkMap)
                Else
                    Logger.Log("↩️ Üres minden → visszaállás helyi listára")
                    InitTipsLocal()
                End If
            End Using
        Catch ex As Exception
            Logger.Log("❌ RefreshTipsAsync hiba: " & ex.Message)
            Dim cached As TipsCache = LoadCacheObj()
            If cached IsNot Nothing AndAlso cached.Items IsNot Nothing AndAlso cached.Items.Count > 0 Then
                Logger.Log("↩️ Hiba esetén cache betöltve (items=" & cached.Items.Count & ")")
                InitTipsFromServerList(cached.Items, cached.LinkMap)
            Else
                Logger.Log("↩️ Hiba + nincs cache → helyi lista")
                InitTipsLocal()
            End If
        End Try
    End Function

    Private Class RawTip
        Public Property Text As String
        Public Property Weight As Integer
        Public Property Link As String
        Public Property PremiumOnly As Boolean
    End Class

    Private Sub ParseTipsJson(json As String, isPremium As Boolean,
                              ByRef outItems As List(Of String),
                              ByRef outLinkMap As Dictionary(Of String, String))
        Try
            outItems = New List(Of String)()
            outLinkMap = New Dictionary(Of String, String)(StringComparer.Ordinal)
            If String.IsNullOrWhiteSpace(json) Then
                Logger.Log("⚠️ ParseTipsJson: üres JSON")
                Exit Sub
            End If

            Dim token As JToken = JToken.Parse(json)
            Dim raw As New List(Of RawTip)

            If token.Type = JTokenType.Array Then
                Logger.Log("🧪 JSON formátum: egyszerű tömb")
                For Each item In token
                    If item.Type = JTokenType.String Then
                        raw.Add(New RawTip With {.Text = item.ToString(), .Weight = 1})
                    ElseIf item.Type = JTokenType.Object Then
                        Dim o = DirectCast(item, JObject)
                        Dim txt = o.Value(Of String)("text")
                        If String.IsNullOrWhiteSpace(txt) Then Continue For
                        Dim premiumOnly = o.Value(Of Boolean?)("premium_only") = True
                        If premiumOnly AndAlso Not isPremium Then Continue For
                        Dim link = o.Value(Of String)("link_url")
                        Dim w = Math.Max(1, o.Value(Of Integer?)("weight").GetValueOrDefault(1))
                        raw.Add(New RawTip With {.Text = txt, .Weight = w, .Link = link, .PremiumOnly = premiumOnly})
                    End If
                Next
            ElseIf token.Type = JTokenType.Object Then
                Logger.Log("🧪 JSON formátum: objektum (tips tömbbel)")
                Dim arr = token("tips")
                If arr IsNot Nothing AndAlso arr.Type = JTokenType.Array Then
                    For Each item In arr
                        If item.Type = JTokenType.String Then
                            raw.Add(New RawTip With {.Text = item.ToString(), .Weight = 1})
                        ElseIf item.Type = JTokenType.Object Then
                            Dim o = DirectCast(item, JObject)
                            Dim txt = o.Value(Of String)("text")
                            If String.IsNullOrWhiteSpace(txt) Then Continue For
                            Dim premiumOnly = o.Value(Of Boolean?)("premium_only") = True
                            If premiumOnly AndAlso Not isPremium Then Continue For
                            Dim link = o.Value(Of String)("link_url")
                            Dim w = Math.Max(1, o.Value(Of Integer?)("weight").GetValueOrDefault(1))
                            raw.Add(New RawTip With {.Text = txt, .Weight = w, .Link = link, .PremiumOnly = premiumOnly})
                        End If
                    Next
                End If
            Else
                Logger.Log("⚠️ Ismeretlen JSON gyökér típus: " & token.Type.ToString())
            End If

            ' Súly ismétléssel
            Dim flat As New List(Of String)
            For Each r In raw
                For i = 1 To Math.Max(1, r.Weight)
                    flat.Add(r.Text)
                Next
                If Not String.IsNullOrWhiteSpace(r.Link) AndAlso Not outLinkMap.ContainsKey(r.Text) Then
                    outLinkMap(r.Text) = r.Link
                End If
            Next

            If Not isPremium AndAlso flat.Count > 0 Then
                For Each t In tippekPremiumOsztonzo
                    If Not flat.Contains(t) Then flat.Add(t)
                Next
            End If

            outItems = flat.Distinct().OrderBy(Function(__) rnd.Next()).ToList()
            Logger.Log("📊 ParseTipsJson eredmény: items=" & outItems.Count & ", linkMap=" & outLinkMap.Count)
        Catch ex As Exception
            Logger.Log("❌ ParseTipsJson hiba: " & ex.Message)
            outItems = New List(Of String)()
            outLinkMap = New Dictionary(Of String, String)(StringComparer.Ordinal)
        End Try
    End Sub

    Private Sub InitTipsFromServerList(items As List(Of String), links As Dictionary(Of String, String))
        tippek = items.OrderBy(Function(__) rnd.Next()).ToList()
        linkMap = New Dictionary(Of String, String)(links, StringComparer.Ordinal)
        tipIndex = 0
        lastShown.Clear()
        Logger.Log("✅ InitTipsFromServerList – beállítva. items=" & tippek.Count & ", links=" & linkMap.Count)
    End Sub

    '============================================================================
    '  CACHE KEZELÉS
    '============================================================================
    Private Class TipsCache
        Public Property SavedAt As DateTime
        Public Property ETag As String
        Public Property IsPremium As Boolean
        Public Property Items As List(Of String)
        Public Property LinkMap As Dictionary(Of String, String)
    End Class

    Private Sub EnsureCacheFolder()
        Try
            Dim dir = Path.GetDirectoryName(cachePath)
            If Not Directory.Exists(dir) Then
                Directory.CreateDirectory(dir)
                Logger.Log("📁 Cache mappa létrehozva: " & dir)
            End If
        Catch ex As Exception
            Logger.Log("❌ EnsureCacheFolder hiba: " & ex.Message)
        End Try
    End Sub

    Private Sub SaveCacheObj(items As List(Of String), links As Dictionary(Of String, String), Optional etag As String = Nothing)
        Try
            EnsureCacheFolder()
            Dim obj As New JObject From {
                {"saved_at", DateTime.UtcNow.ToString("o")},
                {"etag", If(etag, lastEtag)},
                {"premium", PremiumStatus.IsPremium},
                {"items", JArray.FromObject(items)},
                {"links", JObject.FromObject(If(links, New Dictionary(Of String, String)()))}
            }
            File.WriteAllText(cachePath, obj.ToString(Formatting.None))
            Logger.Log("💾 Cache fájl mentve: " & cachePath)
        Catch ex As Exception
            Logger.Log("❌ SaveCacheObj hiba: " & ex.Message)
        End Try
    End Sub

    Private Function LoadCacheObj() As TipsCache
        Try
            If Not File.Exists(cachePath) Then
                Logger.Log("ℹ️ Cache fájl nem található: " & cachePath)
                Return Nothing
            End If
            Dim txt = File.ReadAllText(cachePath)
            Dim o = JObject.Parse(txt)

            Dim tc As New TipsCache With {
                .SavedAt = DateTime.Parse(o.Value(Of String)("saved_at")),
                .ETag = o.Value(Of String)("etag"),
                .IsPremium = o.Value(Of Boolean?)("premium").GetValueOrDefault(False),
                .Items = o("items")?.Values(Of String)()?.ToList(),
                .LinkMap = New Dictionary(Of String, String)(StringComparer.Ordinal)
            }

            Dim linksToken = o("links")
            If linksToken IsNot Nothing AndAlso linksToken.Type = JTokenType.Object Then
                For Each prop As JProperty In DirectCast(linksToken, JObject).Properties()
                    tc.LinkMap(prop.Name) = prop.Value.ToString()
                Next
            End If

            lastEtag = tc.ETag
            Logger.Log("📄 Cache betöltve: items=" & If(tc.Items Is Nothing, 0, tc.Items.Count) & ", ETag=" & If(tc.ETag, "null"))
            Return tc
        Catch ex As Exception
            Logger.Log("❌ LoadCacheObj hiba: " & ex.Message)
            Return Nothing
        End Try
    End Function
    ' --- FELHASZNÁLÓBARÁT API --- 
    Public Enum UserLogLevel
        Info = 0
        Tip = 1
        Warning = 2
        [Error] = 3
    End Enum

    ' Központi policy – mit mutatunk a usernek?
    Private ReadOnly Property ShowTechnicalToUser As Boolean
        Get
            ' később tehetjük beállításba is
            Return False
        End Get
    End Property

    ' Ritkítás és duplikátum-szűrés
    Private lastUserMsg As String = Nothing
    Private lastUserPost As DateTime = DateTime.MinValue
    Public MinUserInterval As TimeSpan = TimeSpan.FromSeconds(25) ' min. 25 mp két user-üzenet között

    Private Function CanPostToUser(text As String, Optional force As Boolean = False) As Boolean
        If force Then Return True
        If String.Equals(text, lastUserMsg) AndAlso (DateTime.Now - lastUserPost) < TimeSpan.FromMinutes(2) Then Return False
        If (DateTime.Now - lastUserPost) < MinUserInterval Then Return False
        Return True
    End Function

    Private Sub PostToUser(text As String, color As Color, Optional force As Boolean = False, Optional marqueeOn As Boolean = True)
        If Not CanPostToUser(text, force) Then Exit Sub
        Update(text, color, marqueeOn) ' a meglévő Update metódusod
        lastUserMsg = text
        lastUserPost = DateTime.Now
    End Sub

    ' Emberi üzenet-sablonok
    Public Sub UserInfo(text As String, Optional force As Boolean = False)
        PostToUser(text, Color.White, force)
    End Sub

    Public Sub UserTip(text As String)
        PostToUser("💡 " & text, Color.White)
    End Sub

    Public Sub UserWarn(text As String, Optional force As Boolean = False)
        PostToUser("⚠️ " & text, Color.White, force)
    End Sub

    Public Sub UserError(text As String, Optional force As Boolean = False)
        PostToUser("⛔ " & text, Color.White, force)
    End Sub

    ' Technikai → csak fejlesztői log (nem user)
    Public Sub DevTrace(text As String)
        Logger.Log(text) ' ide NEM hívunk Update-et
    End Sub

End Module
