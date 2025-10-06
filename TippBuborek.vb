Imports System.Windows.Forms
Imports System.Drawing
Imports System.Drawing.Drawing2D

Public Class TippBuborek
    Inherits UserControl

    Private lblTipp As Label

    Public Sub New()
        Me.BackColor = Color.White
        Me.BorderStyle = BorderStyle.None
        Me.Padding = New Padding(14, 10, 14, 10)
        Me.Height = 44
        Me.Width = 340
        Me.DoubleBuffered = True

        lblTipp = New Label()
        lblTipp.AutoSize = False
        lblTipp.Dock = DockStyle.Fill
        lblTipp.Font = New Font("Segoe UI", 8, FontStyle.Bold)
        lblTipp.ForeColor = Color.FromArgb(35, 45, 60)
        lblTipp.BackColor = Color.Transparent
        lblTipp.TextAlign = ContentAlignment.MiddleLeft

        Me.Controls.Add(lblTipp)
    End Sub

    Public Property TippSzoveg As String
        Get
            Return lblTipp.Text
        End Get
        Set(value As String)
            lblTipp.Text = value
        End Set
    End Property

    ' Lekerekített szélű panel kirajzolása
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        Dim corner As Integer = 16
        Using pen As New Pen(Color.LightGray, 2)
            Using brush As New SolidBrush(Me.BackColor)
                Dim rect As Rectangle = New Rectangle(0, 0, Me.Width - 1, Me.Height - 1)
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                Using path As GraphicsPath = GetRoundedRect(rect, corner)
                    e.Graphics.FillPath(brush, path)
                    e.Graphics.DrawPath(pen, path)
                End Using
            End Using
        End Using
    End Sub

    Private Function GetRoundedRect(rect As Rectangle, radius As Integer) As GraphicsPath
        Dim path As New GraphicsPath()
        path.AddArc(rect.Left, rect.Top, radius, radius, 180, 90)
        path.AddArc(rect.Right - radius, rect.Top, radius, radius, 270, 90)
        path.AddArc(rect.Right - radius, rect.Bottom - radius, radius, radius, 0, 90)
        path.AddArc(rect.Left, rect.Bottom - radius, radius, radius, 90, 90)
        path.CloseFigure()
        Return path
    End Function

    ' TippBuborek osztályban:
    Public Sub ApplyTheme(theme As ThemeManager.ThemeColors)
        Me.BackColor = theme.PanelBackColor
        Me.ForeColor = theme.ForeColor
        lblTipp.ForeColor = theme.ForeColor
        lblTipp.BackColor = Color.Transparent
        Me.Invalidate() ' Rajzold újra!
    End Sub
End Class

