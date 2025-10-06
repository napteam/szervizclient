Imports System.Drawing ' Ezt add hozzá az Image és Bitmap típusok miatt
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Runtime.InteropServices
Imports LibVLCSharp.Shared
Imports LibVLCSharp.WinForms
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports SkiaSharp
Public Class FormReklam
    ' Dinamikus vezérlők
    Private PictureBox1 As New PictureBox()
    Private WithEvents Timer1 As New Timer()
    Private mediaItems As New List(Of Tuple(Of Object, String))
    Private currentIndex As Integer = 0
    Private mediaFolder As String = Path.Combine(Application.StartupPath, "reklamok")

    ' Videókezelés
    Private libVLC As LibVLC
    Private mediaPlayer As MediaPlayer
    Private videoView As VideoView

    ' Facebook panel
    Private facebookPanel As Panel

    Private Sub FormReklam_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' Téma lekérése
        Dim theme = ThemeManager.GetCurrentTheme()

        Try
            Core.Initialize()
            Me.FormBorderStyle = FormBorderStyle.None
            Me.WindowState = FormWindowState.Maximized
            Me.TopMost = True
            Me.BackColor = theme.BackColor

            ' Kép panel (full képernyő)
            PictureBox1.Dock = DockStyle.Fill
            PictureBox1.SizeMode = PictureBoxSizeMode.Zoom
            Me.Controls.Add(PictureBox1)

            ' Videó panel (full képernyő)
            videoView = New VideoView() With {.Dock = DockStyle.Fill}
            Me.Controls.Add(videoView)
            libVLC = New LibVLC()
            mediaPlayer = New MediaPlayer(libVLC)
            videoView.MediaPlayer = mediaPlayer
            AddHandler mediaPlayer.EndReached, AddressOf MediaEnded

            ' Facebook panel dinamikus
            facebookPanel = New Panel With {
                .Dock = DockStyle.Fill,
                .BackColor = theme.PanelBackColor,
                .AutoScroll = False,
                .Visible = False
            }
            Me.Controls.Add(facebookPanel)

            ' Időzítő
            Timer1.Interval = 8000
            AddHandler Timer1.Tick, Sub() MutatKovetkezot()
            Timer1.Start()

            ' Betöltés
            BetoltMediaListat()
            MutatKovetkezot()
        Catch ex As Exception
            MessageBox.Show("❌ Hiba: " & ex.Message)
            Me.Close()
        End Try
    End Sub




    Private Function LoadImageSmart(path As String) As Image
        Dim ext = System.IO.Path.GetExtension(path).ToLower()
        If ext = ".webp" Then
            Try
                Using fs As FileStream = File.OpenRead(path)
                    Using skBitmap As SkiaSharp.SKBitmap = SkiaSharp.SKBitmap.Decode(fs)
                        If skBitmap Is Nothing Then Return Nothing
                        Return SKBitmapToBitmap(skBitmap)
                    End Using
                End Using
            Catch ex As Exception
                Return Nothing
            End Try
        Else
            Return Image.FromFile(path)
        End If
    End Function

    ' Helper: SKBitmap → System.Drawing.Bitmap
    Private Function SKBitmapToBitmap(skBitmap As SkiaSharp.SKBitmap) As Bitmap
        If skBitmap Is Nothing Then Return Nothing

        Dim info As SkiaSharp.SKImageInfo = skBitmap.Info
        ' Hozzon létre egy új System.Drawing.Bitmap-et azonos méretekkel és pixelformátummal
        ' Fontos: A System.Drawing.Bitmap-nek 32bppPArgb formátumban kell lennie a Marshal.Copy-hoz,
        ' és hogy az RGB sorrend megfelelő legyen a SkiaSharp BGRA/RGBA-jához.
        Dim bmp As New Bitmap(info.Width, info.Height, PixelFormat.Format32bppPArgb)

        ' Zárolja a System.Drawing.Bitmap bitjeit a közvetlen memóriaeléréshez
        Dim data As BitmapData = bmp.LockBits(New Rectangle(0, 0, info.Width, info.Height),
                                            ImageLockMode.WriteOnly,
                                            PixelFormat.Format32bppPArgb)
        Try
            ' Hozzon létre egy bájttömböt, ami akkora, mint a kép pixeladatai
            Dim pixelBytes(info.BytesSize - 1) As Byte

            ' Olvassa be a pixeleket a SkiaSharp bitmapból a bájttömbbe
            ' Marshal.Copy(sourcePtr, destinationArray, startIndex, length)
            Marshal.Copy(skBitmap.GetPixels(), pixelBytes, 0, info.BytesSize)

            ' Másolja át a bájttömbből a System.Drawing.Bitmap memóriájába
            ' Marshal.Copy(sourceArray, startIndex, destinationPtr, length)
            Marshal.Copy(pixelBytes, 0, data.Scan0, info.BytesSize)

        Finally
            ' Mindig oldja fel a biteket, ha végzett, hogy feloldja a memóriazárat
            bmp.UnlockBits(data)
        End Try

        Return bmp
    End Function







    Private Sub BetoltMediaListat()
        mediaItems.Clear()

        ' Gépek
        Try
            Dim gepPath = Path.Combine(Application.StartupPath, "offline_knowledge.json")
            If File.Exists(gepPath) Then
                Dim tartalom = File.ReadAllText(gepPath)
                Dim gepek = JsonConvert.DeserializeObject(Of List(Of GepAdat))(tartalom)
                For Each g In gepek
                    If Not String.IsNullOrEmpty(g.kep) Then
                        Dim kepTeljesUt = Path.Combine(Application.StartupPath, "reklamok", g.kep)
                        If File.Exists(kepTeljesUt) Then
                            mediaItems.Add(Tuple.Create(DirectCast(kepTeljesUt, Object), "gep"))
                        Else
                            mediaItems.Add(Tuple.Create(DirectCast(g.nev, Object), "gep"))
                        End If
                    Else
                        mediaItems.Add(Tuple.Create(DirectCast(g.nev, Object), "gep"))
                    End If
                Next
            End If
        Catch ex As Exception
            ' Logger.Log... (elhagyva)
        End Try

        ' Reklám mappa
        If Directory.Exists(mediaFolder) Then
            For Each fajl In Directory.GetFiles(mediaFolder)
                If {".jpg", ".jpeg", ".png", ".bmp", ".webp", ".mp4", ".avi", ".wmv"}.Contains(Path.GetExtension(fajl).ToLower()) Then
                    mediaItems.Add(Tuple.Create(DirectCast(fajl, Object), "reklam"))
                End If
            Next
        End If

        ' Facebook posztok
        Try
            Dim fbJsonPath = Path.Combine(Application.StartupPath, "facebook_posts.json")
            If File.Exists(fbJsonPath) Then
                Dim fbText = File.ReadAllText(fbJsonPath, System.Text.Encoding.UTF8)
                Dim jObj = JObject.Parse(fbText)
                Dim posts = jObj("data")
                If posts IsNot Nothing Then
                    For Each post In posts
                        mediaItems.Add(Tuple.Create(DirectCast(post, Object), "facebook"))
                    Next
                End If
            End If
        Catch ex As Exception
            ' Logger.Log... (elhagyva)
        End Try

        ' Véletlenszerű sorrend
        Dim rnd As New Random()
        mediaItems = mediaItems.OrderBy(Function(x) rnd.Next()).ToList()

        If mediaItems.Count = 0 Then
            MessageBox.Show("⚠️ Nincs megjeleníthető tartalom.")
            Me.Close()
        End If
    End Sub

    Private Sub MutatKovetkezot()
        ' Itt is kell theme!
        Dim theme = ThemeManager.GetCurrentTheme()

        If mediaItems.Count = 0 Then Return

        Dim elem = mediaItems(currentIndex)
        currentIndex = (currentIndex + 1) Mod mediaItems.Count

        PictureBox1.Visible = False
        videoView.Visible = False
        facebookPanel.Visible = False

        Select Case elem.Item2
            Case "reklam"
                Dim filePath As String = CStr(elem.Item1)
                Dim ext = Path.GetExtension(filePath).ToLower()

                If {".mp4", ".avi", ".wmv"}.Contains(ext) Then
                    videoView.Visible = True
                    If mediaPlayer.IsPlaying Then mediaPlayer.Stop()
                    mediaPlayer.Play(New Media(libVLC, New Uri(filePath)))
                Else
                    Try
                        PictureBox1.Image = LoadImageSmart(filePath)

                    Catch ex As Exception
                        PictureBox1.Image = Nothing
                    End Try
                    PictureBox1.Visible = True
                End If

            Case "gep"
                Dim szovegVagyKep = elem.Item1
                If TypeOf szovegVagyKep Is String AndAlso File.Exists(CStr(szovegVagyKep)) Then
                    Try
                        PictureBox1.Image = LoadImageSmart(CStr(szovegVagyKep))
                    Catch ex As Exception
                        PictureBox1.Image = Nothing
                    End Try
                    PictureBox1.Visible = True
                Else
                    Dim bmp As New Bitmap(PictureBox1.Width, PictureBox1.Height)
                    Using g = Graphics.FromImage(bmp)
                        g.Clear(theme.BackColor)
                        Dim font = New Font("Segoe UI", 48, FontStyle.Bold)
                        Dim szoveg = szovegVagyKep.ToString()
                        Dim meret = g.MeasureString(szoveg, font)
                        g.DrawString(szoveg, font, Brushes.Yellow, (bmp.Width - meret.Width) / 2, (bmp.Height - meret.Height) / 2)
                    End Using
                    PictureBox1.Image = bmp
                    PictureBox1.Visible = True
                End If

            Case "facebook"
                Dim post = DirectCast(elem.Item1, JObject)
                Dim kepUrl = post("full_picture")?.ToString()
                Dim szoveg = post("message")?.ToString()

                facebookPanel.Controls.Clear()
                facebookPanel.BackColor = theme.PanelBackColor
                facebookPanel.Visible = True

                ' Kép (bal oldal)
                Dim kepBox As New PictureBox With {
                    .Left = 20,
                    .Top = 20,
                    .SizeMode = PictureBoxSizeMode.Zoom,
                    .Width = CInt(Me.ClientSize.Width * 0.45),
                    .Height = Me.ClientSize.Height - 40
                }
                If Not String.IsNullOrEmpty(kepUrl) Then
                    Try
                        Using web = New Net.WebClient()
                            Using stream = web.OpenRead(kepUrl)
                                kepBox.Image = Image.FromStream(stream)
                            End Using
                        End Using
                    Catch
                        kepBox.Image = Nothing
                    End Try
                End If

                ' Szöveges panel (jobb oldal, görgethető!)
                Dim scrollContainer As New Panel With {
                    .AutoScroll = True,
                    .Left = kepBox.Right + 40,
                    .Top = 20,
                    .Width = CInt(Me.ClientSize.Width * 0.45),
                    .Height = Me.ClientSize.Height - 40,
                    .BackColor = theme.PanelBackColor
                }

                ' Görgethető RichTextBox a szövegnek
                Dim szovegBox As New RichTextBox With {
                    .ReadOnly = True,
                    .BorderStyle = BorderStyle.None,
                    .BackColor = theme.PanelBackColor,
                    .ForeColor = theme.ForeColor,
                    .Font = New Font("Segoe UI", 18, FontStyle.Regular),
                    .Text = If(szoveg, "Nincs szöveg."),
                    .Left = 0,
                    .Top = 0,
                    .Width = scrollContainer.Width - 10,
                    .Height = scrollContainer.Height - 10,
                    .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right Or AnchorStyles.Bottom,
                    .ScrollBars = RichTextBoxScrollBars.Vertical
                }

                ' Facebook-link belül, ha van!
                Dim fbLink As New LinkLabel With {
                    .Text = "→ Facebook",
                    .Font = New Font("Segoe UI", 16, FontStyle.Underline),
                    .Left = 0,
                    .Top = 0,
                    .AutoSize = True
                }
                ' Link színek témához igazítva
                If theme.BackColor.GetBrightness() < 0.5 Then
                    fbLink.LinkColor = Color.CornflowerBlue
                    fbLink.ActiveLinkColor = Color.LightSkyBlue
                    fbLink.VisitedLinkColor = Color.MediumPurple
                    fbLink.ForeColor = Color.CornflowerBlue
                Else
                    fbLink.LinkColor = theme.AccentColor
                    fbLink.ActiveLinkColor = theme.AccentColor
                    fbLink.VisitedLinkColor = theme.AccentColor
                    fbLink.ForeColor = theme.AccentColor
                End If
                fbLink.Top = 8
                AddHandler fbLink.Click, Sub()
                                             Try
                                                 Process.Start(New ProcessStartInfo("https://www.facebook.com/napteamszerviz/") With {.UseShellExecute = True})
                                             Catch
                                             End Try
                                         End Sub

                scrollContainer.Controls.Add(fbLink)
                scrollContainer.Controls.Add(szovegBox)
                facebookPanel.Controls.Add(kepBox)
                facebookPanel.Controls.Add(scrollContainer)
                facebookPanel.BringToFront()
        End Select
    End Sub

    Private Sub MediaEnded(sender As Object, e As EventArgs)
        Me.Invoke(Sub() MutatKovetkezot())
    End Sub
End Class

Public Class GepAdat
    Public Property nev As String
    Public Property link As String
    Public Property ar As String
    Public Property kep As String
End Class
