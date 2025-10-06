Imports System.ComponentModel
Imports System.Drawing.Drawing2D

Public Class TriSwitch
    Inherits UserControl
    Public Sub New()
        InitializeComponent()
        Me.Size = New Size(120, 34)
        Me.DoubleBuffered = True
        Me.Font = New Font("Segoe UI", 8.5F, FontStyle.Bold)
        Me.BackColor = Color.Transparent
        ApplyTheme(ThemeManager.GetCurrentTheme())
    End Sub
    Public Enum SwitchStateEnum
        Ki
        Auto
        Be
    End Enum


    Private _state As SwitchStateEnum = SwitchStateEnum.Auto
    <Browsable(True)>
    Public Property SwitchState As SwitchStateEnum
        Get
            Return _state
        End Get
        Set(value As SwitchStateEnum)
            _state = value
            Invalidate()
            RaiseEvent StateChanged(Me, EventArgs.Empty)
        End Set
    End Property

    Public Event StateChanged As EventHandler

    Private ReadOnly states As String() = {"Ki", "Auto", "Be"}
    Private hoveredIndex As Integer = -1



    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias

        Dim buttonWidth = Width \ 3
        For i = 0 To 2
            Dim rect = New Rectangle(i * buttonWidth, 0, buttonWidth - 1, Height - 1)

            Dim baseColor As Color
            If i = SwitchState Then
                baseColor = _theme.AccentColor
            ElseIf i = hoveredIndex Then
                baseColor = If(_theme.BackColor.GetBrightness() < 0.5, Color.FromArgb(60, 60, 80), Color.LightGray)
            Else
                baseColor = _theme.PanelBackColor
            End If

            Dim radius = 16

            Using b As New SolidBrush(baseColor),
              pen As New Pen(Color.Gray),
              path As GraphicsPath = RoundedRect(rect, radius)

                g.FillPath(b, path)
                g.DrawPath(pen, path)
            End Using

            Dim textCol As Brush = If(i = SwitchState, Brushes.White, New SolidBrush(_theme.ForeColor))
            Dim textSize = g.MeasureString(states(i), Font)
            Dim textPoint = New PointF(
            rect.X + (rect.Width - textSize.Width) / 2,
            rect.Y + (rect.Height - textSize.Height) / 2)
            g.DrawString(states(i), Font, textCol, textPoint)
        Next
    End Sub


    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        hoveredIndex = e.X \ (Width \ 3)
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        hoveredIndex = -1
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
        Dim index = e.X \ (Width \ 3)
        SwitchState = CType(index, SwitchStateEnum)
    End Sub
    Public Sub ApplyTheme(theme As ThemeManager.ThemeColors)
        _theme = theme
        Invalidate()
    End Sub

    Private _theme As ThemeManager.ThemeColors = ThemeManager.LightTheme
    Private Function RoundedRect(rect As Rectangle, radius As Integer) As GraphicsPath
        Dim path As New GraphicsPath()
        path.AddArc(rect.X, rect.Y, radius, radius, 180, 90)
        path.AddArc(rect.Right - radius, rect.Y, radius, radius, 270, 90)
        path.AddArc(rect.Right - radius, rect.Bottom - radius, radius, radius, 0, 90)
        path.AddArc(rect.X, rect.Bottom - radius, radius, radius, 90, 90)
        path.CloseFigure()
        Return path
    End Function
End Class

