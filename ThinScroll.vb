Imports System.Windows.Forms
Imports System.Drawing
Imports System.Drawing.Drawing2D

' Használat:
'   host.AutoScroll = False
'   content.Dock = Top, AutoSize=True, AutoScroll=False
'   sc = ThinScroll.Attach(host, content, thickness:=4, hideBar:=True/False)
'   sc.Detach() a form zárásakor
Public Class ThinScroll
    Private ReadOnly host As Panel
    Private ReadOnly content As Control
    Private ReadOnly thickness As Integer
    Private ReadOnly hideBar As Boolean

    Private ReadOnly bar As Panel ' Nothing lehet hide módban
    Private ReadOnly thumb As Panel ' Nothing lehet hide módban

    Private _value As Integer
    Private isDragging As Boolean
    Private dragStartY As Integer
    Private valueAtDragStart As Integer
    Private hover As Boolean

    Private Sub New(h As Panel, c As Control, t As Integer, Optional hide As Boolean = False)
        host = h
        content = c
        hideBar = hide
        thickness = Math.Max(2, Math.Min(12, t))

        If host Is Nothing OrElse content Is Nothing Then Throw New ArgumentNullException()

        ' host.AutoScroll = False stb.
        host.AutoScroll = False
        AddHandler host.Resize, AddressOf Host_SizeChanged
        AddHandler host.ControlRemoved, AddressOf Host_ControlChanged
        AddHandler host.ControlAdded, AddressOf Host_ControlChanged
        AddHandler host.MouseWheel, AddressOf Host_MouseWheel


        AddHandler content.Resize, AddressOf Host_SizeChanged
        For Each ch As Control In content.Controls
            AddHandler ch.Resize, AddressOf Host_SizeChanged
        Next
        ' görgő esemény a contenten és az ÖSSZES jelenlegi gyerekén
        AddHandler content.MouseWheel, AddressOf Host_MouseWheel
        HookWheelHandlers(content)

        ' ha új gyerek kerül a contentre, arra is ráakasztjuk
        AddHandler content.ControlAdded,
            Sub(sender As Object, e As ControlEventArgs)
                HookWheelHandlers(e.Control)
                Host_SizeChanged(sender, EventArgs.Empty) ' layout frissítés
            End Sub
        ' görgő esemény a contenten és az összes jelenlegi gyerekén
        AddHandler content.MouseWheel, AddressOf Host_MouseWheel
        HookWheelHandlers(content)

        ' új gyerek esetén is kössük rá / vegyük le
        AddHandler content.ControlAdded,
            Sub(sender As Object, e As ControlEventArgs)
                HookWheelHandlers(e.Control)
                Host_SizeChanged(sender, EventArgs.Empty)
            End Sub

        AddHandler content.ControlRemoved,
            Sub(sender As Object, e As ControlEventArgs)
                UnhookWheelHandlers(e.Control)
                Host_SizeChanged(sender, EventArgs.Empty)
            End Sub
        If Not hideBar Then
            bar = New Panel With {
                .Dock = DockStyle.Right,
                .Width = thickness,
                .BackColor = Color.FromArgb(28, 28, 28),
                .Margin = New Padding(0)
            }
            host.Controls.Add(bar)
            bar.BringToFront()

            AddHandler bar.MouseEnter, Sub(sender As Object, e As EventArgs)
                                           hover = True
                                           bar.Invalidate()
                                       End Sub
            AddHandler bar.MouseLeave, Sub(sender As Object, e As EventArgs)
                                           hover = False
                                           bar.Invalidate()
                                       End Sub
            AddHandler bar.Paint, AddressOf Bar_Paint

            thumb = New Panel With {
                .Width = thickness,
                .Height = 32,
                .BackColor = Color.FromArgb(90, 170, 255),
                .Margin = New Padding(0)
            }
            bar.Controls.Add(thumb)
            thumb.BringToFront()

            AddHandler thumb.MouseDown, AddressOf Thumb_MouseDown
            AddHandler thumb.MouseMove, AddressOf Thumb_MouseMove
            AddHandler thumb.MouseUp, AddressOf Thumb_MouseUp
            AddHandler thumb.Paint, AddressOf Thumb_Paint
        End If

        LayoutAll()
    End Sub
    ' --- Görgő handler bekötése rekurzívan minden gyerekre ---
    Private Sub HookWheelHandlers(ctrl As Control)
        If ctrl Is Nothing OrElse ctrl.IsDisposed Then Exit Sub
        AddHandler ctrl.MouseWheel, AddressOf Host_MouseWheel
        For Each ch As Control In ctrl.Controls
            HookWheelHandlers(ch)
        Next
    End Sub

    ' --- (szép lezárás) handler levétele rekurzívan ---
    Private Sub UnhookWheelHandlers(ctrl As Control)
        If ctrl Is Nothing Then Exit Sub
        Try : RemoveHandler ctrl.MouseWheel, AddressOf Host_MouseWheel : Catch : End Try
        For Each ch As Control In ctrl.Controls
            UnhookWheelHandlers(ch)
        Next
    End Sub
    Public Shared Function Attach(hostPanel As Panel, content As Control, Optional thickness As Integer = 4, Optional hideBar As Boolean = False) As ThinScroll
        Return New ThinScroll(hostPanel, content, thickness, hideBar)
    End Function


    ' ================= belső logika =================
    Private Sub Host_SizeChanged(sender As Object, e As EventArgs)
        SafeLayout()
    End Sub

    Private Sub Host_ControlChanged(sender As Object, e As ControlEventArgs)
        SafeLayout()
    End Sub

    Private Sub Host_MouseWheel(sender As Object, e As MouseEventArgs)
        If e Is Nothing Then Exit Sub
        ScrollByDelta(-e.Delta)
    End Sub

    Private Sub ScrollByDelta(delta As Integer)
        If Not SafeReady() Then Return
        Dim stepPx As Integer = Math.Max(24, Math.Max(1, host.ClientSize.Height \ 6))
        Dim deltaPx As Integer = Math.Sign(delta) * stepPx
        SetValue(_value + deltaPx)
    End Sub

    Private Sub SetValue(val As Integer)
        If Not SafeReady() Then Return
        Dim contentHeight As Integer = Math.Max(content.Height, content.PreferredSize.Height)
        Dim viewHeight As Integer = Math.Max(0, host.ClientSize.Height)
        Dim maxVal As Integer = Math.Max(0, contentHeight - viewHeight)
        _value = Math.Max(0, Math.Min(maxVal, val))
        LayoutAll()
    End Sub

    Private Sub LayoutAll()
        If Not SafeReady() Then Return

        Dim contentHeight As Integer = Math.Max(content.Height, content.PreferredSize.Height)
        Dim viewHeight As Integer = Math.Max(0, host.ClientSize.Height)

        ' Láthatatlan mód: ne nyúlj a bar/thumb-hoz
        If hideBar OrElse bar Is Nothing OrElse thumb Is Nothing Then
            Dim maxVal As Integer = Math.Max(0, contentHeight - viewHeight)
            If _value > maxVal Then _value = maxVal
            content.Top = -_value
            Return
        End If

        ' Látható sáv
        Dim needBar As Boolean = (contentHeight > viewHeight + 1)
        bar.Visible = needBar
        If Not needBar Then
            _value = 0
            content.Top = 0
            Return
        End If

        Dim ratio As Single = CSng(viewHeight) / Math.Max(1, contentHeight)
        thumb.Height = Math.Max(24, CInt(Math.Floor(viewHeight * ratio)))

        Dim maxVal2 As Integer = Math.Max(0, contentHeight - viewHeight)
        If _value > maxVal2 Then _value = maxVal2

        Dim track As Integer = Math.Max(0, bar.ClientSize.Height - thumb.Height)
        Dim y As Integer = 0
        If maxVal2 > 0 AndAlso track > 0 Then
            y = CInt((_value / maxVal2) * track)
        End If
        thumb.Top = y

        content.Top = -_value
    End Sub

    ' ===== helper-ek =====
    Private Function SafeReady() As Boolean
        If host Is Nothing OrElse content Is Nothing Then Return False
        If host.IsDisposed OrElse content.IsDisposed Then Return False
        Return True
    End Function

    Private Sub SafeLayout()
        Try
            LayoutAll()
        Catch
            ' swallow
        End Try
    End Sub

    Private Sub Thumb_MouseDown(sender As Object, e As MouseEventArgs)
        If Not SafeReady() Then Return
        If e Is Nothing OrElse e.Button <> MouseButtons.Left Then Return
        isDragging = True
        dragStartY = Cursor.Position.Y
        valueAtDragStart = _value
        Try : thumb.Capture = True : Catch : End Try
    End Sub

    Private Sub Thumb_MouseMove(sender As Object, e As MouseEventArgs)
        If Not SafeReady() OrElse Not isDragging Then Return

        Dim contentHeight As Integer = Math.Max(content.Height, content.PreferredSize.Height)
        Dim viewHeight As Integer = Math.Max(0, host.ClientSize.Height)
        Dim maxVal As Integer = Math.Max(0, contentHeight - viewHeight)

        If bar Is Nothing OrElse thumb Is Nothing Then Return
        Dim track As Integer = Math.Max(0, bar.ClientSize.Height - thumb.Height)
        If track <= 0 OrElse maxVal <= 0 Then Return

        Dim dy As Integer = Cursor.Position.Y - dragStartY
        Dim valDelta As Integer = CInt((dy / Math.Max(1.0F, track)) * maxVal)
        SetValue(valueAtDragStart + valDelta)
    End Sub

    Private Sub Thumb_MouseUp(sender As Object, e As MouseEventArgs)
        isDragging = False
        Try
            If thumb IsNot Nothing Then thumb.Capture = False
        Catch : End Try
    End Sub

    Private Sub Bar_Paint(sender As Object, e As PaintEventArgs)
        If bar Is Nothing OrElse e Is Nothing Then Return
        Dim g = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim bg = If(hover, Color.FromArgb(40, 40, 40), Color.FromArgb(28, 28, 28))
        Using b As New SolidBrush(bg)
            g.FillRectangle(b, bar.ClientRectangle)
        End Using
    End Sub

    Private Sub Thumb_Paint(sender As Object, e As PaintEventArgs)
        If thumb Is Nothing OrElse e Is Nothing Then Return
        Dim g = e.Graphics
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim rect = New Rectangle(0, 0, Math.Max(0, thumb.Width - 1), Math.Max(0, thumb.Height - 1))
        Using b As New SolidBrush(Color.FromArgb(90, 170, 255))
            g.FillRectangle(b, rect)
        End Using
        Using pen As New Pen(Color.FromArgb(32, Color.Black))
            g.DrawRectangle(pen, rect)
        End Using
    End Sub
End Class
