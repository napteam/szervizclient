Imports System.Drawing
Imports System.Windows.Forms
Imports System.Runtime.InteropServices
Imports System.Reflection
Imports System.Drawing.Drawing2D

Partial Public Class NotifyForm
    Private messageLabel As Label
    Private closeTimer As New Timer()
    Private logoImage As Image

    Public Event Kattintas As EventHandler

    <DllImport("Gdi32.dll", EntryPoint:="CreateRoundRectRgn")>
    Private Shared Function CreateRoundRectRgn(l As Integer, t As Integer, r As Integer, b As Integer, w As Integer, h As Integer) As IntPtr
    End Function
    <DllImport("Gdi32.dll")>
    Private Shared Function DeleteObject(hObject As IntPtr) As Boolean
    End Function

    Public Sub New(uzenet As String)
        InitializeComponent()

        ' Alap UI
        FormBorderStyle = FormBorderStyle.None
        ShowInTaskbar = False
        TopMost = True
        Opacity = 0.95
        Width = 360 : Height = 120
        DoubleBuffered = True
        BackColor = Color.White

        ' Lekerekítés
        Dim hrgn = CreateRoundRectRgn(0, 0, Width, Height, 20, 20)
        Region = Region.FromHrgn(hrgn)
        DeleteObject(hrgn)

        ' Elhelyezés jobb alsó sarokban
        RepositionToBottomRight()

        ' Logó (ha nincs, nem baj)
        Try
            Using s = Assembly.GetExecutingAssembly().GetManifestResourceStream("NapTeamClient.twitter.png")
                If s IsNot Nothing Then logoImage = Image.FromStream(s)
            End Using
        Catch
        End Try

        ' Üzenet
        messageLabel = New Label With {
            .Text = uzenet,
            .Font = New Font("Segoe UI", 10, FontStyle.Regular),
            .ForeColor = Color.Black,  ' világos háttérhez
            .BackColor = Color.Transparent,
            .TextAlign = ContentAlignment.MiddleLeft,
            .Dock = DockStyle.Fill,
            .Padding = New Padding(90, 10, 10, 10)
        }
        Controls.Add(messageLabel)

        ' Kattintás bárhol
        AddHandler Me.Click, Sub() HandleClick()
        AddHandler messageLabel.Click, Sub() HandleClick()

        ' Auto-bezárás
        closeTimer.Interval = 8000
        AddHandler closeTimer.Tick, AddressOf CloseMe
    End Sub

    Private Sub HandleClick()
        RaiseEvent Kattintas(Me, EventArgs.Empty)
        CloseMe(Me, EventArgs.Empty)   ' azonnal zárjuk, ne maradjon fent
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        closeTimer.Stop()
        closeTimer.Start()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)

        ' Lágy világos háttér
        Dim rect = New Rectangle(0, 0, Width, Height)
        Using brush As New LinearGradientBrush(rect, Color.FromArgb(240, 245, 255), Color.White, 90.0F)
            e.Graphics.FillRectangle(brush, rect)
        End Using

        ' Logó
        If logoImage IsNot Nothing Then e.Graphics.DrawImage(logoImage, 20, 20, 48, 48)
    End Sub

    Private Sub CloseMe(sender As Object, e As EventArgs)
        closeTimer.Stop()
        Close()
    End Sub



    Private Sub RepositionToBottomRight()
        Dim wa = Screen.PrimaryScreen.WorkingArea
        Location = New Point(wa.Right - Width - 10, wa.Bottom - Height - 10)
    End Sub

    Public Sub ShowNotification()
        RepositionToBottomRight()
        closeTimer.Stop()
        closeTimer.Start()
        Show()
        Activate()
    End Sub
End Class
