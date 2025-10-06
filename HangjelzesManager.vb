Imports System.Media
Imports System.IO
Module HangjelzesManager

    Private player As SoundPlayer

    Public Property HangjelzesBekapcsolva As Boolean = True

    Public Sub InitHangjelzes()
        Try
            Dim wavPath = Path.Combine(AppContext.BaseDirectory, "Ding.wav")
            Logger.Log($"🔊 Hang inicializálás – keresett fájl: {wavPath}")

            If File.Exists(wavPath) Then
                player = New SoundPlayer(wavPath)
                AddHandler player.LoadCompleted,
     Sub(sender As Object, e As System.ComponentModel.AsyncCompletedEventArgs)
         Logger.Log("✅ Ding.wav betöltve.")
     End Sub
                player.LoadAsync() ' UI-barát
            Else
                Logger.Log("🔇 Ding.wav nem található – rendszerhang fallback lesz.")
                player = Nothing
            End If

        Catch ex As Exception
            Logger.Log($"🔇 Hang betöltési hiba: {ex.Message}")
            player = Nothing
        End Try
    End Sub

    Public Sub JatszdLeHangjelzest(Optional fontos As Boolean = True)
        If Not HangjelzesBekapcsolva Then Return
        Try
            If player IsNot Nothing Then
                ' Play() nem blokkol, PlaySync() blokkolna
                player.Play()
            Else
                ' Biztonsági visszaesés – ne maradjon néma
                If fontos Then SystemSounds.Asterisk.Play()
            End If
        Catch ex As Exception
            Logger.Log($"🔇 Lejátszási hiba: {ex.Message}")
        End Try
    End Sub
End Module
