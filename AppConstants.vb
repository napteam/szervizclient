' RÉGI AppSettings -> ÚJ név: AppConstants
Public Module AppConstants

    Public ReadOnly Property ApiBaseUrl As String
        Get
            Return "https://www.nap-team.hu/szerviz-api/"
        End Get
    End Property

    Public ReadOnly Property ApiToken As String
        Get
            Return "KLIENS_TOKEN"
        End Get
    End Property

End Module

