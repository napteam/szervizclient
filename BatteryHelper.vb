Imports LibreHardwareMonitor.Hardware
Imports System.Text

Public Module BatteryHelper

    ' --- Akkumulátor pillanatkép adatszerkezet ---
    Public Class BatterySnapshot
        Public Property Found As Boolean = False
        Public Property ChargePercent As Double?
        Public Property VoltageV As Double?
        Public Property PowerW As Double?
        Public Property WearLevelPercent As Double?
        Public Property DesignCapacity As Double?
        Public Property FullChargeCapacity As Double?

        Public Overrides Function ToString() As String
            Dim sb As New StringBuilder()
            sb.Append("🔋 Akkumulátor: ")
            If Not Found Then
                sb.Append("nincs akkumulátor vagy nem elérhető szenzorok.")
                Return sb.ToString()
            End If
            If ChargePercent.HasValue Then sb.Append($"Töltöttség: {ChargePercent.Value:0.#}%, ")
            If VoltageV.HasValue Then sb.Append($"Feszültség: {VoltageV.Value:0.00} V, ")
            If PowerW.HasValue Then sb.Append($"Teljesítmény: {PowerW.Value:0.00} W, ")
            If WearLevelPercent.HasValue Then sb.Append($"Kopás: {WearLevelPercent.Value:0.#}%")
            Dim t = sb.ToString().Trim().TrimEnd(","c)
            Return If(t.EndsWith(","), t.Substring(0, t.Length - 1), t)
        End Function
    End Class

    ''' <summary>
    ''' Akkumulátor pillanatkép lekérése. A Computer-ben legyen IsBatteryEnabled = True!
    ''' </summary>
    Public Function GetBatterySnapshot(comp As Computer) As BatterySnapshot
        Dim snap As New BatterySnapshot()
        If comp Is Nothing Then Return snap

        Try
            For Each hw In comp.Hardware
                If hw.HardwareType <> HardwareType.Battery Then Continue For
                snap.Found = True
                Try : hw.Update() : Catch : End Try

                For Each s In hw.Sensors
                    Select Case s.SensorType
                        Case SensorType.Level
                            If s.Name.ToLower().Contains("wear") Then
                                ' Kopottság
                                If Not snap.WearLevelPercent.HasValue AndAlso s.Value.HasValue Then
                                    snap.WearLevelPercent = s.Value.Value
                                End If
                            Else
                                ' Töltöttség
                                If Not snap.ChargePercent.HasValue AndAlso s.Value.HasValue Then
                                    snap.ChargePercent = s.Value.Value
                                End If
                            End If

                        Case SensorType.Voltage
                            If Not snap.VoltageV.HasValue AndAlso s.Value.HasValue Then snap.VoltageV = s.Value.Value

                        Case SensorType.Power
                            If Not snap.PowerW.HasValue AndAlso s.Value.HasValue Then snap.PowerW = s.Value.Value

                        Case SensorType.Energy
                            ' Kapacitás → a szenzor nevéből döntjük el
                            If s.Name.ToLower().Contains("design") AndAlso s.Value.HasValue Then
                                snap.DesignCapacity = s.Value.Value
                            ElseIf s.Name.ToLower().Contains("full") AndAlso s.Value.HasValue Then
                                snap.FullChargeCapacity = s.Value.Value
                            End If
                    End Select
                Next

            Next

            ' Wear level számolása, ha nincs külön szenzor:
            If Not snap.WearLevelPercent.HasValue AndAlso
   snap.DesignCapacity.HasValue AndAlso snap.DesignCapacity.Value > 0 AndAlso
   snap.FullChargeCapacity.HasValue Then
                snap.WearLevelPercent = 100 - (snap.FullChargeCapacity.Value / snap.DesignCapacity.Value * 100)
            End If

        Catch
            ' lenyeljük – visszaadjuk amink van
        End Try

        Return snap
    End Function

    ''' <summary>
    ''' Gyors ellenőrzés, hogy van-e egyáltalán Battery HW.
    ''' </summary>
    Public Function HasBattery(comp As Computer) As Boolean
        If comp Is Nothing Then Return False
        Try
            For Each hw In comp.Hardware
                If hw.HardwareType = HardwareType.Battery Then Return True
            Next
        Catch
        End Try
        Return False
    End Function

End Module

