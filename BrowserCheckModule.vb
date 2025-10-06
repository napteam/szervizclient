' BrowserCheckModule.vb
Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Threading.Tasks
Imports Newtonsoft.Json.Linq

Public Module BrowserCheckModule

    ' FŐ FÜGGVÉNY
    Public Async Function VanGyanusBovitmenyVagyReklamAsync() As Task(Of Boolean)
        Try
            If IsBrowserInstalled("chrome") AndAlso Await ChromeContainsSuspectAsync() Then Return True
            If IsBrowserInstalled("firefox") AndAlso Await FirefoxContainsSuspectAsync() Then Return True
            If IsBrowserInstalled("edge") AndAlso Await EdgeContainsSuspectAsync() Then Return True
            If IsBrowserInstalled("opera") AndAlso Await OperaContainsSuspectAsync() Then Return True
            If IsBrowserInstalled("brave") AndAlso Await BraveContainsSuspectAsync() Then Return True
            If Await HostsContainsSuspectAsync() Then Return True
            Return False
        Catch ex As Exception
            Logger.Log("❌ Böngésző ellenőrzés kivétel: " & ex.Message)
            Return False
        End Try
    End Function

    ' BÖNGÉSZŐ TELEPÍTÉS ELLENŐRZÉS
    Public Function IsBrowserInstalled(browser As String) As Boolean
        Dim exePath As String = ""
        Select Case browser.ToLowerInvariant()
            Case "chrome"
                exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google\Chrome\Application\chrome.exe")
                If Not File.Exists(exePath) Then exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google\Chrome\Application\chrome.exe")
            Case "firefox"
                exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mozilla Firefox\firefox.exe")
                If Not File.Exists(exePath) Then exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Mozilla Firefox\firefox.exe")
            Case "edge"
                exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft\Edge\Application\msedge.exe")
                If Not File.Exists(exePath) Then exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft\Edge\Application\msedge.exe")
            Case "opera"
                exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Opera\launcher.exe")
                If Not File.Exists(exePath) Then exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Opera\launcher.exe")
            Case "brave"
                exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BraveSoftware\Brave-Browser\Application\brave.exe")
                If Not File.Exists(exePath) Then exePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "BraveSoftware\Brave-Browser\Application\brave.exe")
        End Select
        Return File.Exists(exePath)
    End Function

    ' CHROME: Notifications + extensions
    Private Async Function ChromeContainsSuspectAsync() As Task(Of Boolean)
        Try
            Logger.Log("▶ Chrome vizsgálat indul...")
            Dim userDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "User Data")
            If Not Directory.Exists(userDataPath) Then Return False

            For Each profileDir In Directory.GetDirectories(userDataPath)
                Dim prefPath = Path.Combine(profileDir, "Preferences")
                If Not File.Exists(prefPath) Then Continue For
                Try
                    Dim json = File.ReadAllText(prefPath)
                    Dim jObj = JObject.Parse(json)
                    Dim notis = jObj.SelectToken("profile.content_settings.exceptions.notifications")
                    If notis IsNot Nothing Then
                        For Each item In notis.Children(Of JProperty)()
                            Dim origin As String = item.Name
                            Dim setting As Integer = item.Value("setting")?.Value(Of Integer)()
                            If setting = 1 AndAlso Await IsSuspectDomainAsync(origin) Then
                                Logger.Log($"❗ Chrome értesítés engedélyezve: {origin}")
                                ' --- Hibajelentés szerverre ---
                                Dim hibaleiras As String = $"Chrome engedélyezett notification: {origin}"
                                Dim hibahash As String = GetMD5Hash(hibaleiras)
                                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                                Return True
                            End If
                        Next
                    End If
                Catch ex As Exception
                    Logger.Log("⚠️ Chrome Preferences parsing hiba: " & ex.Message)
                End Try
            Next

            If Await ChromeExtensionsContainsSuspectAsync() Then Return True

            Return False
        Catch ex As Exception
            Logger.Log("❌ Chrome ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    Private Async Function ChromeExtensionsContainsSuspectAsync() As Task(Of Boolean)

        Try
            Dim extRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "User Data")
            If Not Directory.Exists(extRoot) Then Return False
            For Each profDir In Directory.GetDirectories(extRoot)
                Dim extDir = Path.Combine(profDir, "Extensions")
                If Not Directory.Exists(extDir) Then Continue For
                For Each extFolder In Directory.GetDirectories(extDir)
                    For Each verFolder In Directory.GetDirectories(extFolder)
                        Dim manifestPath = Path.Combine(verFolder, "manifest.json")
                        If File.Exists(manifestPath) Then
                            Dim manifestJson = File.ReadAllText(manifestPath)
                            If IsSuspectExtension(manifestJson) Then
                                Logger.Log($"❗ Chrome extension gyanús: {manifestPath}")
                                Return True
                            End If
                        End If
                    Next
                Next
            Next
            Return False
        Catch ex As Exception
            Logger.Log("⚠️ Chrome extension parsing hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' FIREFOX: Notifications + extensions
    Private Async Function FirefoxContainsSuspectAsync() As Task(Of Boolean)
        Try
            Logger.Log("▶ Firefox vizsgálat indul...")
            Dim profilesDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox", "Profiles")
            If Not Directory.Exists(profilesDir) Then Return False

            For Each profDir In Directory.GetDirectories(profilesDir)
                ' prefs.js kulcsszavas keresés
                Dim prefsJs = Path.Combine(profDir, "prefs.js")
                If File.Exists(prefsJs) Then
                    Dim prefs = File.ReadAllText(prefsJs).ToLower()
                    For Each suspect In {"push", "notify", "adware"}
                        If prefs.Contains(suspect) Then
                            Logger.Log($"❗ Firefox prefs.js gyanús kulcsszó: {suspect}")
                            ' Hibajelentés szerverre
                            Dim hibaleiras As String = $"Firefox prefs.js kulcsszó: {suspect}"
                            Dim hibahash As String = GetMD5Hash(hibaleiras)
                            Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                            Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                            Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                            Return True
                        End If
                    Next
                End If

                ' extensions.json vizsgálat
                Dim extJson = Path.Combine(profDir, "extensions.json")
                If File.Exists(extJson) Then
                    Dim extContent = File.ReadAllText(extJson)
                    If IsSuspectExtension(extContent) Then
                        Logger.Log($"❗ Firefox extension gyanús: {extJson}")
                        ' Hibajelentés szerverre
                        Dim hibaleiras As String = $"Firefox gyanús extension: {extJson}"
                        Dim hibahash As String = GetMD5Hash(hibaleiras)
                        Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                        Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                        Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                        Return True
                    End If
                End If
            Next

            Return False
        Catch ex As Exception
            Logger.Log("❌ Firefox ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    ' EDGE: Notifications + extensions
    Private Async Function EdgeContainsSuspectAsync() As Task(Of Boolean)
        Try
            Logger.Log("▶ Edge vizsgálat indul...")
            Dim userDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Edge", "User Data")
            If Not Directory.Exists(userDataPath) Then Return False

            For Each profileDir In Directory.GetDirectories(userDataPath)
                Dim prefPath = Path.Combine(profileDir, "Preferences")
                If Not File.Exists(prefPath) Then Continue For
                Try
                    Dim json = File.ReadAllText(prefPath)
                    Dim jObj = JObject.Parse(json)
                    Dim notis = jObj.SelectToken("profile.content_settings.exceptions.notifications")
                    If notis IsNot Nothing Then
                        For Each item In notis.Children(Of JProperty)()
                            Dim origin As String = item.Name
                            Dim setting As Integer = item.Value("setting")?.Value(Of Integer)()
                            If setting = 1 AndAlso Await IsSuspectDomainAsync(origin) Then
                                Logger.Log($"❗ Edge értesítés engedélyezve: {origin}")
                                ' Jelentsük a szerverre
                                Dim hibaleiras As String = $"Edge engedélyezett notification: {origin}"
                                Dim hibahash As String = GetMD5Hash(hibaleiras)
                                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                                Return True
                            End If
                        Next
                    End If
                Catch ex As Exception
                    Logger.Log("⚠️ Edge Preferences parsing hiba: " & ex.Message)
                End Try
            Next

            ' Bővítmények vizsgálata
            If EdgeExtensionsContainsSuspect() Then
                Dim hibaleiras As String = "Edge gyanús extension észlelve"
                Dim hibahash As String = GetMD5Hash(hibaleiras)
                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                Return True
            End If

            Return False
        Catch ex As Exception
            Logger.Log("❌ Edge ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    Private Function EdgeExtensionsContainsSuspect() As Boolean
        Try
            Dim extRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Edge", "User Data")
            If Not Directory.Exists(extRoot) Then Return False
            For Each profDir In Directory.GetDirectories(extRoot)
                Dim extDir = Path.Combine(profDir, "Extensions")
                If Not Directory.Exists(extDir) Then Continue For
                For Each extFolder In Directory.GetDirectories(extDir)
                    For Each verFolder In Directory.GetDirectories(extFolder)
                        Dim manifestPath = Path.Combine(verFolder, "manifest.json")
                        If File.Exists(manifestPath) Then
                            Dim manifestJson = File.ReadAllText(manifestPath)
                            If IsSuspectExtension(manifestJson) Then
                                Logger.Log($"❗ Edge extension gyanús: {manifestPath}")
                                Return True
                            End If
                        End If
                    Next
                Next
            Next
            Return False
        Catch ex As Exception
            Logger.Log("⚠️ Edge extension parsing hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' OPERA: Notifications + extensions
    Private Async Function OperaContainsSuspectAsync() As Task(Of Boolean)
        Try
            Logger.Log("▶ Opera vizsgálat indul...")
            Dim userDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Opera Software", "Opera Stable")
            Dim prefPath = Path.Combine(userDataPath, "Preferences")

            If File.Exists(prefPath) Then
                Try
                    Dim json = File.ReadAllText(prefPath)
                    Dim jObj = JObject.Parse(json)
                    Dim notis = jObj.SelectToken("profile.content_settings.exceptions.notifications")
                    If notis IsNot Nothing Then
                        For Each item In notis.Children(Of JProperty)()
                            Dim origin As String = item.Name
                            Dim setting As Integer = item.Value("setting")?.Value(Of Integer)()
                            If setting = 1 AndAlso Await IsSuspectDomainAsync(origin) Then
                                Logger.Log($"❗ Opera értesítés engedélyezve: {origin}")
                                ' Hibajelentés küldése szerverre
                                Dim hibaleiras As String = $"Opera engedélyezett notification: {origin}"
                                Dim hibahash As String = GetMD5Hash(hibaleiras)
                                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                                Return True
                            End If
                        Next
                    End If
                Catch ex As Exception
                    Logger.Log("⚠️ Opera Preferences parsing hiba: " & ex.Message)
                End Try
            End If

            ' Bővítmények vizsgálata
            If OperaExtensionsContainsSuspect() Then
                Dim hibaleiras As String = "Opera gyanús extension észlelve"
                Dim hibahash As String = GetMD5Hash(hibaleiras)
                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                Return True
            End If

            Return False
        Catch ex As Exception
            Logger.Log("❌ Opera ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    Private Function OperaExtensionsContainsSuspect() As Boolean
        Try
            Dim extDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Opera Software", "Opera Stable", "Extensions")
            If Not Directory.Exists(extDir) Then Return False
            For Each extFolder In Directory.GetDirectories(extDir)
                For Each verFolder In Directory.GetDirectories(extFolder)
                    Dim manifestPath = Path.Combine(verFolder, "manifest.json")
                    If File.Exists(manifestPath) Then
                        Dim manifestJson = File.ReadAllText(manifestPath)
                        If IsSuspectExtension(manifestJson) Then
                            Logger.Log($"❗ Opera extension gyanús: {manifestPath}")
                            Return True
                        End If
                    End If
                Next
            Next
            Return False
        Catch ex As Exception
            Logger.Log("⚠️ Opera extension parsing hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' BRAVE: Notifications + extensions
    Private Async Function BraveContainsSuspectAsync() As Task(Of Boolean)
        Try
            Logger.Log("▶ Brave vizsgálat indul...")
            Dim userDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BraveSoftware", "Brave-Browser", "User Data")
            If Not Directory.Exists(userDataPath) Then Return False

            For Each profileDir In Directory.GetDirectories(userDataPath)
                Dim prefPath = Path.Combine(profileDir, "Preferences")
                If Not File.Exists(prefPath) Then Continue For
                Try
                    Dim json = File.ReadAllText(prefPath)
                    Dim jObj = JObject.Parse(json)
                    Dim notis = jObj.SelectToken("profile.content_settings.exceptions.notifications")
                    If notis IsNot Nothing Then
                        For Each item In notis.Children(Of JProperty)()
                            Dim origin As String = item.Name
                            Dim setting As Integer = item.Value("setting")?.Value(Of Integer)()
                            If setting = 1 AndAlso Await IsSuspectDomainAsync(origin) Then
                                Logger.Log($"❗ Brave értesítés engedélyezve: {origin}")
                                ' Hibajelentés szerverre
                                Dim hibaleiras As String = $"Brave engedélyezett notification: {origin}"
                                Dim hibahash As String = GetMD5Hash(hibaleiras)
                                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                                Return True
                            End If
                        Next
                    End If
                Catch ex As Exception
                    Logger.Log("⚠️ Brave Preferences parsing hiba: " & ex.Message)
                End Try
            Next

            ' Bővítmények vizsgálata
            If BraveExtensionsContainsSuspect() Then
                Dim hibaleiras As String = "Brave gyanús extension észlelve"
                Dim hibahash As String = GetMD5Hash(hibaleiras)
                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)
                Return True
            End If

            Return False
        Catch ex As Exception
            Logger.Log("❌ Brave ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    Private Function BraveExtensionsContainsSuspect() As Boolean
        Try
            Dim extRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BraveSoftware", "Brave-Browser", "User Data")
            If Not Directory.Exists(extRoot) Then Return False
            For Each profDir In Directory.GetDirectories(extRoot)
                Dim extDir = Path.Combine(profDir, "Extensions")
                If Not Directory.Exists(extDir) Then Continue For
                For Each extFolder In Directory.GetDirectories(extDir)
                    For Each verFolder In Directory.GetDirectories(extFolder)
                        Dim manifestPath = Path.Combine(verFolder, "manifest.json")
                        If File.Exists(manifestPath) Then
                            Dim manifestJson = File.ReadAllText(manifestPath)
                            If IsSuspectExtension(manifestJson) Then
                                Logger.Log($"❗ Brave extension gyanús: {manifestPath}")
                                Return True
                            End If
                        End If
                    Next
                Next
            Next
            Return False
        Catch ex As Exception
            Logger.Log("⚠️ Brave extension parsing hiba: " & ex.Message)
            Return False
        End Try
    End Function

    ' HOSTS FÁJL ELLENŐRZÉS
    Private Async Function HostsContainsSuspectAsync() As Task(Of Boolean)
        Try
            Dim hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers\etc\hosts")
            If Not File.Exists(hostsPath) Then Return False

            Dim lines = File.ReadAllLines(hostsPath)
            For Each line In lines
                If line.ToLower().Contains("ad.") OrElse line.ToLower().Contains("doubleclick") OrElse line.ToLower().Contains("malware") Then
                    Logger.Log($"❗ Hosts fájl gyanús sor: {line}")

                    ' --- Hibajelentés szerverre ---
                    Dim hibaleiras As String = $"Hosts fájl gyanús sor: {line.Trim()}"
                    Dim hibahash As String = GetMD5Hash(hibaleiras)
                    Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                    Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                    Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)

                    Return True
                End If
            Next
            Return False
        Catch ex As Exception
            Logger.Log("❌ Hosts ellenőrzés hiba: " & ex.Message)
            Return False
        End Try
    End Function


    ' GYANÚS DOMAINEK ÉS BŐVÍTMÉNYEK SEGÉDFÜGGVÉNYEI
    Private Async Function IsSuspectDomainAsync(url As String) As Task(Of Boolean)
        Dim gyanusak As String() = {"suspect", "adware", "notify-bad", "spam-site", "push", "ads", "coupon"}
        For Each minta In gyanusak
            If url.ToLower().Contains(minta) Then
                Logger.Log($"⚠️ Gyanús domain észlelve: {url}")

                ' --- Hibajelentés szerverre ---
                Dim hibaleiras As String = $"Gyanús domain: {url}"
                Dim hibahash As String = GetMD5Hash(hibaleiras)
                Dim datum As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")
                Dim mac As String = NetworkHelper.GetPrimaryMacAddress()
                Await HttpService.JelentsHibatSzerverre(mac, hibaleiras, hibahash, datum)

                Return True
            End If
        Next
        Return False
    End Function


    Private Function IsSuspectExtension(jsonContent As String) As Boolean
        Dim mintak As String() = {"adblock", "coupon", "deal", "push", "notify", "offer", "malware", "ads", "promo"}
        For Each minta In mintak
            If jsonContent.ToLower().Contains(minta) Then Return True
        Next
        Return False
    End Function
    Public Function GetMD5Hash(input As String) As String
        Using md5 As MD5 = md5.Create()
            Dim inputBytes As Byte() = Encoding.UTF8.GetBytes(input)
            Dim hashBytes As Byte() = md5.ComputeHash(inputBytes)
            Return BitConverter.ToString(hashBytes).Replace("-", "").ToLower()
        End Using
    End Function
End Module
