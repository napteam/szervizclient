Imports System.Runtime.CompilerServices
Imports System.Windows.Forms

Module MarqueeLabelExtensions

    ' Belső állapot a pöttyözős animációhoz
    Private Class LoadingState
        Public tm As Timer
        Public baseText As String
        Public stepN As Integer = 0
    End Class

    <Extension()>
    Public Sub StartLoading(ml As MarqueeLabel,
                            Optional baseText As String = "⏳ Napló betöltése",
                            Optional intervalMs As Integer = 350)
        ' Ha volt korábbi animáció, zárjuk le
        Dim prev = TryCast(ml.Tag, LoadingState)
        If prev IsNot Nothing AndAlso prev.tm IsNot Nothing Then
            RemoveHandler ml.Disposed, Nothing
            Try : prev.tm.Stop() : prev.tm.Dispose() : Catch : End Try
        End If

        Dim st As New LoadingState With {
            .tm = New Timer With {.Interval = Math.Max(100, intervalMs)},
            .baseText = baseText
        }

        AddHandler st.tm.Tick,
            Sub()
                st.stepN = (st.stepN + 1) Mod 4 ' 0..3
                ml.Text = st.baseText & New String("."c, st.stepN)
            End Sub

        AddHandler ml.Disposed,
            Sub()
                Try : st.tm.Stop() : st.tm.Dispose() : Catch : End Try
            End Sub

        ml.Tag = st
        ml.Text = baseText
        st.tm.Start()
    End Sub

    <Extension()>
    Public Sub StopLoading(ml As MarqueeLabel)
        Dim st = TryCast(ml.Tag, LoadingState)
        If st Is Nothing Then Return
        Try : st.tm.Stop() : st.tm.Dispose() : Catch : End Try
        ml.Tag = Nothing
    End Sub

    <Extension()>
    Public Async Function Flash(ml As MarqueeLabel,
                                message As String,
                                Optional holdMs As Integer = 1000) As Task
        Dim st = TryCast(ml.Tag, LoadingState)
        If st IsNot Nothing Then st.tm.Stop()

        Dim prevText = ml.Text
        ml.Text = message
        Await Task.Delay(Math.Max(250, holdMs))

        ml.Text = prevText
        If st IsNot Nothing Then st.tm.Start()
    End Function

End Module
