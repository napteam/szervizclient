Imports System.Windows.Forms
Imports System.Net

Module Program
    <STAThread>
    Sub Main()
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)

        ' 🌐 Internet ellenőrzés
        If Not VanInternetKapcsolat() Then
            Logger.LogSync("❌ Nincs internetkapcsolat – a program leáll.")
            MessageBox.Show("A program csak aktív internetkapcsolattal indítható!",
                            "Nincs internetkapcsolat", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Exit Sub
        Else
            Logger.LogSync("✅ Internetkapcsolat rendben – a program indul.")
        End If

        ' ➜ Egyetlen TrayApp példány
        Dim tray As New TrayApp()

        ' (OPCIÓ 1) Ha induláskor meg akarod nyitni az infó ablakot,
        ' azt UI-szálon, WinForms Timer-rel tedd:
        Dim showTimer As New System.Windows.Forms.Timer() With {.Interval = 1000}
        AddHandler showTimer.Tick,
            Sub()
                showTimer.Stop()
                Try
                    Dim infoForm As New FormRendszerInfo(tray.GetComputer())
                    infoForm.StartPosition = FormStartPosition.CenterScreen
                    infoForm.Show()
                    infoForm.InditsdElManualisan()
                    ' NINCS automatikus bezárás!
                Catch ex As Exception
                    Logger.LogSync("❌ FormRendszerInfo indítási hiba: " & ex.Message)
                End Try
            End Sub
        showTimer.Start()

        ' Eseményhurok indítása a fenti tray példánnyal
        Application.Run(tray)
    End Sub

    Public Function VanInternetKapcsolat() As Boolean
        Try
            Using client As New WebClient()
                Using stream = client.OpenRead("https://www.google.com")
                    Return True
                End Using
            End Using
        Catch
            Return False
        End Try
    End Function
End Module
