Imports System.IO
Imports System.Management
Imports System.Windows.Forms

Public Class FormRegisztracio
    Inherits Form

    Private lblNev As New Label()
    Private lblTipus As New Label()
    Private txtNev As New TextBox()
    Private txtTipus As New TextBox()
    Private btnMentes As New Button()

    Public Sub New()
        InitializeComponent()
        Me.Text = "Gép regisztráció"
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.StartPosition = FormStartPosition.CenterScreen
        Me.Size = New Size(400, 220)
        Me.MaximizeBox = False
        Me.MinimizeBox = False

        lblNev.Text = "Ügyfél neve:"
        lblNev.Location = New Point(30, 30)
        lblNev.AutoSize = True

        txtNev.Location = New Point(140, 25)
        txtNev.Width = 200
        txtNev.Text = SettingsService.Beallitasok.Nev

        lblTipus.Text = "Gép típusa:"
        lblTipus.Location = New Point(30, 70)
        lblTipus.AutoSize = True

        txtTipus.Location = New Point(140, 65)
        txtTipus.Width = 200

        ' Automatikusan kitöltjük a gép típusát, ha eddig nem volt megadva
        Dim autoTipus = GetGepTipusLeiras()
        If String.IsNullOrWhiteSpace(SettingsService.Beallitasok.Tipus) Then
            txtTipus.Text = autoTipus
        Else
            txtTipus.Text = SettingsService.Beallitasok.Tipus
        End If

        btnMentes.Text = "Mentés"
        btnMentes.Location = New Point(140, 110)
        AddHandler btnMentes.Click, AddressOf BtnMentes_Click

        Me.Controls.Add(lblNev)
        Me.Controls.Add(txtNev)
        Me.Controls.Add(lblTipus)
        Me.Controls.Add(txtTipus)
        Me.Controls.Add(btnMentes)
    End Sub

    Public ReadOnly Property FelhasznaloNev As String
        Get
            Return txtNev.Text.Trim()
        End Get
    End Property

    Public ReadOnly Property Geptipus As String
        Get
            Return txtTipus.Text.Trim()
        End Get
    End Property

    Private Sub BtnMentes_Click(sender As Object, e As EventArgs)
        Dim nev = txtNev.Text.Trim()
        Dim tipus = txtTipus.Text.Trim()

        If nev = "" Or tipus = "" Then
            MessageBox.Show("Kérlek tölts ki minden mezőt!", "Hiányzó adat", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Try
            SettingsService.Beallitasok.Nev = nev
            SettingsService.Beallitasok.Tipus = tipus
            SettingsService.Ments()
        Catch ex As Exception
            MessageBox.Show("Nem sikerült menteni: " & ex.Message, "Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End Try

        MessageBox.Show("A regisztráció sikeres volt!", "Kész", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

    Private Function GetGepTipusLeiras() As String
        Dim sb As New System.Text.StringBuilder()

        Try
            Dim board = New ManagementObjectSearcher("SELECT * FROM Win32_BaseBoard").Get().Cast(Of ManagementObject)().FirstOrDefault()
            Dim cpu = New ManagementObjectSearcher("SELECT * FROM Win32_Processor").Get().Cast(Of ManagementObject)().FirstOrDefault()
            Dim comp = New ManagementObjectSearcher("SELECT * FROM Win32_ComputerSystem").Get().Cast(Of ManagementObject)().FirstOrDefault()
            Dim video = New ManagementObjectSearcher("SELECT * FROM Win32_VideoController").Get().Cast(Of ManagementObject)().FirstOrDefault()

            If comp IsNot Nothing Then
                sb.Append(comp("Manufacturer")?.ToString())
                sb.Append(" ")
                sb.AppendLine(comp("Model")?.ToString())
            End If

            If cpu IsNot Nothing Then
                sb.AppendLine("CPU: " & cpu("Name")?.ToString())
            End If

            If comp IsNot Nothing Then
                Dim ramMB = CLng(comp("TotalPhysicalMemory")) \ (1024 * 1024)
                sb.AppendLine("RAM: " & ramMB & " MB")
            End If

            If video IsNot Nothing Then
                sb.AppendLine("GPU: " & video("Name")?.ToString())
            End If

        Catch ex As Exception
            sb.AppendLine("Géptípus automatikus meghatározása nem sikerült.")
        End Try

        Return sb.ToString().Trim()
    End Function

End Class

