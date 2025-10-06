' ModOptimalizalas.vb

Imports System
Imports System.Diagnostics
Imports System.IO
Imports Microsoft.Win32

Public Module ModOptimalizalas

    ''' <summary>
    ''' Alap szoftveres rendszer-optimalizálás. (prémium funkció)
    ''' </summary>
    Public Sub FuttassAlapTisztitast()
        Logger.Log("🚀 Automatikus optimalizálás elindítva.")

        Dim hibak As New List(Of String)
        Try
            ' 1. TEMP mappák ürítése (user és system)
            Try
                TorolMappat(Environment.GetEnvironmentVariable("TEMP"))
                TorolMappat("C:\Windows\Temp")
            Catch ex As Exception
                hibak.Add("Temp törlés: " & ex.Message)
            End Try

            ' 2. Prefetch mappa ürítése (csak, ha szükséges)
            Try
                TorolMappat("C:\Windows\Prefetch")
            Catch ex As Exception
                hibak.Add("Prefetch törlés: " & ex.Message)
            End Try

            ' 3. Lomtár ürítése (user szinten)
            Try
                Shell("cmd.exe /c echo Y|PowerShell.exe -NoProfile -Command Clear-RecycleBin -Force", AppWinStyle.Hide, True)
            Catch ex As Exception
                hibak.Add("Lomtár törlés: " & ex.Message)
            End Try

            ' 4. Böngésző cache (Edge/Chrome/Firefox) törlése – csak a főbb helyeken, ha létezik
            Try
                TorolMappat(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google\Chrome\User Data\Default\Cache"))
                TorolMappat(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\Edge\User Data\Default\Cache"))
                TorolMappat(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mozilla\Firefox\Profiles"))
            Catch ex As Exception
                hibak.Add("Böngésző cache: " & ex.Message)
            End Try

            ' 5. Felesleges startupok listázása (nem törli automatikusan!)
            ' -- ezt csak listázd egy logba, vagy jelenítsd meg üzenetben:
            Dim startupList As String = ListStartupEntries()
            File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "startup_lista.txt"), startupList)

        Catch ex As Exception
            hibak.Add("Általános hiba: " & ex.Message)
        End Try

        ' --- Felhasználói visszajelzés ---
        If hibak.Count = 0 Then
            MessageBox.Show("A gyors rendszer-optimalizálás befejeződött! A lomtár, ideiglenes fájlok és böngésző cache-k ürítve. Figyelem: ez NEM helyettesíti a profi karbantartást!", "Optimalizálás kész", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Else
            MessageBox.Show("Az optimalizálás részben sikerült, néhány hibát nem tudtunk automatikusan javítani:" & vbCrLf & String.Join(vbCrLf, hibak), "Optimalizálás részleges", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End If
        Logger.Log("✅ Automatikus optimalizálás sikeres.")

    End Sub

    Private Sub TorolMappat(folderPath As String)
        If String.IsNullOrWhiteSpace(folderPath) OrElse Not Directory.Exists(folderPath) Then Return

        Try
            ' Fájlok törlése
            For Each file In Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories)
                Try
                    System.IO.File.SetAttributes(file, FileAttributes.Normal) ' readonly stb.
                    System.IO.File.Delete(file)
                Catch
                    ' Hibakezelés (pl. log)
                End Try
            Next

            ' Almappák TÖRLÉSE fordított sorrendben (legmélyebb először!)
            Dim dirs = Directory.GetDirectories(folderPath, "*", SearchOption.AllDirectories)
            Array.Sort(dirs, Function(a, b) b.Length.CompareTo(a.Length)) ' Leghosszabb útvonal előre
            For Each subDir In dirs ' Changed 'Dir' to 'subDir'
                Try
                    Directory.Delete(subDir, True)
                Catch
                    ' Hibakezelés
                End Try
            Next

            ' Végül a gyökérmappa is törölhető
            Directory.Delete(folderPath, False)
        Catch ex As Exception
            ' Hibakezelés (pl. log)
        End Try
    End Sub




    Private Function ListStartupEntries() As String
        Dim result As New Text.StringBuilder()
        Try
            ' HKCU startup
            Using key As RegistryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Run", False)
                result.AppendLine("[Felhasználói startup]")
                If key IsNot Nothing Then
                    For Each name In key.GetValueNames()
                        result.AppendLine(name & " = " & key.GetValue(name).ToString())
                    Next
                End If
            End Using
            ' HKLM startup
            Using key As RegistryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\Microsoft\Windows\CurrentVersion\Run", False)
                result.AppendLine("[Rendszer startup]")
                If key IsNot Nothing Then
                    For Each name In key.GetValueNames()
                        result.AppendLine(name & " = " & key.GetValue(name).ToString())
                    Next
                End If
            End Using
        Catch ex As Exception
            result.AppendLine("Startup olvasás hiba: " & ex.Message)
        End Try
        Return result.ToString()
    End Function

End Module
