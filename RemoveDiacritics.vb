Imports System.Globalization
Imports System.Text
Module RemoveDiacritics
    Public Function Diacritics(text As String) As String
        Dim normalized = text.Normalize(NormalizationForm.FormD)
        Dim sb As New StringBuilder()
        For Each ch As Char In normalized
            If Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) <> Globalization.UnicodeCategory.NonSpacingMark Then
                sb.Append(ch)
            End If
        Next
        Return sb.ToString().Normalize(NormalizationForm.FormC)
    End Function
End Module