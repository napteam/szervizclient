Public Class HamburgerMenu
    Inherits UserControl

    Private panelMenu As Panel
    Private btnHamburger As Button
    Private isExpanded As Boolean = True

    ' Esemény definiálása
    Public Event HamburgerClicked As EventHandler

    Public Sub New()
        ' Inicializálás
        InitializeComponent()
        SetupMenu()
    End Sub

    Private Sub SetupMenu()
        ' Panel beállítása
        panelMenu = New Panel()
        panelMenu.BackColor = Color.DodgerBlue ' kék szín
        panelMenu.Dock = DockStyle.Left
        panelMenu.Width = 200 ' kibontott menü szélessége

        ' Hamburger gomb beállítása
        btnHamburger = New Button()
        btnHamburger.Text = "☰" ' hamburger ikon (Unicode)
        btnHamburger.Font = New Font("Segoe UI", 16, FontStyle.Bold)
        btnHamburger.ForeColor = Color.White
        btnHamburger.BackColor = Color.DodgerBlue
        btnHamburger.FlatStyle = FlatStyle.Flat
        btnHamburger.FlatAppearance.BorderSize = 0
        btnHamburger.Size = New Size(40, 40)
        btnHamburger.Location = New Point(0, 0)
        AddHandler btnHamburger.Click, AddressOf BtnHamburger_Click

        ' Gomb hozzáadása a panelhez
        panelMenu.Controls.Add(btnHamburger)

        ' Menüt hozzáadjuk a UserControl-hez
        Me.Controls.Add(panelMenu)

        ' UserControl méretét igazítsuk a panelhez
        Me.Width = panelMenu.Width
        Me.Dock = DockStyle.Left
    End Sub

    Private Sub BtnHamburger_Click(sender As Object, e As EventArgs)
        ' Menü szélességének változtatása
        If isExpanded Then
            ' Összehúzás
            panelMenu.Width = 50
            btnHamburger.Text = "→"
            isExpanded = False
        Else
            ' Kibontás
            panelMenu.Width = 200
            btnHamburger.Text = "☰"
            isExpanded = True
        End If
        ' UserControl szélességét is állítsuk
        Me.Width = panelMenu.Width

        ' Az esemény kiváltása, hogy a form értesüljön a kattintásról
        RaiseEvent HamburgerClicked(Me, EventArgs.Empty)
    End Sub
End Class
