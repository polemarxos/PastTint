Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks

''' <summary>
''' The restoration: Qwen-Image Edit 2511 or 2.1 looks at the whole photo and draws it again without the damage. It works at about one
''' megapixel; larger results get their detail from SeedVR2.
''' </summary>
Public Module Redrawer
    ''' <summary>Larger results are made at this size and enlarged a little.</summary>
    Private Const MostPixels As Double = 8000000
    Private Const Lap As Integer = 96
    ''' <summary>Only for the self-test: a smaller picture, because the processor needs hours for a full one.</summary>
    Friend Property TestPixels As Double

    ''' <summary>The size the model works at: one megapixel, sides that divide by 32.</summary>
    Public Function DrawSize(w As Integer, h As Integer) As (W As Integer, H As Integer)
        Dim k = Math.Sqrt(If(TestPixels > 0, TestPixels, 1048576.0) / (CDbl(w) * h))
        Return (Math.Clamp(CInt(Math.Round(w * k / 32)) * 32, 256, 2048), Math.Clamp(CInt(Math.Round(h * k / 32)) * 32, 256, 2048))
    End Function

    ''' <summary>
    ''' Qwen-Image 2.1 moves the picture by 35 to 45 pixels to the left, whatever its size. The margin around the photo is what
    ''' gets lost then, not the photo.
    ''' </summary>
    Private Const MarginX As Integer = 64
    Private Const MarginY As Integer = 32
    ''' <summary>Only for comparing in the self-test.</summary>
    Friend Property TryMargin As Boolean?

    Public Function AddMargin(p As Pic) As Pic
        Dim r As New Pic(p.W + 2 * MarginX, p.H + 2 * MarginY)
        For y = 0 To r.H - 1
            Dim v = Mirror(y - MarginY, p.H)
            For x = 0 To r.W - 1
                Dim u = Mirror(x - MarginX, p.W), i = (y * r.W + x) * 3, j = (v * p.W + u) * 3
                For c = 0 To 2 : r.D(i + c) = p.D(j + c) : Next
            Next
        Next
        Return r
    End Function

    Private Function Mirror(i As Integer, n As Integer) As Integer
        If i < 0 Then i = -1 - i
        If i >= n Then i = 2 * n - 1 - i
        Return Math.Clamp(i, 0, n - 1)
    End Function

    ''' <summary>The photo drawn again, lying exactly over the photo.</summary>
    Public Function Draw(engine As SdEngine, photo As Pic, text As String, seed As Integer, ownColours As Boolean, neutral_ As Boolean, progress As Action(Of Double), ct As CancellationToken) As Pic
        Dim size = DrawSize(photo.W, photo.H)
        Dim folder = Directory.CreateTempSubdirectory("pasttint-").FullName
        Try
            Dim i = Path.Combine(folder, "in.png"), o = Path.Combine(folder, "out.png")
            Dim input = photo.Resize(size.W, size.H)
            ' Qwen-Image Edit 2511 colours a brown photo well and hardly moves it; 2.1 needs grey and a margin
            Dim small = Not SdEngine.IsEdit(engine.DrawModel)
            If If(Prompt.TryNeutral, neutral_ AndAlso small) Then input = Neutral(input)
            Dim margin = If(TryMargin, small), wide = If(margin, AddMargin(input), input)
            Png.Save(wide, i)
            engine.Redraw(i, o, wide.W, wide.H, text, seed, progress, ct)
            Dim drawn = Png.Load(o)
            If drawn.W <> wide.W OrElse drawn.H <> wide.H Then drawn = drawn.Resize(wide.W, wide.H)
            Dim place = Mixing.Locate(wide, drawn)
            Log.Write($"Redrawn at {wide.W} x {wide.H}, seed {seed}: likeness {place.Still:0.000} to {place.Likeness:0.000}, moved {place.Dx * wide.W:0.0} / {place.Dy * wide.W:0.0} px, zoom {place.Zoom:0.000}")
            ' a very damaged photo says little about its exact place: then nothing is moved
            If place.Likeness >= 0.6 AndAlso place.Likeness > place.Still + 0.005 Then drawn = Mixing.MoveBack(drawn, place, EdgeFill(wide, Mixing.MoveBack(drawn, place)))
            If margin Then drawn = drawn.Crop(MarginX, MarginY, size.W, size.H)
            Return If(ownColours, Mixing.MatchColors(input, drawn), drawn)
        Finally
            Remove(folder)
        End Try
    End Function

    ''' <summary>For colouring: grey, from black to white. The model keeps a brown or faded tone when it sees one.</summary>
    Public Function Neutral(p As Pic) As Pic
        Dim n = p.W * p.H, y(n - 1) As Byte, hist(255) As Integer
        For i = 0 To n - 1
            y(i) = Pic.ToByte(Pic.Luma(p.D(i * 3), p.D(i * 3 + 1), p.D(i * 3 + 2)))
            hist(y(i)) += 1
        Next
        Dim lo = 0, hi = 255, s = hist(0)
        While s < n * 0.005 AndAlso lo < 254 : lo += 1 : s += hist(lo) : End While
        s = hist(255)
        While s < n * 0.005 AndAlso hi > lo + 1 : hi -= 1 : s += hist(hi) : End While
        ' an almost empty picture is not torn apart
        Dim k = CSng(Math.Min(4, 255.0 / (hi - lo))), r As New Pic(p.W, p.H)
        For i = 0 To n - 1
            Dim v = Pic.ToByte((CInt(y(i)) - lo) * k)
            r.D(i * 3) = v : r.D(i * 3 + 1) = v : r.D(i * 3 + 2) = v
        Next
        Return r
    End Function

    ''' <summary>For an edge that the model left out when it moved the picture: the photo with the brightness and the colours of the redrawn picture.</summary>
    Public Function EdgeFill(photo As Pic, moved As Pic) As Pic
        Dim light = Tones(photo, moved), r As New Pic(photo.W, photo.H)
        Dim soft = moved.Resize(Math.Max(2, moved.W \ 24), Math.Max(2, moved.H \ 24)).Resize(moved.W, moved.H)
        For i = 0 To r.D.Length - 1 Step 3
            Dim y = light(Pic.ToByte(CSng(Pic.Luma(photo.D(i), photo.D(i + 1), photo.D(i + 2))))), s = Pic.Luma(soft.D(i), soft.D(i + 1), soft.D(i + 2))
            For c = 0 To 2 : r.D(i + c) = Pic.ToByte(CSng(CDbl(y) + soft.D(i + c) - s)) : Next
        Next
        Return r
    End Function

    ''' <summary>Brings the redrawn picture to the wanted size.</summary>
    Public Function Enlarge(engine As SdEngine, drawn As Pic, tw As Integer, th As Integer, progress As Action(Of Double), ct As CancellationToken) As Pic
        If Not NeedsDetail(drawn.W, drawn.H, tw, th) Then Return drawn.Resize(tw, th)
        Dim k = Math.Min(1, Math.Sqrt(MostPixels / (CDbl(tw) * th)))
        Dim big = drawn.Resize(Math.Max(16, CInt(tw * k)), Math.Max(16, CInt(th * k)))
        Dim y = Mixing.MatchColors(big, Clean(engine, big, progress, ct))
        Return If(y.W = tw AndAlso y.H = th, y, y.Resize(tw, th))
    End Function

    ''' <summary>True when plain enlarging would look soft.</summary>
    Public Function NeedsDetail(w As Integer, h As Integer, tw As Integer, th As Integer) As Boolean
        Return CDbl(tw) * th > 1.3 * w * h
    End Function

    ''' <summary>Where the parts of a long side begin: equal parts of at most size, overlapping by at least lap.</summary>
    Public Function Parts(length As Integer, size As Integer, lap As Integer) As Integer()
        If length <= size Then Return {0}
        Dim n = CInt(Math.Ceiling((length - lap) / CDbl(size - lap)))
        Return Enumerable.Range(0, n).Select(Function(i) CInt(Math.Round(i * (length - size) / CDbl(n - 1)))).ToArray()
    End Function

    ''' <summary>SeedVR2 on a picture that already has its final size.</summary>
    Private Function Clean(engine As SdEngine, p As Pic, progress As Action(Of Double), ct As CancellationToken) As Pic
        Dim size = engine.PartSize
        Do
            Try
                Return Clean(engine, p, size, progress, ct)
            Catch ex As EngineException When ex.Memory AndAlso size > 512
                ' other programs hold a part of the memory: smaller parts need less
                size = If(size > 768, 768, 512)
                Log.Write($"Trying again with parts of {size} pixels")
            End Try
        Loop
    End Function

    Private Function Clean(engine As SdEngine, p As Pic, size As Integer, progress As Action(Of Double), ct As CancellationToken) As Pic
        Dim xs = Parts(p.W, size, Lap), ys = Parts(p.H, size, Lap)
        Dim w = Math.Min(size, p.W), h = Math.Min(size, p.H)
        Dim folder = Directory.CreateTempSubdirectory("pasttint-").FullName
        Try
            Dim files As New List(Of (Input As String, Output As String))
            For Each y0 In ys
                For Each x0 In xs
                    Dim n = files.Count
                    files.Add((Path.Combine(folder, $"part{n}.png"), Path.Combine(folder, $"clean{n}.png")))
                    Png.Save(p.Crop(x0, y0, w, h), files(n).Input)
                Next
            Next
            ' the engine tells nothing about single parts, but each finished one is a new file
            Using watch As New Timer(Sub() progress?.Invoke(files.Where(Function(f) File.Exists(f.Output)).Count() / CDbl(files.Count)), Nothing, 400, 400)
                engine.Restore(files, folder, Nothing, ct)
            End Using
            Dim sum(p.W * p.H * 3 - 1) As Single, weight(p.W * p.H - 1) As Single, k = 0
            For Each y0 In ys
                For Each x0 In xs
                    Dim t = Png.Load(files(k).Output)
                    If t.W <> w OrElse t.H <> h Then t = t.Resize(w, h)
                    k += 1
                    For y = 0 To h - 1
                        Dim wy = Math.Min(1.0F, Math.Min(If(y0 = 0, 1.0F, (y + 1) / CSng(Lap)), If(y0 + h >= p.H, 1.0F, (h - y) / CSng(Lap))))
                        For x = 0 To w - 1
                            Dim g = wy * Math.Min(1.0F, Math.Min(If(x0 = 0, 1.0F, (x + 1) / CSng(Lap)), If(x0 + w >= p.W, 1.0F, (w - x) / CSng(Lap))))
                            Dim i = (y0 + y) * p.W + x0 + x, j = (y * w + x) * 3
                            weight(i) += g
                            sum(i * 3) += t.D(j) * g : sum(i * 3 + 1) += t.D(j + 1) * g : sum(i * 3 + 2) += t.D(j + 2) * g
                        Next
                    Next
                Next
            Next
            Dim r As New Pic(p.W, p.H)
            For i = 0 To weight.Length - 1
                For c = 0 To 2 : r.D(i * 3 + c) = Pic.ToByte(sum(i * 3 + c) / weight(i)) : Next
            Next
            Return r
        Finally
            Remove(folder)
        End Try
    End Function

    Private Sub Remove(folder As String)
        Try
            Directory.Delete(folder, True)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub

    ''' <summary>
    ''' For bringing back the original: which brightness in the photo stands for which brightness in the result, so that a
    ''' piece of a faded photo does not look like a patch.
    ''' </summary>
    Public Function Tones(photo As Pic, result As Pic) As Byte()
        Const Bins As Integer = 32
        Dim k = Math.Min(1, 300.0 / Math.Max(photo.W, photo.H))
        Dim sw = Math.Max(2, CInt(photo.W * k)), sh = Math.Max(2, CInt(photo.H * k)), n = sw * sh
        Dim a = photo.Resize(sw, sh), b = result.Resize(sw, sh)
        Dim sum(Bins - 1) As Double, many(Bins - 1) As Integer
        For i = 0 To n - 1
            Dim q = Math.Min(Bins - 1, CInt(Fix(Pic.Luma(a.D(i * 3), a.D(i * 3 + 1), a.D(i * 3 + 2)))) * Bins \ 256)
            sum(q) += Pic.Luma(b.D(i * 3), b.D(i * 3 + 1), b.D(i * 3 + 2)) : many(q) += 1
        Next
        Dim xs As New List(Of Double), d As New List(Of Double), most = 0.0
        For q = 0 To Bins - 1
            If many(q) < Math.Max(4, n * 0.002) Then Continue For
            Dim x = (q + 0.5) * 256 / Bins
            most = Math.Max(most, sum(q) / many(q))
            xs.Add(x) : d.Add(most - x)
        Next
        Dim raw(255) As Double, r(255) As Byte, low = 0.0
        For v = 0 To 255
            If xs.Count = 0 Then Exit For
            Dim i = 0
            While i < xs.Count AndAlso xs(i) < v : i += 1 : End While
            raw(v) = If(i = 0, d(0), If(i = xs.Count, d(d.Count - 1), d(i - 1) + (d(i) - d(i - 1)) * (v - xs(i - 1)) / (xs(i) - xs(i - 1))))
        Next
        For v = 0 To 255
            Dim s = 0.0, weight = 0.0
            For i = Math.Max(0, v - 20) To Math.Min(255, v + 20)
                Dim g = Math.Exp(-(i - v) * (i - v) / 128.0)
                s += raw(i) * g : weight += g
            Next
            low = Math.Max(low, v + s / weight)
            r(v) = Pic.ToByte(CSng(low))
        Next
        Return r
    End Function
End Module
