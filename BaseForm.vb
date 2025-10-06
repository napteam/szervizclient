' BaseForm.vb
Public Class BaseForm
    Inherits Form

    Public Sub New()
        ' Beállítod a közös ikont (pl. beágyazott erőforrásból)
        Me.Icon = New Icon(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("TELYES.NAMESPACE.napteam_icon.ico"))
    End Sub
End Class


