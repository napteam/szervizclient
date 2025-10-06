Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Public Class MarqueeLabel
    Inherits Control

    Private ReadOnly t As New Timer() With {.Interval = 20} ' ~50 FPS
    Private _offset As Integer = 0
    Private _speed As Integer = 2            ' px/tick
    Private _gap As Integer = 60             ' két példány közti rés
    Private _pauseOnHover As Boolean = True
    Private _scrollLeft As Boolean = True
    Private _textColor As Color = Color.Empty
    Private _measure As Size = Size.Empty

    ' Kiemelt háttér sáv
    Private _highlightEnabled As Boolean = True
    Private _cornerRadius As Integer = 10
    Private _bandPadding As Integer = 10
    Private _bgTop As Color = Color.FromArgb(60, 30, 144, 255)
    Private _bgBottom As Color = Color.FromArgb(40, 20, 90, 180)
    Private _bgBorder As Color = Color.FromArgb(140, 255, 255, 255)

    ' Kiférő szöveg középre
    Private _centerWhenFits As Boolean = True

    Public Sub New()
        SetStyle(ControlStyles.AllPaintingInWmPaint Or
                 ControlStyles.UserPaint Or
                 ControlStyles.OptimizedDoubleBuffer Or
                 ControlStyles.ResizeRedraw Or
                 ControlStyles.SupportsTransparentBackColor, True)

        DoubleBuffered = True
        BackColor = Color.Transparent
        Height = 30
        Width = 280

        AddHandler t.Tick, AddressOf OnTick
        AddHandler Me.MouseEnter, Sub() If _pauseOnHover Then t.Stop()
        AddHandler Me.MouseLeave, Sub() If _pauseOnHover Then t.Start()

        t.Start()
    End Sub

    Protected Overrides ReadOnly Property DefaultSize As Size
        Get
            Return New Size(280, 30)
        End Get
    End Property

    ' ----------------- Tulajdonságok -----------------
    Public Property ScrollSpeed As Integer
        Get
            Return _speed
        End Get
        Set(value As Integer)
            _speed = Math.Max(1, value)
        End Set
    End Property

    Public Property Gap As Integer
        Get
            Return _gap
        End Get
        Set(value As Integer)
            _gap = Math.Max(10, value)
        End Set
    End Property

    Public Property PauseOnHover As Boolean
        Get
            Return _pauseOnHover
        End Get
        Set(value As Boolean)
            _pauseOnHover = value : End Set
    End Property

    Public Property ScrollLeft As Boolean
        Get
            Return _scrollLeft
        End Get
        Set(value As Boolean)
            _scrollLeft = value : End Set
    End Property

    Public Property TextColor As Color
        Get
            Return If(_textColor.IsEmpty, Me.ForeColor, _textColor)
        End Get
        Set(value As Color)
            _textColor = value : Invalidate() : End Set
    End Property

    Public Property HighlightEnabled As Boolean
        Get
            Return _highlightEnabled
        End Get
        Set(value As Boolean)
            _highlightEnabled = value
            Invalidate()
        End Set
    End Property

    Public Property CenterWhenFits As Boolean
        Get
            Return _centerWhenFits
        End Get
        Set(value As Boolean)
            _centerWhenFits = value
            Invalidate()
        End Set
    End Property

    Public Property CornerRadius As Integer
        Get
            Return _cornerRadius
        End Get
        Set(value As Integer)
            _cornerRadius = Math.Max(0, value)
            Invalidate()
        End Set
    End Property

    Public Property BandPadding As Integer
        Get
            Return _bandPadding
        End Get
        Set(value As Integer)
            _bandPadding = Math.Max(0, value)
            Invalidate()
        End Set
    End Property

    Public Property HighlightColorTop As Color
        Get
            Return _bgTop
        End Get
        Set(value As Color)
            _bgTop = value : Invalidate()
        End Set
    End Property

    Public Property HighlightColorBottom As Color
        Get
            Return _bgBottom
        End Get
        Set(value As Color)
            _bgBottom = value
            Invalidate()
        End Set
    End Property

    Public Property HighlightBorderColor As Color
        Get
            Return _bgBorder
        End Get
        Set(value As Color)
            _bgBorder = value
            Invalidate()
        End Set
    End Property

    ' ----------------- Életciklus -----------------
    Protected Overrides Sub OnParentChanged(e As EventArgs)
        MyBase.OnParentChanged(e)
        ' automatikus kontraszt: ha sötét szülő, legyen világos szöveg
        Try
            If _textColor.IsEmpty AndAlso Parent IsNot Nothing AndAlso Parent.BackColor.GetBrightness() < 0.5 Then
                Me.ForeColor = Color.WhiteSmoke
            End If
        Catch
        End Try
    End Sub

    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e)
        UpdateTextMeasure()
    End Sub

    Protected Overrides Sub OnFontChanged(e As EventArgs)
        MyBase.OnFontChanged(e)
        UpdateTextMeasure()
    End Sub

    Protected Overrides Sub OnVisibleChanged(e As EventArgs)
        MyBase.OnVisibleChanged(e)
        UpdateTextMeasure()
    End Sub

    Private Sub UpdateTextMeasure()
        If String.IsNullOrEmpty(Text) Then
            _measure = Size.Empty
        Else
            _measure = TextRenderer.MeasureText(Text, Font,
                      New Size(Integer.MaxValue, Integer.MaxValue),
                      TextFormatFlags.NoPadding)
        End If
        _offset = 0
        Invalidate()
    End Sub

    Private Sub OnTick(sender As Object, e As EventArgs)
        If _measure.Width <= Width OrElse _measure.Width = 0 Then
            Invalidate()
            Return
        End If

        Dim cycle As Integer = _measure.Width + _gap
        If _scrollLeft Then
            _offset = (_offset + _speed) Mod cycle
        Else
            _offset -= _speed
            If _offset < 0 Then _offset += cycle
        End If
        Invalidate()
    End Sub

    ' ----------------- Rajzolás -----------------
    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias

        ' Kiemelt sáv (lekerekített, halvány border)
        If _highlightEnabled Then
            Using path As GraphicsPath = RoundRectPath(New Rectangle(0, 0, Width - 1, Height - 1), _cornerRadius),
                  br As New LinearGradientBrush(ClientRectangle, _bgTop, _bgBottom, LinearGradientMode.Vertical),
                  pen As New Pen(_bgBorder, 1.5F)
                e.Graphics.FillPath(br, path)
                e.Graphics.DrawPath(pen, path)
            End Using
        ElseIf BackColor <> Color.Transparent Then
            e.Graphics.Clear(BackColor)
        End If

        If _measure = Size.Empty AndAlso Not String.IsNullOrEmpty(Text) Then
            _measure = TextRenderer.MeasureText(Text, Font,
                      New Size(Integer.MaxValue, Integer.MaxValue),
                      TextFormatFlags.NoPadding)
        End If

        Dim y As Integer = Math.Max(0, (Height - _measure.Height) \ 2)
        Dim colorToUse As Color = If(_textColor.IsEmpty, Me.ForeColor, _textColor)

        If _measure.Width <= Width OrElse _measure.Width = 0 Then
            ' kifér → középre (ha be van kapcsolva)
            Dim x As Integer = If(_centerWhenFits, Math.Max(_bandPadding, (Width - _measure.Width) \ 2), _bandPadding)
            TextRenderer.DrawText(e.Graphics, Text, Font, New Point(x, y), colorToUse, TextFormatFlags.NoPadding)
            Return
        End If

        ' futó szöveg – két példány
        Dim cycle As Integer = _measure.Width + _gap
        Dim x0 As Integer = If(_scrollLeft, -_offset + _bandPadding, Width - _measure.Width - _bandPadding + _offset)
        Dim x1 As Integer = If(_scrollLeft, x0 + cycle, x0 - cycle)

        TextRenderer.DrawText(e.Graphics, Text, Font, New Point(x0, y), colorToUse, TextFormatFlags.NoPadding)
        TextRenderer.DrawText(e.Graphics, Text, Font, New Point(x1, y), colorToUse, TextFormatFlags.NoPadding)
    End Sub

    Private Shared Function RoundRectPath(r As Rectangle, radius As Integer) As GraphicsPath
        Dim gp As New GraphicsPath()
        If radius <= 0 Then
            gp.AddRectangle(r) : gp.CloseFigure() : Return gp
        End If
        Dim d = radius * 2
        gp.AddArc(r.Left, r.Top, d, d, 180, 90)
        gp.AddArc(r.Right - d, r.Top, d, d, 270, 90)
        gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
        gp.AddArc(r.Left, r.Bottom - d, d, d, 90, 90)
        gp.CloseFigure()
        Return gp
    End Function

    ' Kézi indítás/leállítás (ha kell)
    Public Sub Start()
        If Not t.Enabled Then
            t.Start()
        End If
    End Sub
    Public Sub [Stop]()
        If t.Enabled Then
            t.Stop()
        End If
    End Sub
End Class

