' DiagnosticsRunner.vb
Option Strict On
Option Explicit On

Imports System.Reflection
Imports System.Threading
Imports LibreHardwareMonitor.Hardware

Module DiagnosticsRunner
    ' ---- Egyetlen beállítás és futtatóhely ----
    Private _initialized As Boolean = False
    Private _comp As LibreHardwareMonitor.Hardware.Computer
    Private _pause As Action
    Private _resume As Action
    Private _updateUi As Action(Of DiagnosztikaEredmeny) ' opcionális UI frissítő
    Private ReadOnly _gate As New SemaphoreSlim(1, 1)     ' kizárólagos futtatás
    Private _lastSource As String = ""

    ' Kötelezően hívd meg induláskor (TrayApp.New végén pl.)
    Public Sub Init(comp As Computer,
                    pauseTemp As Action,
                    resumeTemp As Action,
                    Optional updateUi As Action(Of DiagnosztikaEredmeny) = Nothing)

        _comp = comp
        _pause = pauseTemp
        _resume = resumeTemp
        _updateUi = updateUi
        _initialized = True
        Logger.Log("🧭 DiagnosticsRunner.Init kész")
    End Sub

    ' A nyilvános, EGYETLEN belépési pont – minden hívó ezt használja.
    Public Async Function RunAsync(source As String) As Task(Of DiagnosztikaEredmeny)
        If Not _initialized Then
            Throw New InvalidOperationException("DiagnosticsRunner.Init nem futott le!")
        End If

        ' kizárólagos belépés – nem futhat két diagnosztika egyszerre
        If Not Await _gate.WaitAsync(0) Then
            Logger.Log($"🟡 Diagnosztika már fut (source='{_lastSource}'), most kihagyva: {source}")
            Return Nothing
        End If

        _lastSource = source
        Logger.Log($"🔧 Diagnosztika indul (source='{source}')")

        Try
            ' Hőmérő megállítása MINDIG, naplózással
            Try
                _pause?.Invoke()
            Catch ex As Exception
                Logger.Log($"⚠ pauseTemp hiba: {ex.Message}")
            End Try

            ' A tényleges diagnosztika – ne blokkolja az UI-t
            Dim mac = ModDiagnosztika.TryGetMacAddress()
            Dim eredmeny = Await Task.Run(Function()
                                              Return ModDiagnosztika.FuttassDiagnosztikat(
                                                  comp:=_comp,
                                                  mac:=mac,
                                                  pauseTemp:=_pause,
                                                  resumeTemp:=_resume)
                                          End Function)
            ' >>> IDE JÖN AZ AKKU BLOKK <<<
            ' --- AKKU LOG + KÜSZÖBÖK: csak diagnosztikakor ---
            Try
                ' ha az ügyfél kérte, ne jelezzünk (végleg vagy szundiban)
                If SettingsService.IsBatteryWarnSuppressed() Then
                    Logger.Log("ℹ Akkumulátor: figyelmeztetés kikapcsolva / szundiban.")
                Else
                    Dim bat = BatteryHelper.GetBatterySnapshot(_comp)
                    If bat IsNot Nothing AndAlso bat.Found Then
                        Const WARN_LVL As Double = 30.0
                        Const ERR_LVL As Double = 50.0

                        If bat.WearLevelPercent.HasValue Then
                            Dim wear = bat.WearLevelPercent.Value

                            If wear > ERR_LVL Then
                                Logger.Log($"❌ Akkumulátor nagyon gyenge (kopás {wear:0.#}%)")
                                eredmeny?.Hibak?.Add($"Akkumulátor állapota kritikus: {wear:0.#}% kopás")
                            ElseIf wear > WARN_LVL Then
                                Logger.Log($"⚠ Akkumulátor gyengül (kopás {wear:0.#}%)")
                                eredmeny?.Figyelmeztetesek?.Add($"Akkumulátor gyengül: {wear:0.#}% kopás")
                            Else
                                Logger.Log($"ℹ Akkumulátor rendben (kopás {wear:0.#}%)")
                            End If
                        Else
                            Logger.Log("ℹ Akkumulátor: Wear Level adat nem elérhető")
                        End If

                        ' Rövid összefoglaló sor a logba
                        Logger.Log("ℹ " & bat.ToString())
                    Else
                        Logger.Log("ℹ Akkumulátor: nincs vagy nem érzékelhető")
                    End If
                End If
            Catch ex As Exception
                Logger.Log("⚠ Akkumulátor pillanatkép hiba: " & ex.Message)
            End Try

            ' >>> AKKU BLOKK VÉGE <<<
            ' Központi eredménykezelés (ballon, dashboard, stb.)
            HandleResult(eredmeny)

            Return eredmeny

        Catch ex As Exception
            Logger.Log("❌ Diagnosztika futási kivétel: " & ex.ToString())
            Return Nothing

        Finally
            ' Hőmérő újraindítása MINDIG, naplózással
            Try
                _resume?.Invoke()
            Catch ex As Exception
                Logger.Log($"⚠ resumeTemp hiba: {ex.Message}")
            End Try

            Logger.Log($"✅ Diagnosztika vége (source='{source}')")
            _gate.Release()
        End Try
    End Function

    Private Sub HandleResult(eredmeny As DiagnosztikaEredmeny)
        If eredmeny Is Nothing Then Return

        Dim app = TrayApp.Current
        If app Is Nothing Then Return

        Dim updateMethod As MethodInfo =
            app.GetType().GetMethod("UpdateDashboardWarning",
                                    BindingFlags.Instance Or BindingFlags.NonPublic)

        ' Lokális „függvény” helyesen: lambda Action-be csomagolva
        Dim UpdateDash As Action(Of String, Boolean) =
            Sub(msg As String, severe As Boolean)
                Try
                    If updateMethod IsNot Nothing Then
                        updateMethod.Invoke(app, New Object() {msg, severe})
                    End If
                Catch ex As Exception
                    Logger.Log("⚠ UpdateDashboardWarning Invoke hiba: " & ex.Message)
                End Try
            End Sub

        If eredmeny.Hibak IsNot Nothing AndAlso eredmeny.Hibak.Count > 0 Then
            app.ShowBalloon("Kritikus hiba!",
                            "Azonnali szerviz ajánlott. Kattintson a részletekért.",
                            ToolTipIcon.Error)
            Logger.Log("🔔 Kritikus hiba, ballon megjelenítve.")
            UpdateDash("Kritikus hiba: " & eredmeny.Hibak.First(), True)

        ElseIf eredmeny.Figyelmeztetesek IsNot Nothing AndAlso eredmeny.Figyelmeztetesek.Count > 0 Then
            UpdateDash("Figyelmeztetés: " & eredmeny.Figyelmeztetesek.First(), False)

        Else
            UpdateDash("A rendszer rendben működik.", False)
        End If
    End Sub
End Module
