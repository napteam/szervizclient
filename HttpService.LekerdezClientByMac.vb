Imports System.Net.Http
Imports Newtonsoft.Json

Public Module HttpServicemac

    ' Szerver API hívás MAC alapján
    Public Function LekerdezClientByMac(mac As String) As AppSettings
        Try
            Dim url = "https://www.nap-team.hu/szerviz-api/get-client-by-mac.php?mac_address=" & Uri.EscapeDataString(mac)

            Using kliens As New HttpClient()
                ' Opcionális: header hozzáadás, ha szükséges
                ' kliens.DefaultRequestHeaders.Add("Authorization", "Bearer SzuPeRTitK0s123!")

                Dim response = kliens.GetAsync(url).Result
                If response.IsSuccessStatusCode Then
                    Dim json = response.Content.ReadAsStringAsync().Result
                    Logger.Log("LekerdezClientByMac válasz: " & json)

                    ' Példa a PHP válasz formátumára:
                    ' {"status":"ok","gep_azonosito":"cli_xxxx","nev":"Név","tipus":"Típus","premium":true}

                    Dim j = Newtonsoft.Json.Linq.JObject.Parse(json)
                    If j("status")?.ToString() = "ok" Then
                        Dim uj = New AppSettings()
                        uj.Azonosito = j("gep_azonosito")?.ToString()
                        uj.Nev = j("nev")?.ToString()
                        uj.Tipus = j("tipus")?.ToString()
                        ' Prémium ügyfél mező (ha van):
                        If j("premium") IsNot Nothing Then
                            Boolean.TryParse(j("premium").ToString(), uj.PremiumUgyfel)
                        End If
                        ' Egyéb mezőket ha kell...

                        Return uj
                    End If
                End If
            End Using
        Catch ex As Exception
            Logger.Log("❌ Hiba LekerdezClientByMac(): " & ex.Message)
        End Try

        Return Nothing ' Ha nem volt találat vagy hiba volt
    End Function

End Module
