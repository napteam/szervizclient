Public Module ThemeManager
    Private _lastAppliedStatus As String = Nothing

    Public Enum AppTheme
        Light = 0
        Dark = 1
        WindowsDefault = 2
    End Enum

    Public Structure ThemeColors
        Public Property BackColor As Color
        Public Property ForeColor As Color
        Public Property AccentColor As Color
        Public Property PanelBackColor As Color
        Public Property ButtonBackColor As Color
        Public Property ChatBubbleUserBackColor As Color
        Public Property ChatBubbleAdminBackColor As Color
        Public Property ChatBubbleUserTextColor As Color
        Public Property ChatBubbleAdminTextColor As Color
        Public Property InfoPanelBackColor As Color
        Public Property InfoPanelForeColor As Color
        Public Property InfoPanelLinkColor As Color
        Public Property InfoPanelButtonBackColor As Color
        Public Property InfoPanelButtonForeColor As Color
    End Structure

    Public ReadOnly Property LightTheme As ThemeColors
        Get
            Return New ThemeColors With {
            .BackColor = Color.White,
            .ForeColor = Color.Black,
            .AccentColor = Color.FromArgb(0, 100, 221),
            .PanelBackColor = Color.FromArgb(245, 245, 245),
            .ButtonBackColor = Color.FromArgb(224, 233, 255),
            .ChatBubbleUserBackColor = Color.FromArgb(230, 242, 255),      ' halványkék buborék
            .ChatBubbleUserTextColor = Color.Black,
            .ChatBubbleAdminBackColor = Color.FromArgb(235, 235, 235),     ' világosszürke buborék
            .ChatBubbleAdminTextColor = Color.Black,
            .InfoPanelBackColor = Color.FromArgb(240, 245, 255),
            .InfoPanelForeColor = Color.FromArgb(30, 32, 37),
            .InfoPanelLinkColor = Color.FromArgb(0, 100, 221),
            .InfoPanelButtonBackColor = Color.LightSteelBlue,
            .InfoPanelButtonForeColor = Color.FromArgb(30, 32, 37)
        }
        End Get
    End Property


    Public ReadOnly Property DarkTheme As ThemeColors
        Get
            Return New ThemeColors With {
            .BackColor = Color.FromArgb(30, 32, 37),
            .ForeColor = Color.White,
            .AccentColor = Color.FromArgb(0, 122, 204),
            .PanelBackColor = Color.FromArgb(36, 40, 47),
            .ButtonBackColor = Color.FromArgb(55, 65, 80),
            .ChatBubbleUserBackColor = Color.FromArgb(0, 122, 204),         ' Saját: világosabb kék
            .ChatBubbleUserTextColor = Color.White,
            .ChatBubbleAdminBackColor = Color.FromArgb(55, 65, 80),         ' Admin: sötétkék-szürke
            .ChatBubbleAdminTextColor = Color.FromArgb(230, 234, 240),       ' Admin szöveg: világos szürke
            .InfoPanelBackColor = Color.FromArgb(233, 241, 252),    ' VILÁGOS háttér a jobb panelen!
            .InfoPanelForeColor = Color.FromArgb(30, 32, 37),       ' Sötétkék/fekete szöveg!
            .InfoPanelLinkColor = Color.FromArgb(0, 122, 204),       ' Sötétkék, jól látszik
            .InfoPanelButtonBackColor = Color.LightSteelBlue,            ' marad világos!
            .InfoPanelButtonForeColor = Color.FromArgb(30, 32, 37)       ' sötét szöveg gombon is
        }
        End Get
    End Property

    Public Function GetCurrentTheme() As ThemeColors
        Dim temaIndex As Integer = 0
        If SettingsService.Beallitasok IsNot Nothing Then
            temaIndex = SettingsService.Beallitasok.TemaIndex
        End If
        Select Case CType(temaIndex, AppTheme)
            Case AppTheme.Light : Return LightTheme
            Case AppTheme.Dark : Return DarkTheme
            Case AppTheme.WindowsDefault
                Return If(IsWindowsDarkMode(), DarkTheme, LightTheme)
            Case Else : Return LightTheme
        End Select
    End Function


    ' --- Windows rendszer dark mode lekérdezése ---
    Public Function IsWindowsDarkMode() As Boolean
        Try
            Using key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
            "Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
                Dim value = key?.GetValue("AppsUseLightTheme")
                Return (value IsNot Nothing AndAlso Convert.ToInt32(value) = 0)
            End Using
        Catch
            Return False
        End Try
    End Function

    ' --- ThemeManager modul végére ---
    Public Sub ApplyThemeToAllControls(parent As Control, theme As ThemeColors)
        If parent Is Nothing Then Return

        ' 💡 Globális kizárás – ha a vezérlőnek "no-theme" a Tag-je, kihagyjuk
        If parent.Tag IsNot Nothing AndAlso parent.Tag.ToString() = "no-theme" Then Return

        Try
            Dim eredetiBack = parent.BackColor
            Dim eredetiFore = parent.ForeColor

            ' Színek beállítása típus szerint
            Select Case True
                Case TypeOf parent Is Form OrElse TypeOf parent Is UserControl
                    parent.BackColor = theme.BackColor
                    parent.ForeColor = theme.ForeColor

                Case TypeOf parent Is Panel OrElse TypeOf parent Is FlowLayoutPanel OrElse TypeOf parent Is TableLayoutPanel
                    parent.BackColor = theme.PanelBackColor
                    parent.ForeColor = theme.ForeColor

                Case TypeOf parent Is Button
                    parent.BackColor = theme.ButtonBackColor
                    parent.ForeColor = theme.ForeColor

                Case TypeOf parent Is Label OrElse TypeOf parent Is LinkLabel
                    parent.ForeColor = theme.ForeColor
                    parent.BackColor = If(TypeOf parent.Parent Is Form, theme.BackColor, theme.PanelBackColor)

                Case TypeOf parent Is TextBox OrElse TypeOf parent Is RichTextBox
                    parent.BackColor = theme.BackColor
                    parent.ForeColor = theme.ForeColor

                Case TypeOf parent Is ComboBox
                    parent.BackColor = theme.BackColor
                    parent.ForeColor = theme.ForeColor

                Case TypeOf parent Is PictureBox
                    parent.BackColor = theme.PanelBackColor
            End Select



        Catch ex As Exception
            Logger.Log($"⚠️ Hiba ApplyThemeToAllControls közben: {ex.Message} – {parent?.Name}")
        End Try

        ' Rekurzív alkalmazás a gyerekekre
        For Each ctrl As Control In parent.Controls
            ApplyThemeToAllControls(ctrl, theme)
        Next
    End Sub





    Public Enum StatusTheme
        Normal
        Warning
        [Error]   ' Az Error kulcsszó VB.NET-ben speciális, ezért tedd szögletes zárójelbe: [Error]
    End Enum

    Private currentTheme As StatusTheme = StatusTheme.Normal

    Public Sub ApplyStatusTheme(theme As StatusTheme)
        If currentTheme = theme Then Return ' ⛔️ Nincs változás, kilépés

        currentTheme = theme
        Logger.Log($"{DateTime.Now:u} ThemeManager.ApplyStatusTheme meghívva: {theme}")

        Select Case theme
            Case StatusTheme.Normal
                SetStatusColor(Color.SteelBlue)
            Case StatusTheme.Warning
                SetStatusColor(Color.FromArgb(255, 140, 0)) ' Mély narancs!
            Case StatusTheme.Error
                SetStatusColor(Color.Red)
        End Select
    End Sub


    ' ThemeManager-ben, ez a helyes! (NEM nyúlsz formvezérlőhöz!)
    Private Sub SetStatusColor(c As Color)
        For Each f As Form In Application.OpenForms
            If TypeOf f Is FormDashboard Then
                Dim fd = DirectCast(f, FormDashboard)
                If fd.IsHandleCreated Then
                    fd.BeginInvoke(Sub() fd.SetStatusColor(c))
                End If
            End If
        Next
    End Sub


    ' Diagnosztikai eredmények alapján állítsa a státusz színt
    Public Sub FrissitsStatuszSzinDiagnosztikaAlapjan(hibak As List(Of String), figyelmeztetesek As List(Of String))
        If hibak IsNot Nothing AndAlso hibak.Count > 0 Then
            ApplyStatusTheme(StatusTheme.Error)
        ElseIf figyelmeztetesek IsNot Nothing AndAlso figyelmeztetesek.Count > 0 Then
            ApplyStatusTheme(StatusTheme.Warning)
        Else
            ApplyStatusTheme(StatusTheme.Normal)
        End If
    End Sub


End Module

