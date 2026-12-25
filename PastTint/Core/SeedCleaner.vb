Imports System.ComponentModel
Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks

''' <summary>
''' Cleans and enlarges with SeedVR2. The model knows ordinary photos: a dark or faded one comes back with bright edges, and it may
''' change what it does not understand (in a test a moustache was gone). So it gets the photo with corrected tones, its brightness is
''' brought back to that of the photo, and the light cleaning, which invents nothing, keeps the faces and every place that changed.
''' </summary>
Public Module SeedCleaner
    ''' <summary>Larger results are made at this size and enlarged a little.</summary>
    Private Const MostPixels As Double = 8000000
    Private Const Lap As Integer = 96

    ''' <summary>How much of the cleaned picture is used for a position of the grain slider.</summary>
    Public Function Amount(scale As Integer, grain As Double) As Single
        Dim a = 1 - (1 - grain) * (1 - grain)
        Return CSng(If(scale > 1, 0.5 + 0.5 * a, a))
    End Function

    Public Function Run(nets As Nets, p As Pic, scale As Integer, grain As Double, progress As Action(Of Double), ct As CancellationToken) As Pic
        Dim tw = p.W * scale, th = p.H * scale, share = Amount(scale, grain)
        Dim k = Math.Min(1, Math.Sqrt(MostPixels / (CDbl(tw) * th)))
        Dim w = Math.Max(16, CInt(tw * k)), h = Math.Max(16, CInt(th * k))
        Dim curves = Work.Curves(p, 1), mono = p.IsMono()
        ' the finest pixels of a large scan are only film grain
        Dim src = If(scale = 1 AndAlso Math.Max(p.W, p.H) > 1600, p.Resize((p.W + 1) \ 2, (p.H + 1) \ 2), p)
        Dim faces = FaceFinder.Find(nets, p, ct)
        ' first at the size of the photo: enlarged scratches look like writing to the model, and it would draw letters
        Dim fw = If(scale = 1, w, Math.Min(w, p.W)), fh = If(scale = 1, h, Math.Min(h, p.H)), share1 = If(scale = 1, 0.97, 0.35)
        Dim y = Once(nets, Tones(src, curves, mono), fw, fh, mono, faces, fw / CDbl(p.W), Sub(f) progress?.Invoke(share1 * f), ct)
        If fw < w Then y = Once(nets, y, w, h, mono, faces, w / CDbl(p.W), Sub(f) progress?.Invoke(share1 + (0.97 - share1) * f), ct)

        ' the change goes back into the tones of the photo
        Dim back = curves.Select(Function(c) Inverse(c)).ToArray()
        Dim out As New Pic(tw, th)
        Parallel.For(0, th,
            Sub(j)
                Dim b(2) As Single, tt(2) As Single, yy(2) As Single
                For i = 0 To tw - 1
                    Dim u = (i + 0.5) / tw, v = (j + 0.5) / th
                    p.Sample(u * p.W - 0.5, v * p.H - 0.5, b(0), b(1), b(2))
                    y.Sample(u * w - 0.5, v * h - 0.5, yy(0), yy(1), yy(2))
                    For c = 0 To 2 : tt(c) = At(curves(c), b(c)) : Next
                    Dim grey = If(mono, Pic.Luma(tt(0), tt(1), tt(2)), 0.0F)
                    ' a little noise under one step of brightness: smooth skies would show bands after the tone correction
                    Dim o = (j * tw + i) * 3, noise = (((CLng(i) * 73856093) Xor (CLng(j) * 19349663)) * 83492791 >> 8 And 255) / 255.0F - 0.5F
                    For c = 0 To 2
                        Dim from = If(mono, grey, tt(c))
                        out.D(o + c) = Pic.ToByte(b(c) + At(back(c), from + (yy(c) - from) * share) - At(back(c), tt(c)) + noise)
                    Next
                Next
            End Sub)
        progress?.Invoke(1)
        Return out
    End Function

    ''' <summary>One run of SeedVR2. It starts from a lightly cleaned picture: from the photo itself the large model would keep the grain.</summary>
    Private Function Once(nets As Nets, src As Pic, w As Integer, h As Integer, mono As Boolean, faces As List(Of Face), k As Double, progress As Action(Of Double), ct As CancellationToken) As Pic
        ' what runs in this program comes first: the engine needs the whole memory of the graphics card
        Dim z = w / CDbl(src.W)
        Dim light = Upscaler.Fast(nets, src, If(z > 2, 4, If(z > 1, 2, 1)), 1, Sub(f) progress(0.1 * f), ct).Resize(w, h)
        nets.Release()
        Dim t = src.Resize(w, h)
        Parallel.For(0, h, Sub(j)
                               For i = j * w * 3 To (j + 1) * w * 3 - 1 : t.D(i) = Pic.ToByte(t.D(i) * 0.3F + light.D(i) * 0.7F) : Next
                           End Sub)
        t.Changed()
        Dim y = MatchTones(t, Clean(nets.Seed, t, Sub(f) progress(0.1 + 0.9 * f), ct), mono)
        Dim kept = KeepTrue(y, light, z, faces, k)
        Log.Write($"SeedVR2 on {w} x {h}: {kept * 100:0} % kept from the light cleaning, {faces.Count} faces")
        Return y
    End Function

    Private Function Tones(p As Pic, curves As Byte()(), mono As Boolean) As Pic
        Dim r As New Pic(p.W, p.H)
        Parallel.For(0, p.H, Sub(j)
                                 For i = j * p.W * 3 To (j + 1) * p.W * 3 - 3 Step 3
                                     Dim b = curves(0)(p.D(i)), g = curves(1)(p.D(i + 1)), rr = curves(2)(p.D(i + 2))
                                     If mono Then
                                         b = Pic.ToByte(Pic.Luma(b, g, rr)) : g = b : rr = b
                                     End If
                                     r.D(i) = b : r.D(i + 1) = g : r.D(i + 2) = rr
                                 Next
                             End Sub)
        Return r
    End Function

    Private Function At(t As Byte(), v As Single) As Single
        Dim i = Math.Clamp(CInt(Fix(v)), 0, 254)
        Return t(i) + (CInt(t(i + 1)) - t(i)) * Math.Clamp(v - i, 0, 1)
    End Function

    Private Function At(t As Single(), v As Single) As Single
        Dim i = Math.Clamp(CInt(Fix(v)), 0, 254)
        Return t(i) + (t(i + 1) - t(i)) * Math.Clamp(v - i, 0, 1)
    End Function

    ''' <summary>Which brightness a rising curve turns into 0, 1, 2 … 255.</summary>
    Public Function Inverse(curve As Byte()) As Single()
        Dim r(255) As Single, i = 0
        For v = 0 To 255
            While i < 255 AndAlso curve(i) < v : i += 1 : End While
            ' where many values share one result, the middle of them
            Dim last = i
            While last < 255 AndAlso curve(last + 1) = curve(i) : last += 1 : End While
            If curve(i) = v Then
                r(v) = If(v = 0, last, If(v = 255, i, (i + last) / 2.0F))
            ElseIf i = 0 OrElse curve(i) < v Then
                r(v) = i
            Else
                r(v) = i - (CInt(curve(i)) - v) / CSng(CInt(curve(i)) - curve(i - 1))
            End If
        Next
        Return r
    End Function

    ''' <summary>
    ''' Gives y the brightness of t: for every brightness in y, what t has on average in the same places. One curve for the whole
    ''' picture, so nothing glows at edges.
    ''' </summary>
    Public Function MatchTones(t As Pic, y As Pic, mono As Boolean) As Pic
        Const Bins As Integer = 32
        Dim k = Math.Min(1, 400.0 / Math.Max(t.W, t.H))
        Dim sw = Math.Max(2, CInt(t.W * k)), sh = Math.Max(2, CInt(t.H * k))
        Dim a = t.Resize(sw, sh), b = y.Resize(sw, sh), n = sw * sh
        Dim luts(2)() As Byte
        For c = 0 To 2
            Dim sum(Bins - 1) As Double, many(Bins - 1) As Integer
            For i = c To n * 3 - 1 Step 3
                Dim q = b.D(i) * Bins \ 256
                sum(q) += a.D(i) : many(q) += 1
            Next
            Dim xs As New List(Of Double), d As New List(Of Double), most = 0.0
            For q = 0 To Bins - 1
                If many(q) < Math.Max(4, n * 0.002) Then Continue For
                Dim x = (q + 0.5) * 256 / Bins
                most = Math.Max(most, sum(q) / many(q))
                xs.Add(x) : d.Add(most - x)
            Next
            Dim raw(255) As Double
            For v = 0 To 255
                If xs.Count = 0 Then Continue For
                Dim i = 0
                While i < xs.Count AndAlso xs(i) < v : i += 1 : End While
                If i = xs.Count Then i = -1
                raw(v) = If(i = 0, d(0), If(i < 0, d(d.Count - 1), d(i - 1) + (d(i) - d(i - 1)) * (v - xs(i - 1)) / (xs(i) - xs(i - 1))))
            Next
            luts(c) = New Byte(255) {}
            Dim low = 0.0
            For v = 0 To 255
                Dim s = 0.0, weight = 0.0
                For i = Math.Max(0, v - 20) To Math.Min(255, v + 20)
                    Dim g = Math.Exp(-(i - v) * (i - v) / 128.0)
                    s += raw(i) * g : weight += g
                Next
                low = Math.Max(low, v + s / weight)
                luts(c)(v) = Pic.ToByte(CSng(low))
            Next
        Next
        Dim r As New Pic(y.W, y.H)
        Parallel.For(0, y.H, Sub(j)
                                 For i = j * y.W * 3 To (j + 1) * y.W * 3 - 3 Step 3
                                     If mono Then
                                         Dim g = luts(1)(Pic.ToByte(Pic.Luma(y.D(i), y.D(i + 1), y.D(i + 2))))
                                         r.D(i) = g : r.D(i + 1) = g : r.D(i + 2) = g
                                     Else
                                         For c = 0 To 2 : r.D(i + c) = luts(c)(y.D(i + c)) : Next
                                     End If
                                 Next
                             End Sub)
        Return r
    End Function

    ' ---------- what must not change ----------

    ''' <summary>
    ''' Puts the true picture back into y at faces and where y shows something else: compared are small averages, so grain, scratches
    ''' and sharpness do not count. unit = pixels of y per pixel of the photo, k = the same for the faces. Returns how much was put back.
    ''' </summary>
    Public Function KeepTrue(y As Pic, real As Pic, unit As Double, faces As IEnumerable(Of Face), k As Double) As Double
        Const Low As Single = 10, High As Single = 26
        Dim gw = Math.Clamp(CInt(y.W / (5 * unit)), 2, y.W), gh = Math.Clamp(CInt(y.H / (5 * unit)), 2, y.H)
        Dim a = y.Resize(gw, gh), b = real.Resize(gw, gh)
        Dim raw(gw * gh - 1) As Single, wide(gw * gh - 1) As Single
        For i = 0 To raw.Length - 1
            Dim d = Math.Abs(Pic.Luma(a.D(i * 3), a.D(i * 3 + 1), a.D(i * 3 + 2)) - Pic.Luma(b.D(i * 3), b.D(i * 3 + 1), b.D(i * 3 + 2)))
            raw(i) = Math.Clamp((d - Low) / (High - Low), 0, 1)
        Next
        For j = 0 To gh - 1
            For i = 0 To gw - 1
                Dim most = 0.0F
                For jj = Math.Max(0, j - 1) To Math.Min(gh - 1, j + 1)
                    For ii = Math.Max(0, i - 1) To Math.Min(gw - 1, i + 1) : most = Math.Max(most, raw(jj * gw + ii)) : Next
                Next
                For Each f In faces
                    Dim dx = ((i + 0.5) * y.W / gw - (f.X + f.W / 2) * k) / Math.Max(1, f.W * 0.7 * k), dy = ((j + 0.5) * y.H / gh - (f.Y + f.H / 2) * k) / Math.Max(1, f.H * 0.7 * k)
                    most = Math.Max(most, CSng(Math.Clamp(2 - 1.4 * Math.Sqrt(dx * dx + dy * dy), 0, 1)))
                Next
                wide(j * gw + i) = most
            Next
        Next
        Parallel.For(0, y.H,
            Sub(j)
                Dim v = Math.Clamp((j + 0.5) * gh / y.H - 0.5, 0, gh - 1.001), j0 = CInt(Math.Floor(v)), tv = CSng(v - j0)
                For i = 0 To y.W - 1
                    Dim u = Math.Clamp((i + 0.5) * gw / y.W - 0.5, 0, gw - 1.001), i0 = CInt(Math.Floor(u)), tu = CSng(u - i0), q = j0 * gw + i0
                    Dim g = (wide(q) * (1 - tu) + wide(q + 1) * tu) * (1 - tv) + (wide(q + gw) * (1 - tu) + wide(q + gw + 1) * tu) * tv
                    If g <= 0 Then Continue For
                    Dim o = (j * y.W + i) * 3
                    For c = 0 To 2 : y.D(o + c) = Pic.ToByte(y.D(o + c) + (CInt(real.D(o + c)) - y.D(o + c)) * g) : Next
                Next
            End Sub)
        y.Changed()
        Return wide.Average()
    End Function

    ' ---------- the engine ----------

    ''' <summary>Where the parts of a long side begin: equal parts of at most size, overlapping by at least lap.</summary>
    Public Function Parts(length As Integer, size As Integer, lap As Integer) As Integer()
        If length <= size Then Return {0}
        Dim n = CInt(Math.Ceiling((length - lap) / CDbl(size - lap)))
        Return Enumerable.Range(0, n).Select(Function(i) CInt(Math.Round(i * (length - size) / CDbl(n - 1)))).ToArray()
    End Function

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
            Using watch As New Timer(Sub() progress(files.Where(Function(f) File.Exists(f.Output)).Count() / CDbl(files.Count)), Nothing, 400, 400)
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
            Try
                Directory.Delete(folder, True)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            End Try
        End Try
    End Function

    ''' <summary>Errors after which the small network does the work instead.</summary>
    Public Function CanGoOn(ex As Exception) As Boolean
        Return TypeOf ex Is EngineException OrElse TypeOf ex Is IOException OrElse TypeOf ex Is InvalidDataException OrElse TypeOf ex Is Win32Exception OrElse TypeOf ex Is UnauthorizedAccessException
    End Function
End Module
