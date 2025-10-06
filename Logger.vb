Imports System.IO
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms

Public Module Logger
    Private ReadOnly logSemaphore As New SemaphoreSlim(1, 1)
    Private ReadOnly logDir As String = Path.Combine(Application.StartupPath, "logs")
    Private Const logRetentionDays As Integer = 30
    Private initialized As Boolean = False

    ' Magyar időzóna
    Private ReadOnly magyarTimeZone As TimeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById("Central European Standard Time")

    Private Sub Init()
        If initialized Then Return
        Try
            If Not Directory.Exists(logDir) Then
                Directory.CreateDirectory(logDir)
            End If

            ' Régi logok törlése
            Dim files = Directory.GetFiles(logDir, "debug_log_*.txt")
            Dim now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, magyarTimeZone)
            For Each f In files
                Dim fi = New FileInfo(f)
                Dim createLocal = TimeZoneInfo.ConvertTimeFromUtc(fi.CreationTimeUtc, magyarTimeZone)
                If (now - createLocal).TotalDays > logRetentionDays Then
                    Try
                        fi.Delete()
                    Catch
                        ' ha nem tudja törölni, nem gond
                    End Try
                End If
            Next
        Catch
        End Try

        initialized = True
    End Sub

    ' Mindig magyar időt ad vissza
    Private Function NowHU() As DateTime
        Return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, magyarTimeZone)
    End Function

    Public Async Function LogAsync(message As String) As Task
        Init()
        Try
            Await logSemaphore.WaitAsync()
            Dim now = NowHU()
            Dim logFile = Path.Combine(logDir, $"debug_log_{now:yyyy-MM-dd}.txt")
            Dim logEntry = $"{now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"
            Await File.AppendAllTextAsync(logFile, logEntry)
        Catch
        Finally
            logSemaphore.Release()
        End Try
    End Function

    Public Sub Log(message As String)
        LogAsync(message)
    End Sub

    Public Sub LogSync(message As String)
        Init()
        Try
            logSemaphore.Wait()
            Dim now = NowHU()
            Dim logFile = Path.Combine(logDir, $"debug_log_{now:yyyy-MM-dd}.txt")
            Dim logEntry = $"{now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"
            File.AppendAllText(logFile, logEntry)
        Catch
        Finally
            logSemaphore.Release()
        End Try
    End Sub
    Public Sub LogHiba(forras As String, ex As Exception)
        LogSync($"[{forras}()] ❌ Hiba: {ex.Message}")
    End Sub
End Module
