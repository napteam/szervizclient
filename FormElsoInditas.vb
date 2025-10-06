Imports System.Windows.Forms

Public Class FormElsoInditas
    Inherits Form

    Public Shared ReadOnly FeltetelVerzio As String = "2025.06.24"
    Public Property Elfogadva As Boolean = False

    Private btnElfogad As Button
    Private btnNemFogadomEl As Button
    Private txtSzoveg As TextBox

    Public Sub New()
        Me.Text = "Felhasználási és adatkezelési feltételek"
        Me.Size = New Size(650, 500)
        Me.StartPosition = FormStartPosition.CenterScreen
        txtSzoveg = New TextBox With {
    .Multiline = True,
    .ReadOnly = True,
    .ScrollBars = ScrollBars.Vertical,
    .Location = New Point(30, 20),
    .Size = New Size(580, 350),
    .Font = New Font("Segoe UI", 10),
            .Text =
"Felhasználási és adatkezelési feltételek

Kedves Felhasználó!

A program használatához el kell fogadnia az alábbi adatkezelési és felhasználási feltételeket.
Kérjük, figyelmesen olvassa el!

1. Adatkezelő adatai
- Név: NAP-TEAM Szerviz
- Vállalkozó: Nehéz Attila Péter ev.
- Adószáma: 56175345-1-42
- Székhely: 1104 Budapest, Lavotta utca 3. 5/21.
- Telephely: 1104 Budapest, Mádi utca 122.
- E-mail: szerviz@nap-team.hu

2. Kezelt adatok köre
- A számítógép MAC címe (azonosítás céljából)
- Felhasználó neve, gépazonosító (csak az Ön hozzájárulásával)
- CPU hőmérséklet és hardver-állapot (csak figyelmeztetés céljából, nem kerül továbbításra)
- Szerviz emlékeztető és szervizelőzmények
- Felhasználói visszajelzések, értékelések (ha Ön rögzíti vagy jóváhagyja)

3. Adatkezelés célja
- Az Ön gépének azonosítása és a szolgáltatások személyre szabása
- Karbantartási, szerviz és garancia emlékeztetők küldése
- Szerviz-előzmények rögzítése az ügyfél kényelme érdekében
- Ügyfél-visszajelzések kezelése és akciók, információk megjelenítése
- Hibabejelentés, időpontfoglalás és ügyfélkommunikáció

4. Adatkezelés jogalapja
- Az Ön önkéntes hozzájárulása (GDPR 6. cikk (1) bekezdés a) pont)
- Szerződés teljesítése (szerviz, garancia), ha Ön már ügyfél

5. Adattovábbítás, adatfeldolgozók
- Az adatokat harmadik félnek nem adjuk ki, kivéve, ha jogszabály vagy hatóság ezt megköveteli.
- Az adatokat kizárólag az NAP-TEAM szerviz munkatársai kezelik, a biztonsági előírások betartásával.

6. Adatmegőrzés időtartama
- Az adatokat az utolsó aktív szervizkapcsolatot követő 5 évig tároljuk, ezt követően automatikusan töröljük.
- Ön bármikor kérheti adatai törlését a kapcsolatfelvételi e-mail címen.

7. Az érintett jogai
Ön jogosult:
- Tájékoztatást kérni kezelt adatairól
- Az adatok helyesbítését, törlését kérni
- Hozzájárulását bármikor visszavonni
- Panaszt tenni a Nemzeti Adatvédelmi és Információszabadság Hatóságnál (NAIH)

8. Az adatbiztonság
- Az adatokat jelszóval védett szervereken, titkosított adatkapcsolaton keresztül tároljuk.
- Az adatok a 3 in 1 Hosting Bt. szerverein, Magyarországon (2310 Szigetszentmiklós, Forrás utca 12.), az Európai Unió területén kerülnek tárolásra.
- Az adatokat nem továbbítjuk az EU-n kívülre.
- A program nem kér és nem is kezel szenzitív személyes adatokat (pl. bankkártyaadat, fénykép, GPS helyzet)
- Az adatok törlése és végleges megsemmisítése bármikor kérhető

9. Sütik és harmadik féltől származó adatgyűjtés
- A program nem használ sütiket, nem végez hirdetés vagy profilozás célú adatgyűjtést.

10. Jogorvoslati lehetőség, panasz
- Amennyiben Ön úgy véli, hogy adatkezelésünk nem felel meg a hatályos jogszabályoknak, panasszal élhet a Nemzeti Adatvédelmi és Információszabadság Hatóságnál (NAIH):
  - Cím: 1055 Budapest, Falk Miksa utca 9-11.
  - Telefon: +36 (1) 391-1400
  - E-mail: ugyfelszolgalat@naih.hu
  - Web: www.naih.hu

11. A feltételek elfogadása
- A program használata csak a feltételek elfogadásával lehetséges.
- Az elfogadással Ön hozzájárul az adatai fenti célból való kezeléséhez.

Adatvédelmi tájékoztató elérhető:
www.nap-team.hu/adatvedelem
vagy e-mailben: szerviz@nap-team.hu

Ha nem fogadja el a feltételeket, a program nem használható.

Köszönjük, hogy ügyfelünk!
"
        }

        btnElfogad = New Button With {
            .Text = "Elfogadom",
            .Dock = DockStyle.Bottom,
            .Height = 40,
            .BackColor = Color.LightGreen
        }

        btnNemFogadomEl = New Button With {
            .Text = "Nem fogadom el",
            .Dock = DockStyle.Bottom,
            .Height = 40,
            .BackColor = Color.LightCoral
        }

        ' Elfogadom gomb eseménykezelő
        AddHandler btnElfogad.Click, Sub()
                                         Me.Elfogadva = True
                                         Me.DialogResult = DialogResult.OK
                                         Me.Close()
                                     End Sub

        ' Nem fogadom el gomb eseménykezelő
        AddHandler btnNemFogadomEl.Click, Sub()
                                              Me.Elfogadva = False
                                              Me.DialogResult = DialogResult.Cancel
                                              Me.Close()
                                          End Sub

        ' Fontos: előbb add hozzá a Nem fogadom el gombot, hogy az legyen lejjebb!
        Me.Controls.Add(btnElfogad)
        Me.Controls.Add(btnNemFogadomEl)
        Me.Controls.Add(txtSzoveg)

        ' LinkLabel a PDF megnyitásához
        Dim linkAdatvedelem As New LinkLabel() With {
    .Text = "Adatvédelmi tájékoztató megnyitása PDF formátumban",
    .AutoSize = True,
    .Font = New Font("Segoe UI", 9, FontStyle.Underline),
    .LinkColor = Color.Blue
}

        ' Helyezd el a TextBox alá
        linkAdatvedelem.Location = New Point(30, txtSzoveg.Bottom + 10)

        AddHandler linkAdatvedelem.LinkClicked, Sub()
                                                    Dim url As String = "https://www.nap-team.hu/szerviz-api/NAP-TEAM_Adatvedelmi_Tajekoztato.pdf"
                                                    Try
                                                        Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
                                                    Catch ex As Exception
                                                        MessageBox.Show("Nem sikerült megnyitni az adatvédelmi tájékoztatót.", "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
                                                    End Try
                                                End Sub

        Me.Controls.Add(linkAdatvedelem)

    End Sub
End Class
