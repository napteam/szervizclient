Imports System.Net.NetworkInformation
Imports System.Linq

Public Module NetworkHelper
    Public Function GetPrimaryMacAddress() As String
        Try
            Dim interfaces = NetworkInterface.GetAllNetworkInterfaces() _
                .Where(Function(ni) ni.OperationalStatus = OperationalStatus.Up AndAlso
                                    (
                                        ni.NetworkInterfaceType = NetworkInterfaceType.Ethernet OrElse
                                        ni.NetworkInterfaceType = NetworkInterfaceType.Wireless80211
                                    ) AndAlso
                                    Not ni.Description.ToLower().Contains("virtual") AndAlso
                                    Not ni.Description.ToLower().Contains("pseudo") AndAlso
                                    Not ni.Description.ToLower().Contains("bluetooth")
                ).ToList()

            ' Ez kiveszi a Microsoft saját nevű (pl. "Bluetooth", "Virtual", "Loopback", "Pseudo", "Hyper-V") eszközöket is:
            interfaces = interfaces.Where(Function(ni) Not ni.Description.ToLower().Contains("bluetooth")).ToList()

            If interfaces.Count = 0 Then
                Return "00:00:00:00:00:00"
            End If

            ' Preferáld a fizikai ethernetet, ha van
            Dim lan = interfaces.FirstOrDefault(Function(ni) ni.NetworkInterfaceType = NetworkInterfaceType.Ethernet)
            If lan IsNot Nothing Then
                Return String.Join(":", lan.GetPhysicalAddress().GetAddressBytes().Select(Function(b) b.ToString("X2")))
            End If

            ' Ha nincs LAN, nézd a WiFi-t
            Dim wifi = interfaces.FirstOrDefault(Function(ni) ni.NetworkInterfaceType = NetworkInterfaceType.Wireless80211)
            If wifi IsNot Nothing Then
                Return String.Join(":", wifi.GetPhysicalAddress().GetAddressBytes().Select(Function(b) b.ToString("X2")))
            End If

        Catch
        End Try
        Return "00:00:00:00:00:00"
    End Function
End Module

