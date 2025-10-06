Option Explicit On
Option Strict On

' Csak alias, hogy ne legyen "Computer is ambiguous"
Imports LhmComputer = LibreHardwareMonitor.Hardware.Computer
Imports LhmHW = LibreHardwareMonitor.Hardware
Imports System.Management

Module LhmHost
    Private ReadOnly _lock As New Object()
    Private _current As LhmComputer = Nothing
    Private _opened As Boolean = False

    ' Lazán létrehozza és megpróbálja megnyitni (egyszer).
    Public ReadOnly Property Computer As LhmComputer
        Get
            SyncLock _lock
                If _current Is Nothing Then
                    _current = New LhmComputer() With {
                        .IsCpuEnabled = True,
                        .IsGpuEnabled = True,
                        .IsMotherboardEnabled = True,
                        .IsMemoryEnabled = True,
                        .IsStorageEnabled = True,
                        .IsNetworkEnabled = True,
                        .IsControllerEnabled = False, ' ← WMI érzékeny
                        .IsBatteryEnabled = False     ' ← Win32_Battery gondot okozhat
                    }
                    SafeOpen_NoThrow(_current)
                End If
                Return _current
            End SyncLock
        End Get
    End Property

    Public ReadOnly Property IsOpen As Boolean
        Get
            SyncLock _lock
                Return _opened AndAlso _current IsNot Nothing
            End SyncLock
        End Get
    End Property

    ' Biztonságos megnyitás: InvalidClass lenyelése, minden más logolható.
    Private Sub SafeOpen_NoThrow(c As LhmComputer)
        If c Is Nothing Then Exit Sub
        Try
            c.Open()
            _opened = True
        Catch ex As ManagementException When ex.ErrorCode = ManagementStatus.InvalidClass
            ' Pl. Win32_Battery hiányzik – a többi modul ettől még használható
            _opened = True
        Catch
            ' Más hiba: ha akarod, logold.
            _opened = False
        End Try
    End Sub

    ' Külső példány publikálása
    Public Sub Publish(comp As LhmComputer, Optional disposeOld As Boolean = False)
        If comp Is Nothing Then Throw New ArgumentNullException(NameOf(comp))
        SyncLock _lock
            If disposeOld AndAlso _current IsNot Nothing Then
                Try : _current.Close() : Catch : End Try
            End If
            _current = comp
            SafeOpen_NoThrow(_current)
        End SyncLock
    End Sub

    Public Function TryGet(ByRef comp As LhmComputer) As Boolean
        SyncLock _lock
            comp = _current
            Return comp IsNot Nothing
        End SyncLock
    End Function

    Public Function WithCurrent(action As Action(Of LhmComputer)) As Boolean
        If action Is Nothing Then Throw New ArgumentNullException(NameOf(action))
        Dim c As LhmComputer = Nothing
        If Not TryGet(c) Then Return False
        action(c)
        Return True
    End Function

    Public Sub Shutdown()
        SyncLock _lock
            If _current IsNot Nothing Then
                Try : _current.Close() : Catch : End Try
                _current = Nothing
            End If
            _opened = False
        End SyncLock
    End Sub
End Module
