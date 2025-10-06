Imports System.Diagnostics
Imports System.Windows.Forms

Partial Class FormHelp
    Inherits Form

    Private ReadOnly _owner As Form

    ' Designer miatt kell a paraméter nélküli ctor
    Public Sub New()
        MyBase.New()
        InitializeComponent()                ' <- a Designerben definiált metódus
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.MinimizeBox = False
        Me.MaximizeBox = False
        Me.Text = "Súgó és GYIK"
        Me.KeyPreview = True
    End Sub

    ' Opcionális: tulajdonos átadásával
    Public Sub New(owner As Form)
        Me.New()
        _owner = owner
        If _owner IsNot Nothing Then
            Try : Me.Icon = _owner.Icon : Catch : End Try
        End If
    End Sub

    Private Sub FormHelp_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        BuildUI()
        ApplyThemeSafe()
    End Sub

    ' ====== TÉMA ======
    Private Sub ApplyThemeSafe()
        Try
            Dim tmType = AppDomain.CurrentDomain.GetAssemblies().
                SelectMany(Function(a) a.GetTypes()).
                FirstOrDefault(Function(t) t.Name = "ThemeManager")
            If tmType IsNot Nothing Then
                Dim m = tmType.GetMethod("ApplyThemeToAllControls")
                If m Is Nothing Then m = tmType.GetMethod("ApplyTheme")
                If m IsNot Nothing Then m.Invoke(Nothing, {Me, Nothing})
            Else
                Me.BackColor = SystemColors.Window
                Me.ForeColor = SystemColors.WindowText
            End If
        Catch
            Me.BackColor = SystemColors.Window
            Me.ForeColor = SystemColors.WindowText
        End Try
    End Sub

    Protected Overrides Sub OnSystemColorsChanged(e As EventArgs)
        MyBase.OnSystemColorsChanged(e)
        ApplyThemeSafe()
    End Sub

    ' ====== UI ======
    Private Sub BuildUI()
        Dim tabs As New TabControl() With {.Dock = DockStyle.Fill, .HotTrack = True}

        ' ---------- Felhasználói útmutató ----------
        Dim pGuide As New TabPage("Felhasználói útmutató")
        Dim guideBox As New RichTextBox() With {
        .Dock = DockStyle.Fill, .ReadOnly = True, .BorderStyle = BorderStyle.None,
        .DetectUrls = True, .Font = New Font("Segoe UI", 10.0F)
    }
        guideBox.Text =
"📘 FELHASZNÁLÓI ÚTMUTATÓ – NAP-TEAM Szerviz kliens

1) Indulás
• A program a Windows indulásával automatikusan elindul a tálcán.
• A robot ikon jelzi az állapotot. Arany jelzés: Prémium aktív.

2) Fő gombok
• Információk – gépadatok (CPU, RAM, OS, stb.).
• Diagnosztika – hardver/szoftver ellenőrzések, naplók.
• Optimalizálás – ideiglenes fájlok, felesleges folyamatok tisztítása.
• Távsegítség – RustDesk indítása, azonosító + jelszó megosztása a szervizzel.
• Kapcsolat – üzenet és kép küldése a szerviznek.
• Súgó – ez az ablak (útmutató, GYIK, jogi dokumentumok).

3) Értesítések
• CPU riasztás – tartósan magas hőmérséklet esetén.
• Lassulás – túlterheltség, kevés RAM/SSD hely mellett.
Teendők: felesleges programok bezárása, Diagnosztika futtatása, szükség esetén szerviz.

4) Prémium előnyök
• Automatikus diagnosztika és státuszüzenetek.
• Karbantartási emlékeztetők.
• Elsőbbségi távsegítség.
• Kedvezmények és extra támogatás.

5) Adatvédelem (röviden)
• Kezelt adatok: CLI, MAC, rendszerprofil, diagnosztikai mutatók, naplók.
• Cél: állapotfigyelés, értesítések, szervizkapcsolat.
• Részletek: Adatvédelem fül (PDF).

6) Eltávolítás
• A Windows Programok és szolgáltatások között bármikor eltávolítható.
• Kérésre a szerveroldali törlést is elvégezzük (Kapcsolat fül vagy e-mail)."

        AddHandler guideBox.LinkClicked,
        Sub(_s, e)
            Try : Process.Start(New ProcessStartInfo(e.LinkText) With {.UseShellExecute = True}) : Catch : End Try
        End Sub
        pGuide.Controls.Add(guideBox)

        ' ---------- GYIK ----------
        Dim pFaq As New TabPage("GYIK")
        Dim faqBox As New RichTextBox() With {
        .Dock = DockStyle.Fill, .ReadOnly = True, .BorderStyle = BorderStyle.None,
        .DetectUrls = True, .Font = New Font("Segoe UI", 10.0F)
    }
        faqBox.Text =
"GYIK – Gyakran Ismételt Kérdések

• CPU riasztás – miért?
  – Magas hőfok (80–90 °C), poros hűtés, elöregedett paszta, nagy terhelés.
  Teendő: szellőzés biztosítása, felesleges programok bezárása, szükség esetén szerviz.

• Lassul a gép – mit tegyek?
  – Kevés szabad RAM, telítődő SSD/HDD, sok háttérfolyamat okozhatja.
  Teendő: tárhely felszabadítása, Diagnosztika futtatása, opcionálisan Optimalizálás.

• Távsegítség hogyan működik?
  – A Távsegítség gomb a RustDesk-et indítja. Küldd el az azonosítót/jelszót a Kapcsolat fülön.

• Nem vagyok Prémium – meddig használható?
  – Az alap funkciók elérhetők, a prémium funkciók (pl. Diagnosztika, Optimalizálás, elsőbbségi támogatás) csak előfizetéssel.

• Hogyan kérek teljes adat-törlést?
  – Kapcsolat fülön jelezd, vagy írj e-mailt. A kliens eltávolítása mellett szerveroldali törlést is végzünk.

• Témák / sötét mód?
  – A kliens alkalmazkodik a kiválasztott témához. Eltérések esetén zárd be és nyisd meg újra az ablakot.

• Hibaüzenetet látok – mit tegyek?
  – Próbáld újraindítani a gépet/kliensprogramot. Ha fennáll, Kapcsolat fülön jelezd nekünk (leírás + képernyőkép)."

        AddHandler faqBox.LinkClicked,
        Sub(_s, e)
            Try : Process.Start(New ProcessStartInfo(e.LinkText) With {.UseShellExecute = True}) : Catch : End Try
        End Sub
        pFaq.Controls.Add(faqBox)

        ' ---------- Adatvédelem ----------
        Dim pPrivacy As New TabPage("Adatvédelem")
        Dim lblPriv As New Label() With {
        .Dock = DockStyle.Fill, .AutoSize = False, .Font = New Font("Segoe UI", 10.0F),
        .Padding = New Padding(12),
        .Text =
"Röviden:
• Kezelt adatok: CLI, MAC, rendszerprofil (CPU, RAM, OS), diagnosztikai mutatók, naplók.
• Cél: állapotfigyelés, értesítések, szervizkapcsolat.
• Őrzés: a szolgáltatás idejéig vagy törlés kéréséig.
• Törlés: Kapcsolat menü vagy e-mail, kliens eltávolításakor kezdeményezhető.

Részletes GDPR tájékoztató a gombbal."
    }
        Dim btnPrivacy As New Button() With {.Text = "Adatvédelmi szabályzat (PDF)", .Dock = DockStyle.Bottom, .Height = 40}
        AddHandler btnPrivacy.Click,
        Sub()
            Try
                Process.Start(New ProcessStartInfo With {
                    .FileName = "https://www.nap-team.hu/wp-content/uploads/2021/09/ADATVDELMISZABLYZAT.pdf",
                    .UseShellExecute = True
                })
            Catch
            End Try
        End Sub
        pPrivacy.Controls.Add(lblPriv)
        pPrivacy.Controls.Add(btnPrivacy)

        ' ---------- ÁSZF ----------
        Dim pTos As New TabPage("ÁSZF")
        Dim lblTos As New Label() With {
        .Dock = DockStyle.Fill, .AutoSize = False, .Font = New Font("Segoe UI", 10.0F),
        .Padding = New Padding(12),
        .Text = "Előfizetés esetén az ÁSZF érvényes (díjak, megújítás, lemondás, távsegítség, garancia)."
    }
        Dim btnTos As New Button() With {.Text = "ÁSZF megnyitása (PDF)", .Dock = DockStyle.Bottom, .Height = 40}
        AddHandler btnTos.Click,
        Sub()
            Try
                Process.Start(New ProcessStartInfo With {
                    .FileName = "https://www.nap-team.hu/wp-content/uploads/2024/07/ASZF.pdf",
                    .UseShellExecute = True
                })
            Catch
            End Try
        End Sub
        pTos.Controls.Add(lblTos)
        pTos.Controls.Add(btnTos)

        ' ---------- FÜLEK ÖSSZEÁLLÍTÁSA ----------
        tabs.TabPages.AddRange({pGuide, pFaq, pPrivacy, pTos})
        Me.Controls.Add(tabs)
        Me.ClientSize = New Size(700, 560)
    End Sub



    ' ESC zár
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then
            Me.Close()
            e.Handled = True
        End If
        MyBase.OnKeyDown(e)
    End Sub
    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        ' ideiglenes TopMost-trükk, hogy garantáltan legfelül legyen
        Me.TopMost = True
        Me.Activate()
        Me.BringToFront()
        Me.TopMost = False
    End Sub
    ' Bezáráskor főablak visszahozása
    Private Sub FormHelp_FormClosed(sender As Object, e As FormClosedEventArgs) Handles MyBase.FormClosed
        If _owner IsNot Nothing AndAlso Not _owner.IsDisposed Then
            Try
                If Not _owner.ShowInTaskbar Then _owner.ShowInTaskbar = True
                _owner.WindowState = FormWindowState.Normal
                _owner.Show()
                _owner.Activate()
                _owner.BringToFront()
            Catch
            End Try
        End If
    End Sub
End Class

