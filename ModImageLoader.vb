Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Runtime.InteropServices
Imports SkiaSharp

Public Module ModImageLoader

    Public Function LoadImageSmart(path As String) As Image
        Dim ext = System.IO.Path.GetExtension(path).ToLower()
        If ext = ".webp" Then
            Try
                Using fs As FileStream = File.OpenRead(path)
                    Using skBitmap As SKBitmap = SKBitmap.Decode(fs)
                        If skBitmap Is Nothing Then Return Nothing
                        Return SKBitmapToBitmap(skBitmap)
                    End Using
                End Using
            Catch ex As Exception
                Return Nothing
            End Try
        Else
            Return Image.FromFile(path)
        End If
    End Function


    Public Function SKBitmapToBitmap(skBitmap As SKBitmap) As Bitmap
        If skBitmap Is Nothing Then Return Nothing
        Dim info = skBitmap.Info
        Dim bmp = New Bitmap(info.Width, info.Height, PixelFormat.Format32bppPArgb)
        Dim data = bmp.LockBits(New Rectangle(0, 0, info.Width, info.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb)
        Try
            Dim pixelBytes(info.BytesSize - 1) As Byte
            Marshal.Copy(skBitmap.GetPixels(), pixelBytes, 0, info.BytesSize)
            Marshal.Copy(pixelBytes, 0, data.Scan0, info.BytesSize)
        Finally
            bmp.UnlockBits(data)
        End Try
        Return bmp
    End Function

End Module

