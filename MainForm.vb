Imports System.IO
Imports Newtonsoft.Json

Public Class MainForm
    Inherits Form

    Public Sub New()
        InitializeComponent()
        Me.ShowInTaskbar = False
        Me.Opacity = 0
        Me.WindowState = FormWindowState.Minimized
        Me.FormBorderStyle = FormBorderStyle.None
        ' NE itt hívd a BetoltOfflineTudas()-t
    End Sub

    Private Sub MainForm_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        File.AppendAllText("debug.txt", "MainForm_Load elindult: " & DateTime.Now.ToString() & vbCrLf)
        BetoltOfflineTudas()


    End Sub


End Class