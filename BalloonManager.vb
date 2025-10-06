Imports System.Windows.Forms

Public Module BalloonManager
    Private _tray As NotifyIcon

    ' Ezt egyszer kell meghívni, amikor létrejön a trayIcon
    Public Sub Init(trayIcon As NotifyIcon)
        _tray = trayIcon
    End Sub

    Public Sub ShowBalloon(title As String, message As String, icon As ToolTipIcon)
        If _tray Is Nothing Then Exit Sub
        Try
            _tray.BalloonTipTitle = title
            _tray.BalloonTipText = message
            _tray.BalloonTipIcon = icon
            _tray.ShowBalloonTip(8000)
        Catch
            ' csendes fallback, nehogy dobjon a Shared hívásból
        End Try
    End Sub
End Module

