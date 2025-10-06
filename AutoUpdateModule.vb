Imports System.Diagnostics
Imports System.Threading.Tasks

Public Module AutoUpdateModule

    ' Leterheltségi küszöb (százalék)
    Private Const CPU_THRESHOLD As Single = 20.0F

    ' Időzítés órában
    Private Const FRISSITES_ORA As Integer = 4

    Private lastRun As DateTime = DateTime.MinValue

    Public Async Sub InditsdAutomatikusFrissitest()
        ' Indulás után 10 percet vár!
        Await Task.Delay(TimeSpan.FromMinutes(10))
        While True
            Try
                If Date.Now.Subtract(lastRun).TotalHours >= FRISSITES_ORA Then
                    If Not GépTerhelt() Then
                        Logger.Log("🟢 Nincs leterheltség, automatikus programfrissítés indul!")
                        Await FrissitMindenProgramotAsync()
                        lastRun = Date.Now
                        Logger.Log("✅ Automatikus programfrissítés időbélyeg frissítve.")
                    Else
                        Logger.Log("⏸ Gép terhelt, automatikus frissítés elhalasztva 10 perccel.")
                    End If
                End If
            Catch ex As Exception
                Logger.Log("Hiba az automatikus frissítés ciklusban: " & ex.Message)
            End Try
            Await Task.Delay(TimeSpan.FromMinutes(10)) ' 10 percenként nézi
        End While
    End Sub

    Private Function GépTerhelt() As Boolean
        Try
            Using cpuCounter As New PerformanceCounter("Processor", "% Processor Time", "_Total")
                cpuCounter.NextValue()
                Threading.Thread.Sleep(1200)
                Dim cpuLoad As Single = cpuCounter.NextValue()
                Logger.Log($"CPU leterheltség: {cpuLoad:0.0}%")
                Return cpuLoad > CPU_THRESHOLD
            End Using
        Catch
            Logger.Log("⚠️ CPU mérés hiba - Frissítés engedélyezve biztonságból!")
            Return False ' Hiba esetén ne gátolja a frissítést
        End Try
    End Function

    ' --- Frissítések indítása ---
    Public Async Function FrissitMindenProgramotAsync() As Task
        Try
            ' Windows Update (csak ha van PSWindowsUpdate modul)
            Await Task.Run(Sub() FuttasdParancsot("powershell", "Install-Module PSWindowsUpdate -Force; Import-Module PSWindowsUpdate; Get-WindowsUpdate -AcceptAll -Install -AutoReboot", True))

            ' Winget frissítés (legtöbb ismert program)
            Await Task.Run(Sub() FuttasdParancsot("winget", "upgrade --all --silent --accept-source-agreements --accept-package-agreements", True))

            Logger.Log("Automatikus frissítés lefutott: Windows Update + Winget.")
        Catch ex As Exception
            Logger.Log("Hiba az automatikus frissítés során: " & ex.Message)
        End Try
    End Function

    ' Segédfüggvény parancs futtatásához
    Private Sub FuttasdParancsot(cmd As String, args As String, rejtett As Boolean)
        Dim psi As New ProcessStartInfo(cmd, args) With {
            .CreateNoWindow = rejtett,
            .UseShellExecute = False,
            .RedirectStandardOutput = True,
            .RedirectStandardError = True
        }
        Using proc As Process = Process.Start(psi)
            proc.WaitForExit()
            Dim output = proc.StandardOutput.ReadToEnd()
            Dim err = proc.StandardError.ReadToEnd()
            Logger.Log($"[FRISSÍTŐ] {cmd} {args}" & vbCrLf & "Kimenet: " & output & vbCrLf & "Hiba: " & err)
        End Using
    End Sub

End Module
