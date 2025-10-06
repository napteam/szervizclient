Imports System.IO

Module ModTakaritas

    ''' <summary>
    ''' Egyszerű takarítás: minden indításkor törli a reklám- és gépképeket.
    ''' </summary>
    Public Sub TorolMindenKepet()
        Logger.Log("🧹 Képtakarítás elindult TrayApp.New()-ban")
        Try
            Dim basePath = Application.StartupPath
            Dim reklamMappa = Path.Combine(basePath, "reklamok")
            Dim gepMappa = Path.Combine(basePath, "reklam_kepek")

            ' Mindkét mappa létrehozása, ha nem létezik
            If Not Directory.Exists(reklamMappa) Then Directory.CreateDirectory(reklamMappa)
            If Not Directory.Exists(gepMappa) Then Directory.CreateDirectory(gepMappa)

            ' Képek törlése reklam_kepek mappából
            For Each fajl In Directory.GetFiles(gepMappa)
                If IsKepFajl(fajl) Then
                    Try
                        File.Delete(fajl)
                        Logger.Log("🗑 Törölve (gép): " & fajl)
                    Catch ex As Exception
                        Logger.Log("❌ Hiba törléskor (gép): " & ex.Message)
                    End Try
                End If
            Next

            ' Képek törlése reklamok mappából
            For Each fajl In Directory.GetFiles(reklamMappa)
                If IsKepFajl(fajl) Then
                    Try
                        File.Delete(fajl)
                        Logger.Log("🗑 Törölve (reklam): " & fajl)
                    Catch ex As Exception
                        Logger.Log("❌ Hiba törléskor (reklam): " & ex.Message)
                    End Try
                End If
            Next

        Catch ex As Exception
            Logger.Log("❌ Takarítási hiba: " & ex.Message)
        End Try
    End Sub

    Private Function IsKepFajl(fajl As String) As Boolean
        Dim ext = Path.GetExtension(fajl).ToLower()
        Return {".jpg", ".jpeg", ".png", ".bmp", ".webp"}.Contains(ext)
    End Function

End Module

