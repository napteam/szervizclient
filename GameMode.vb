Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Public Module GameMode
    Public Function IsEnabled() As Boolean
        Try
            Return SettingsService.Beallitasok.GamerMod = 1 ' igazítsd a beállítás mezőhöz
        Catch
            Return False
        End Try
    End Function

    Public Function IsGameLikely(Optional curCpu As Double = 0) As Boolean
        If Not IsEnabled() Then Return False
        ' egyszerű heurisztika: teljes képernyős fókusz + magas CPU
        Dim full = IsForegroundFullscreen()
        Return (full AndAlso curCpu >= 60)
    End Function

    ' Minimalista fullscreen detektálás
    <DllImport("user32.dll")> Private Function GetForegroundWindow() As IntPtr : End Function
    <DllImport("user32.dll")> Private Function GetWindowRect(hWnd As IntPtr, ByRef rect As RECT) As Boolean : End Function
    <StructLayout(LayoutKind.Sequential)> Private Structure RECT : Public Left As Integer : Public Top As Integer : Public Right As Integer : Public Bottom As Integer : End Structure

    Private Function IsForegroundFullscreen() As Boolean
        Try
            Dim h = GetForegroundWindow()
            If h = IntPtr.Zero Then Return False

            Dim r As RECT
            If Not GetWindowRect(h, r) Then Return False

            ' Melyik kijelzőn van az ablak?
            Dim scr As Screen = Screen.FromHandle(h)
            If scr Is Nothing Then scr = Screen.PrimaryScreen

            ' Itt vanak a Left/Top/Right/Bottom értékek
            Dim bounds As Rectangle = scr.Bounds

            ' kis tolerancia a keretek / skálázás miatt
            Dim tol As Integer = 2

            Return Math.Abs(r.Left - bounds.Left) <= tol AndAlso
               Math.Abs(r.Top - bounds.Top) <= tol AndAlso
               Math.Abs(r.Right - bounds.Right) <= tol AndAlso
               Math.Abs(r.Bottom - bounds.Bottom) <= tol
        Catch
            Return False
        End Try
    End Function
End Module

