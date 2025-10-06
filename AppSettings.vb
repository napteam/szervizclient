Public Class AppSettings

    Public Sub New()
        Elemek = New Dictionary(Of String, SettingEntry)()
    End Sub

    Public Property Azonosito As String = ""
    Public Property Nev As String = ""
    Public Property Tipus As String = ""
    Public Property MutassaAReklamot As Integer = 1
    Public Property MutassonFigyelmeztetest As Integer = 1
    Public Property KarbantartasEmlkezteto As Integer = 1
    Public Property Ajanlatok As Boolean = True
    Public Property Hangjelzes As Integer = 1
    Public Property StartMenukep As Boolean = True
    Public Property TemaIndex As Integer = 2

    Public Property Grafikonok As Integer = 0
    Public Property Naplozas As Integer = 0
    Public Property IdopontFoglalas As Integer = 0
    Public Property LopottGepKereses As Integer = 0
    Public Property AutomatikusMentes As Integer = 0
    Public Property Statisztika As Integer = 0
    Public Property UgyfelChat As Integer = 0
    Public Property Tavsegitseg As Integer = 0
    Public Property ElfogadottFeltetelVerzio As String = ""
    Public Property HangjelzesUzemmod As HangjelzesUzemmod = HangjelzesUzemmod.Be
    Public Property Elemek As Dictionary(Of String, SettingEntry) ' <- EZT mindig inicializáld!
    Public Property ReszletesHardverDiagnosztika As Integer = 2
    Public Property GrafikonUzemmod As Integer = 2 ' 0 = Ki, 1 = Be, 2 = Auto
    Public Property Optimalizalas As Integer = 0           ' 0 = Ki, 1 = Be, 2 = Auto
    Public Property OptimalizalasIntervallum As String = "1" ' vagy akár "0" = napi, "1" = heti stb.
    Public Property LastOptimalizalasRun As DateTime = DateTime.MinValue
    Public Property UtolsoLejartFigyelesNap As Date = Date.MinValue
    Public Property EloFizetesErvenyesEddig As String = ""
    Public Property SlowdownSummaryMinutes As Integer = 30
    Public Property SlowdownRefractoryMinutes As Integer = 10
    Public Property GamerMod As Integer = 2 ' 0=Ki, 1=Be, 2=Auto (alap: Auto)
    Public ReadOnly Property PremiumUgyfel As Boolean
        Get
            If String.IsNullOrWhiteSpace(EloFizetesErvenyesEddig) Then Return False
            Dim dt As DateTime
            If DateTime.TryParse(EloFizetesErvenyesEddig, dt) Then
                Return dt > DateTime.Now
            End If
            Return False
        End Get
    End Property

    Public Class SettingEntry
        Public Property Ertek As Object
        Public Property LastModified As DateTime
    End Class
End Class
