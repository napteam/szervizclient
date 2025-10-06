Public Module UgyfelStatuszModule
    ' Eldönti, hogy prémium ügyfél-e
    Public Function IsPremiumUgyfel() As Boolean
        Return PremiumStatus.IsPremium
    End Function

    ' Visszaadja a badge szöveget és színt
    Public Function GetBadgeTextAndColor() As (String, Color)
        ' (opcionális) naplózhatod, de a döntést ne a settings.json alapján hozd
        Logger.Log("🔍 Premium (memória): " & PremiumStatus.PremiumUgyfel.ToString())

        If PremiumStatus.PremiumUgyfel Then
            Dim disp As String = PremiumStatus.GetLejarDatumDisplay()
            ' GetLejarDatumDisplay tipikusan "yyyy.MM.dd."-et ad; vágjuk le a pontot, ha zavar
            Dim trimmed = If(disp, "").TrimEnd("."c)
            Dim lejaratText = If(String.IsNullOrWhiteSpace(trimmed), "", $" (érvényes: {trimmed}-ig)")
            Return ($"🌟 Prémium ügyfél{lejaratText}", Color.Gold)
        Else
            Return ("🛈 Próbálja ki a prémium szolgáltatást!", Color.Gray)
        End If
    End Function


    ' Tooltip vagy marketing szöveg
    Public Function GetBadgeTooltip() As String
        If IsPremiumUgyfel() Then
            Return "Ön prémium ügyfél, mindenben elsőbbséget élvez!"
        Else
            Return "Prémium előfizetéssel gyorsabb kiszolgálást, extra támogatást kap."
        End If
    End Function

    ' Megmondja, hogy a prémium előfizetés lejárt-e
    Public Function IsElofizetesLejart() As Boolean
        ' Ha nincs prémium státusz, nincs mit lejártnak tekinteni
        If Not PremiumStatus.PremiumUgyfel Then Return False

        ' A PremiumStatus modul belső logikája szerint az _LejarUtc már valid dátum
        Return Not PremiumStatus.IsPremium
    End Function


    ' Tippbuborék megjelenítése ha lejárt
    Public Sub MutassLejartElőfizetesTippet(robot As Control, buborek As TippBuborek, FrissitsAllapot As Action(Of String, String))
        If Not IsElofizetesLejart() Then Exit Sub

        If SettingsService.Beallitasok.UtolsoLejartFigyelesNap = Date.Today Then Exit Sub

        SettingsService.Beallitasok.UtolsoLejartFigyelesNap = Date.Today
        SettingsService.Ments()

        If buborek IsNot Nothing AndAlso robot IsNot Nothing Then
            buborek.TippSzoveg = "⏳ Lejárt a prémium előfizetés! Kattintson ide a hosszabbításhoz!"
            buborek.Width = 200
            buborek.Height = 60

            Dim balAlso = robot.PointToScreen(New Point(0, robot.Height))
            Dim poz = robot.FindForm().PointToClient(balAlso)
            poz.Offset(-robot.Width + 10, -50)
            buborek.Location = poz
            buborek.Visible = True
            buborek.BringToFront()
        End If

        FrissitsAllapot?.Invoke("Lejárt az előfizetés!", "warning")
        AutoRejtsdElABuborekot(buborek, 8000)
    End Sub

    ' Automatikus eltüntetés
    Public Sub AutoRejtsdElABuborekot(buborek As TippBuborek, msIdo As Integer)
        If buborek Is Nothing Then Exit Sub

        Dim timer As New Timer With {.Interval = msIdo}
        AddHandler timer.Tick, Sub()
                                   timer.Stop()
                                   If buborek.Visible Then
                                       buborek.Visible = False
                                   End If
                               End Sub
        timer.Start()
    End Sub
End Module


