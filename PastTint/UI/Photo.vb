Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Public Enum PhotoState
    Waiting
    Restored
    Saved
    Failed
End Enum

''' <summary>A photo in the list on the left.</summary>
Public Class Photo
    Public Property File As String
    Public Property Thumb As Bitmap
    Public Property Work As Work
    Public ReadOnly Property History As New History
    Public Property State As PhotoState
    ''' <summary>Painted or cropped since the last save.</summary>
    Public Property Touched As Boolean

    Public ReadOnly Property Name As String
        Get
            Return Path.GetFileNameWithoutExtension(File)
        End Get
    End Property
End Class

''' <summary>Reads and writes picture files.</summary>
Public Module PhotoFiles
    Public ReadOnly Extensions As String() = {".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".tif", ".tiff", ".bmp", ".gif"}
    ''' <summary>Larger scans are reduced to this many pixels.</summary>
    Public Const MostPixels As Long = 40000000

    Public Function Load(file As String) As Pic
        ' through memory, so that the file is not locked; with its colour profile applied
        Using ms As New MemoryStream(IO.File.ReadAllBytes(file)), img As New Bitmap(ms, True)
            Turn(img)
            Dim p = ToPic(img)
            Dim n = CLng(p.W) * p.H
            If n <= MostPixels Then Return p
            Dim k = Math.Sqrt(MostPixels / CDbl(n))
            Return p.Resize(CInt(p.W * k), CInt(p.H * k))
        End Using
    End Function

    ''' <summary>Turns the picture the way the camera or scanner says it should be seen.</summary>
    Private Sub Turn(img As Bitmap)
        If Not img.PropertyIdList.Contains(&H112) Then Return
        Dim o = img.GetPropertyItem(&H112).Value
        If o Is Nothing OrElse o.Length = 0 OrElse o(0) < 2 OrElse o(0) > 8 Then Return
        img.RotateFlip({RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone, RotateFlipType.RotateNoneFlipY, RotateFlipType.Rotate90FlipX,
                        RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone}(o(0) - 2))
    End Sub

    Public Function ToPic(img As Bitmap) As Pic
        Dim p As New Pic(img.Width, img.Height)
        Dim src = img
        If img.PixelFormat <> PixelFormat.Format24bppRgb Then
            ' transparent parts become white
            src = New Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb)
            Using g = Graphics.FromImage(src)
                g.Clear(Color.White)
                g.DrawImage(img, New Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel)
            End Using
        End If
        Dim d = src.LockBits(New Rectangle(0, 0, p.W, p.H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb)
        Try
            For y = 0 To p.H - 1 : Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), p.D, y * p.W * 3, p.W * 3) : Next
        Finally
            src.UnlockBits(d)
            If src IsNot img Then src.Dispose()
        End Try
        Return p
    End Function

    Public Function ToBitmap(p As Pic) As Bitmap
        Dim b As New Bitmap(p.W, p.H, PixelFormat.Format24bppRgb)
        Dim d = b.LockBits(New Rectangle(0, 0, p.W, p.H), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb)
        For y = 0 To p.H - 1 : Marshal.Copy(p.D, y * p.W * 3, IntPtr.Add(d.Scan0, y * d.Stride), p.W * 3) : Next
        b.UnlockBits(d)
        Return b
    End Function

    Public Function MakeThumb(p As Pic, size As Integer) As Bitmap
        Dim k = size / CDbl(Math.Min(p.W, p.H))
        Using b = ToBitmap(p.Resize(Math.Max(1, CInt(p.W * k)), Math.Max(1, CInt(p.H * k))))
            Dim r As New Bitmap(size, size)
            Using g = Graphics.FromImage(r)
                g.DrawImage(b, New Rectangle((size - b.Width) \ 2, (size - b.Height) \ 3, b.Width, b.Height))
            End Using
            Return r
        End Using
    End Function

    ''' <summary>Writes the picture with the resolution and the camera data (date, place…) of the original.</summary>
    Public Sub Save(p As Pic, file As String, original As String, scale As Integer)
        Dim tmp = file & ".tmp"
        Using b = ToBitmap(p)
            Try
                If original IsNot Nothing AndAlso IO.File.Exists(original) Then
                    Using ms As New MemoryStream(IO.File.ReadAllBytes(original)), o As New Bitmap(ms)
                        If o.HorizontalResolution > 1 AndAlso o.HorizontalResolution < 10000 Then b.SetResolution(o.HorizontalResolution * scale, o.VerticalResolution * scale)
                        If Not file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) Then CopyData(o, b)
                    End Using
                End If
            Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is ExternalException OrElse TypeOf ex Is IOException
                Log.Write("The data of the original could not be copied", ex)
            End Try
            Select Case Path.GetExtension(file).ToLowerInvariant()
                Case ".png" : b.Save(tmp, ImageFormat.Png)
                Case ".tif", ".tiff"
                    Using e As New EncoderParameters(1)
                        e.Param(0) = New EncoderParameter(Encoder.Compression, CLng(EncoderValue.CompressionLZW))
                        b.Save(tmp, Codec(ImageFormat.Tiff), e)
                    End Using
                Case Else
                    Using e As New EncoderParameters(1)
                        e.Param(0) = New EncoderParameter(Encoder.Quality, 95L)
                        b.Save(tmp, Codec(ImageFormat.Jpeg), e)
                    End Using
            End Select
        End Using
        IO.File.Move(tmp, file, True)
    End Sub

    Private Sub CopyData(o As Bitmap, b As Bitmap)
        For Each it In o.PropertyItems
            Select Case it.Id
                Case &H10E, &H10F, &H110, &H131, &H132, &H13B, &H8298, &H9003, &H9004, &H920A, &H829A, &H829D, &H8827
                    b.SetPropertyItem(it)
                Case 1 To 31        ' place
                    b.SetPropertyItem(it)
            End Select
        Next
    End Sub

    Private Function Codec(f As ImageFormat) As ImageCodecInfo
        Return ImageCodecInfo.GetImageEncoders().First(Function(c) c.FormatID = f.Guid)
    End Function

    Public Function FreeName(folder As String, name As String, ext As String) As String
        Dim p = Path.Combine(folder, name & "." & ext)
        Dim i = 2
        While IO.File.Exists(p)
            p = Path.Combine(folder, $"{name} ({i}).{ext}")
            i += 1
        End While
        Return p
    End Function
End Module

Public Class PhotoList
    Inherits ListBox

    Public Sub New()
        DrawMode = DrawMode.OwnerDrawFixed
        ItemHeight = Dip(62)
        BorderStyle = BorderStyle.None
        IntegralHeight = False
        DoubleBuffered = True
        Font = Theme.F(9.5F)
        AccessibleName = Lang.T("Φωτογραφίες", "Photos")
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        Theme.Native(Me)
    End Sub

    Protected Overrides Sub OnDrawItem(e As DrawItemEventArgs)
        If e.Index < 0 OrElse e.Index >= Items.Count OrElse e.Bounds.Width <= 0 OrElse e.Bounds.Height <= 0 Then Return
        Using buf = BufferedGraphicsManager.Current.Allocate(e.Graphics, e.Bounds)
            Dim g = buf.Graphics
            Using back As New SolidBrush(BackColor)
                g.FillRectangle(back, e.Bounds)
            End Using
            Dim p = DirectCast(Items(e.Index), Photo)
            Dim r = New Rectangle(e.Bounds.X + Dip(8), e.Bounds.Y + Dip(2), e.Bounds.Width - Dip(16), e.Bounds.Height - Dip(4))
            If e.Index = SelectedIndex Then Theme.Fill(g, r, Dip(8), Theme.AccentSoft)
            Dim t = New Rectangle(r.X + Dip(6), r.Y + Dip(6), Dip(46), Dip(46))
            If p.Thumb IsNot Nothing Then
                Dim old = g.Save()
                Using path = Theme.Round(t, Dip(6)) : g.SetClip(path) : End Using
                g.DrawImage(p.Thumb, t)
                g.Restore(old)
            Else
                Theme.Fill(g, t, Dip(6), Theme.Raised)
                Icons.Draw(g, "photo", Rectangle.Inflate(t, -Dip(12), -Dip(12)), Theme.Dim_)
            End If
            Dim x = t.Right + Dip(10), w = r.Right - Dip(8) - x
            Theme.Text(g, p.Name, Theme.F(9.5F, True), New Rectangle(x, r.Y + Dip(9), w, Dip(20)), Theme.Ink, LeftText)
            Dim s = "", c = Theme.Dim_
            Select Case p.State
                Case PhotoState.Restored : s = Lang.T("Έτοιμη, όχι αποθηκευμένη", "Restored, not saved") : c = Theme.Mix(Theme.Accent, Theme.Ink, 0.3)
                Case PhotoState.Saved : s = Lang.T("Αποθηκεύτηκε", "Saved")
                Case PhotoState.Failed : s = Lang.T("Δεν άνοιξε", "Could not be opened") : c = Theme.Danger
                Case Else : s = Lang.T("Πρωτότυπο", "Original")
            End Select
            Theme.Text(g, s, Theme.F(8.5F), New Rectangle(x, r.Y + Dip(30), w, Dip(18)), c, LeftText)
            buf.Render(e.Graphics)
        End Using
    End Sub
End Class
