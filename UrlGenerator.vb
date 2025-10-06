' UrlGenerator.vb
Imports System.Security.Cryptography
Imports System.Text

Public Module UrlGenerator
    Public Function GenerateSecureUrl(azonosito As String) As String
        Dim secretKey As String = "TitkosJelszo2024" ' Ezt tartsd titokban
        Dim timestamp As Long = CLng(DateTimeOffset.UtcNow.ToUnixTimeSeconds())

        Dim rawData As String = $"{azonosito}:{timestamp}:{secretKey}"
        Dim hash As String = CreateSHA256Hash(rawData)

        Dim url As String = $"https://www.nap-team.hu/premium-szerviz-tagsag/?azonosito={azonosito}&kulcs={hash}&t={timestamp}"

        Return url
    End Function

    Private Function CreateSHA256Hash(input As String) As String
        Using sha256 As SHA256 = SHA256.Create()
            Dim bytes As Byte() = sha256.ComputeHash(Encoding.UTF8.GetBytes(input))
            Return BitConverter.ToString(bytes).Replace("-", "").ToLower()
        End Using
    End Function
End Module

