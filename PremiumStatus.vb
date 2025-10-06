Public Module PremiumStatus
    ' Tárold dátumként, ne stringként
    Private _LejarUtc As DateTime? = Nothing

    ' Külső beállítás: string -> megbízható parse több formátummal
    Public Sub SetLejarDatum(raw As String)
        If String.IsNullOrWhiteSpace(raw) Then
         
            Return
        End If
        Dim ok As Boolean = False
        Dim dt As DateTime

        ' 1) ISO / Zulu
        If DateTime.TryParse(raw, Globalization.CultureInfo.InvariantCulture,
                             Globalization.DateTimeStyles.AdjustToUniversal Or Globalization.DateTimeStyles.AssumeUniversal, dt) Then
            _LejarUtc = dt.ToUniversalTime() : ok = True
        End If

        ' 2) Magyar formátumok (yyyy.MM.dd. és yyyy.MM.dd)
        If Not ok Then
            Dim hu = Globalization.CultureInfo.GetCultureInfo("hu-HU")
            Dim formats = {"yyyy.MM.dd.", "yyyy.MM.dd", "yyyy-MM-dd", "yyyy/MM/dd"}
            If DateTime.TryParseExact(raw, formats, hu, Globalization.DateTimeStyles.AssumeLocal, dt) Then
                _LejarUtc = DateTime.SpecifyKind(dt, DateTimeKind.Local).ToUniversalTime()
                ok = True
            End If
        End If

        ' 3) Utolsó esély: aktuális kultúra
        If Not ok AndAlso DateTime.TryParse(raw, dt) Then
            _LejarUtc = dt.ToUniversalTime()
            ok = True
        End If

        If Not ok Then _LejarUtc = Nothing

        RaiseEvent Changed()
        If Not ok Then
            Logger.Log($"⚠️ PremiumStatus.SetLejarDatum() → Érvénytelen vagy üres bemenet: '{raw}' → dátum törölve!")
            _LejarUtc = Nothing
        End If
    End Sub

    ' Ha mindenképp kell kívül string formában:
    Public Function GetLejarDatumDisplay() As String
        If Not _LejarUtc.HasValue Then Return ""
        Dim local = _LejarUtc.Value.ToLocalTime()
        Return local.ToString("yyyy.MM.dd.")
    End Function

    Public ReadOnly Property PremiumUgyfel As Boolean
        Get
            Return _LejarUtc.HasValue AndAlso _LejarUtc.Value > DateTime.UtcNow
        End Get
    End Property

    ' Visszafelé kompat.: IsPremium mindig a PremiumUgyfel-t tükrözze
    Public ReadOnly Property IsPremium As Boolean
        Get
            Return PremiumUgyfel
        End Get
    End Property

    Public Event Changed()
End Module
