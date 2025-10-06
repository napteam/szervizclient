Imports Newtonsoft.Json

Namespace NapTeamClient.Models
    Public Class TokenInfo
        <JsonProperty("token")>
        Public Property token As String

        <JsonProperty("kerdes_havi_db")>
        Public Property kerdes_havi_db As Integer

        <JsonProperty("kerdes_havi_indul")>
        Public Property kerdes_havi_indul As String

        <JsonProperty("kerdes_havi_hatral")>
        Public Property kerdes_havi_hatral As Integer

        <JsonProperty("napok_hatral")>
        Public Property napok_hatral As Integer

        <JsonProperty("error")>
        Public Property [error] As String
    End Class
End Namespace
