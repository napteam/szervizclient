' HardwareSync.vb
Option Explicit On
Option Strict On

Imports System.Threading

Module HardwareSync
    ' === KÖZÖS LOCK AZ ÖSSZES LHM HOZZÁFÉRÉSHEZ ===
    Public ReadOnly LhmLock As New Object()

    ' === DIAGNOSZTIKA FUTÁS JELZŐ SZÁMLÁLÓ (0/1…N) ===
    Private _diagRunning As Integer = 0

    ''' <summary>Diagnosztika indul – növeli a futó diag számlálót.</summary>
    Public Sub MarkDiagStart()
        Interlocked.Increment(_diagRunning)
    End Sub

    ''' <summary>Diagnosztika vége – csökkenti a futó diag számlálót (nem engedi negatívba).</summary>
    Public Sub MarkDiagEnd()
        Dim v = Interlocked.Decrement(_diagRunning)
        If v < 0 Then
            Volatile.Write(_diagRunning, 0)
        End If
    End Sub

    ''' <summary>Igaz, ha bármennyi diagnosztika épp fut.</summary>
    Public Function IsDiagRunning() As Boolean
        Return Volatile.Read(_diagRunning) > 0
    End Function

    ' === KÉNYELMI WRAPPEREK A LOCK-HOZ ===
    Public Sub WithLhmLock(work As Action)
        SyncLock LhmLock
            work()
        End SyncLock
    End Sub

    Public Function WithLhmLock(Of T)(work As Func(Of T)) As T
        SyncLock LhmLock
            Return work()
        End SyncLock
    End Function

    Public Function TryWithLhmLock(work As Action, timeoutMs As Integer) As Boolean
        If Monitor.TryEnter(LhmLock, timeoutMs) Then
            Try
                work()
                Return True
            Finally
                Monitor.Exit(LhmLock)
            End Try
        End If
        Return False
    End Function

    Public Function TryWithLhmLock(Of T)(work As Func(Of T), timeoutMs As Integer, ByRef result As T) As Boolean
        If Monitor.TryEnter(LhmLock, timeoutMs) Then
            Try
                result = work()
                Return True
            Finally
                Monitor.Exit(LhmLock)
            End Try
        End If
        result = Nothing
        Return False
    End Function

    ' === LHM "KAPU" – EZEKNEK IS A MODULON BELÜL KELL LENNIÜK! ===
    Public Function TryEnterLhmGate(timeoutMs As Integer) As Boolean
        Return Monitor.TryEnter(LhmLock, timeoutMs)
    End Function

    Public Sub ExitLhmGate()
        Monitor.Exit(LhmLock)
    End Sub

    ' === DIAG SCOPE (garantált start/end Using-gal) ===
    Public NotInheritable Class DiagScope
        Implements IDisposable
        Private disposed As Boolean = False

        Public Sub New()
            MarkDiagStart()
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            If Not disposed Then
                MarkDiagEnd()
                disposed = True
            End If
        End Sub
    End Class
End Module
