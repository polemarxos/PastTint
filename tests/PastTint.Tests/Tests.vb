Imports System.IO
Imports System.Threading
Imports Xunit

Public Class PictureTests
    Friend Shared Function Gradient(w As Integer, h As Integer) As Pic
        Dim p As New Pic(w, h)
        For y = 0 To h - 1
            For x = 0 To w - 1
                Dim v = CByte((x * 200 \ w) + (y * 50 \ h))
                For c = 0 To 2 : p.D((y * w + x) * 3 + c) = v : Next
            Next
        Next
        Return p
    End Function

    Friend Shared Function Plain(w As Integer, h As Integer, v As Byte) As Pic
        Dim p As New Pic(w, h)
        Array.Fill(p.D, v)
        Return p
    End Function

    <Theory>
    <InlineData(1)> <InlineData(2)> <InlineData(3)>
    Public Sub Turning_back_gives_the_same_picture(q As Integer)
        Dim p = Gradient(31, 17)
        Assert.Equal(p.D, p.Rotate(q).Rotate(4 - q).D)
        Dim m(30) As Byte
        Dim i = 0
        For i = 0 To 30 : m(i) = CByte(i) : Next
        Assert.Equal(m, Planes.Rotate(Planes.Rotate(m, 31, 1, q), If(q = 2, 31, 1), If(q = 2, 1, 31), 4 - q))
    End Sub

    <Fact>
    Public Sub A_quarter_turn_is_clockwise()
        Dim p As New Pic(2, 1)
        p.D(0) = 10 : p.D(3) = 20           ' left 10, right 20
        Dim r = p.Rotate(1)
        Assert.Equal((1, 2), (r.W, r.H))
        Assert.Equal(CByte(10), r.D(0))     ' left goes to the top
    End Sub

    <Theory>
    <InlineData(1)> <InlineData(3)> <InlineData(7)> <InlineData(400)>
    Public Sub Resizing_keeps_an_even_picture_even(n As Integer)
        Dim r = Plain(97, 53, 123).Resize(n, n)
        Assert.All(r.D, Sub(v) Assert.InRange(v, CByte(122), CByte(124)))
    End Sub

    <Fact>
    Public Sub Resizing_keeps_the_average()
        Dim p = Gradient(640, 480)
        Dim a = p.D.Average(Function(v) CInt(v)), b = p.Resize(101, 77).D.Average(Function(v) CInt(v))
        Assert.InRange(b, a - 1.5, a + 1.5)
    End Sub

    <Fact>
    Public Sub Lab_there_and_back()
        For r = 0 To 255 Step 51
            For g = 0 To 255 Step 51
                For b = 0 To 255 Step 51
                    Dim l = 0F, a = 0F, bb = 0F, x = 0F, y = 0F, z = 0F
                    LabColor.FromRgb(r, g, b, l, a, bb)
                    LabColor.ToRgb(l, a, bb, x, y, z)
                    Assert.InRange(x, r - 1.6F, r + 1.6F) : Assert.InRange(y, g - 1.6F, g + 1.6F) : Assert.InRange(z, b - 1.6F, b + 1.6F)
                Next
            Next
        Next
    End Sub

    <Fact>
    Public Sub Sepia_counts_as_one_colour_but_a_colour_photo_does_not()
        Dim s = Gradient(200, 200), c = Gradient(200, 200)
        For i = 0 To 39999
            Dim v = s.D(i * 3)
            s.D(i * 3) = CByte(v * 0.7) : s.D(i * 3 + 1) = CByte(v * 0.85)
            If (i Mod 200) < 100 Then c.D(i * 3) = 200 Else c.D(i * 3 + 2) = 220
        Next
        Assert.True(Gradient(50, 50).IsMono()) : Assert.True(s.IsMono()) : Assert.False(c.IsMono())
    End Sub

    <Fact>
    Public Sub Faded_prints_are_recognised()
        Dim faded As New Pic(100, 100), good As New Pic(100, 100), blue As New Pic(100, 100)
        For i = 0 To 9999
            Dim v = i Mod 100
            faded.D(i * 3) = CByte(90 + v) : faded.D(i * 3 + 1) = CByte(40 + v) : faded.D(i * 3 + 2) = CByte(110 + v)
            good.D(i * 3) = CByte(v) : good.D(i * 3 + 1) = CByte(10 + v) : good.D(i * 3 + 2) = CByte(5 + v * 2)
        Next
        Assert.True(faded.IsFaded()) : Assert.False(good.IsFaded()) : Assert.False(blue.IsFaded())
    End Sub

    <Fact>
    Public Sub Scan_borders_are_found()
        Dim p = Gradient(400, 300)
        For y = 0 To 299
            For x = 0 To 399
                Dim d = Math.Min(Math.Min(x, 399 - x), Math.Min(y, 299 - y))
                If d < 16 Then
                    For c = 0 To 2 : p.D((y * 400 + x) * 3 + c) = CByte(If(d < 8, 255, 3)) : Next
                Else
                    For c = 0 To 2 : p.D((y * 400 + x) * 3 + c) = CByte(60 + (x + y) Mod 120) : Next
                End If
            Next
        Next
        Dim r = p.InnerPart()
        Assert.InRange(r.X, 16, 22) : Assert.InRange(r.Y, 16, 22)
        Assert.InRange(r.X + r.W, 377, 384) : Assert.InRange(r.Y + r.H, 277, 284)
        Dim g = Gradient(400, 300)
        For i = 0 To g.D.Length - 1 : g.D(i) = CByte(40 + g.D(i) \ 2) : Next
        Assert.Equal((0, 0, 400, 300), g.InnerPart())
    End Sub

    <Fact>
    Public Sub Grow_and_feather()
        Dim m(99) As Byte
        m(55) = 255
        Assert.Equal(9, Planes.Grow(m, 10, 10, 1).Count(Function(v) v = 255))
        Dim f = Planes.Feather(m, 10, 10, 1)
        Assert.Equal(CByte(255), f(55)) : Assert.Equal(CByte(28), f(44)) : Assert.Equal(CByte(0), f(0))
        ' a picture smaller than the brush must not fail
        Planes.Feather(New Byte() {255, 0}, 2, 1, 5) : Planes.Grow(New Byte() {255, 0}, 2, 1, 5)
    End Sub

    <Fact>
    Public Sub Curves_stretch_a_faded_photo_and_leave_an_even_one()
        Dim p = Gradient(300, 300)
        For i = 0 To p.D.Length - 1 : p.D(i) = CByte(90 + p.D(i) \ 4) : Next
        Dim c = Work.Curves(p, 1)
        Assert.True(c(0)(92) < 20) : Assert.True(c(0)(150) > 235)
        Assert.Equal(CByte(140), Work.Curves(p, 0)(1)(140))
        Assert.Equal(CByte(77), Work.Curves(Plain(50, 50, 77), 1)(1)(77))
    End Sub
End Class

Public Class LogicTests
    <Fact>
    Public Sub Aligning_a_face_that_already_fits_changes_nothing()
        Dim m = FaceRestorer.Align({192.98138, 239.94708, 318.90277, 240.1936, 256.63416, 314.01935, 201.26117, 371.41043, 313.08905, 371.15118})
        Assert.Equal(1.0, m.A, 6) : Assert.Equal(0.0, m.B, 6) : Assert.Equal(0.0, m.C, 4) : Assert.Equal(0.0, m.D, 4)
    End Sub

    <Fact>
    Public Sub Aligning_undoes_turn_size_and_shift()
        Dim t = {192.98138, 239.94708, 318.90277, 240.1936, 256.63416, 314.01935, 201.26117, 371.41043, 313.08905, 371.15118}
        Dim p(9) As Double, an = 0.4, k = 0.3
        For i = 0 To 4
            p(i * 2) = k * (Math.Cos(an) * t(i * 2) - Math.Sin(an) * t(i * 2 + 1)) + 70
            p(i * 2 + 1) = k * (Math.Sin(an) * t(i * 2) + Math.Cos(an) * t(i * 2 + 1)) - 20
        Next
        Dim m = FaceRestorer.Align(p)
        For i = 0 To 4
            Assert.Equal(t(i * 2), m.A * p(i * 2) - m.B * p(i * 2 + 1) + m.C, 4)
            Assert.Equal(t(i * 2 + 1), m.B * p(i * 2) + m.A * p(i * 2 + 1) + m.D, 4)
        Next
    End Sub

    <Fact>
    Public Sub The_same_face_is_kept_once()
        Dim l = New List(Of Face) From {New Face With {.X = 0, .Y = 0, .W = 100, .H = 100, .Score = 0.8}, New Face With {.X = 5, .Y = 5, .W = 100, .H = 100, .Score = 0.9}, New Face With {.X = 300, .Y = 0, .W = 90, .H = 90, .Score = 0.75}}
        Dim r = FaceFinder.Best(l)
        Assert.Equal({0.9, 0.75}, r.Select(Function(f) f.Score))
    End Sub

    <Fact>
    Public Sub User_marks_win_over_the_automatic_ones()
        Dim found = New Byte(99) {}, user = New Byte(99) {}
        found(55) = 250 : user(55) = 2 : user(0) = 1
        Dim m = ScratchFinder.Mask(found, user, 10, 10, 0.5)
        Assert.Equal(CByte(0), m(55)) : Assert.Equal(CByte(255), m(0)) : Assert.Equal(CByte(255), m(54))
    End Sub

    <Fact>
    Public Sub Wide_marks_spare_the_mouth()
        Const N As Integer = 1000
        Dim found(N * N - 1) As Byte
        For y = 450 To 500 : For x = 0 To N - 1 : found(y * N + x) = 255 : Next : Next
        Dim f As New Face With {.Points = {400, 250, 600, 250, 500, 350, 425, 475, 575, 475}}
        Dim a = ScratchFinder.Mask(found, Nothing, N, N, 0.5, 1), b = ScratchFinder.Mask(found, Nothing, N, N, 0.5, 1, New List(Of Face) From {f})
        Assert.Equal(CByte(255), a(506 * N + 500)) : Assert.Equal(CByte(255), b(506 * N + 10))
        Assert.Equal(CByte(0), b(506 * N + 500)) : Assert.Equal(CByte(255), b(475 * N + 500))
        Assert.Equal(1.0, ScratchFinder.Severity(found)) : Assert.Equal(0.0, ScratchFinder.Severity(New Byte(99) {}))
    End Sub

    <Fact>
    Public Sub Recipe_values_are_limited()
        Dim r As New Recipe With {.Scale = 3, .Grain = 9, .ColorModel = "x", .Warmth = Double.NaN}
        r.Fix()
        Assert.Equal((1, 1.0, "vivid", 0.0), (r.Scale, r.Grain, r.ColorModel, r.Warmth))
    End Sub

    <Fact>
    Public Sub Every_need_is_a_known_file()
        For Each m In Recipe.ColorModels
            For Each gpu In {Nothing, New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30}, New GpuInfo With {.Name = "AMD Radeon", .VramBytes = 8L << 30}}
                For Each id In New Recipe With {.ColorModel = m}.Needs(gpu)
                    Dim a = Asset.ById(id)
                    Assert.Equal(64, a.Sha256.Length) : Assert.StartsWith("https://", a.Url)
                Next
            Next
        Next
    End Sub

    <Fact>
    Public Sub Painting_colours_only_similar_tones_and_can_be_erased()
        Dim p As New Pic(100, 100)
        For y = 0 To 99 : For x = 50 To 99 : For c = 0 To 2 : p.D((y * 100 + x) * 3 + c) = 200 : Next : Next : Next
        Dim w As New Work(p, New Recipe)
        Brush.Paint(w, 70, 50, 40, 60, 40, False, 0.15, Brush.GreyAt(p, 70, 50))
        Assert.True(w.PaintAmount(50 * 100 + 70) = 255)
        Assert.Equal(CByte(0), w.PaintAmount(50 * 100 + 40))
        Brush.Paint(w, 70, 50, 40, 0, 0, True, 1, 0)
        Assert.Equal(CByte(0), w.PaintAmount(50 * 100 + 70))
    End Sub

    <Fact>
    Public Sub Rendering_without_a_result_shows_the_photo()
        Dim p As New Pic(64, 48)
        For i = 0 To p.D.Length - 1 : p.D(i) = CByte((i * 7) Mod 256) : Next
        Dim w As New Work(p, New Recipe)
        Assert.Equal(p.D, w.Result().D)
        w.Rotate(1) : w.Rotate(3)
        Assert.Equal(p.D, w.Result().D)
    End Sub

    <Fact>
    Public Sub Versions_and_checksums()
        Assert.True(UpdateLogic.IsNewer(UpdateLogic.ParseVersion("1.10.0"), New Version(1, 9, 0, 0)))
        Assert.False(UpdateLogic.IsNewer(UpdateLogic.ParseVersion("v1.0.0"), New Version(1, 0, 0, 0)))
        Dim h = New String("a"c, 64)
        Assert.Equal(h, UpdateLogic.HashFromSums(h & "  PastTint-win-x64.zip" & vbCrLf, "PastTint-win-x64.zip"))
    End Sub
End Class

''' <summary>Real networks on a real photo. Only where the folder in PASTTINT_MODELS has the model files.</summary>
Public Class NetworkTests
    <Fact>
    Public Sub The_model_follows_the_memory_of_the_card()
        Assert.Equal("seed7b", SdEngine.ModelFor(15.9)) : Assert.Equal("seed7b", SdEngine.ModelFor(11.8))
        Assert.Equal("seed3b", SdEngine.ModelFor(8)) : Assert.Equal("", SdEngine.ModelFor(2)) : Assert.Equal("", SdEngine.ModelFor(0))
        Assert.DoesNotContain("seedvae", New Recipe().Needs(Nothing))
        Assert.Contains("sd-vulkan", New Recipe().Needs(New GpuInfo With {.Name = "AMD Radeon", .VramBytes = 8L << 30}))
        For Each c In {("NVIDIA GeForce RTX 5070 Ti", 581.57, "cuda13"), ("NVIDIA GeForce RTX 5070 Ti", 572.1, "cuda12"), ("NVIDIA GeForce RTX 4080", 581.57, "cuda12"), ("Quadro RTX 5000", 581.57, "cuda12")}
            Assert.Equal(c.Item3, LocalMindEngine.KindFor(c.Item1, c.Item2))
        Next
    End Sub

    <Fact>
    Public Sub Models_and_engine_of_LocalMind_are_used()
        Dim old = Paths.BaseDir, dir = Directory.CreateTempSubdirectory("pt-").FullName
        Try
            Paths.BaseDir = Path.Combine(dir, "PastTint")
            Dim mind = Path.Combine(dir, "LocalMind"), models = Path.Combine(dir, "elsewhere", "Images"), engine = Path.Combine(mind, "Engine", "sd", "cuda13")
            For Each d In {Path.Combine(mind, "Data"), models, engine} : Directory.CreateDirectory(d) : Next
            File.WriteAllText(Path.Combine(mind, "Data", "settings.json"), "{""ModelsFolder"": """ & Path.GetDirectoryName(models).Replace("\", "\\") & """}")
            Dim a = Asset.ById("seed7b"), file_ = Path.Combine(models, "another name.safetensors")
            ' LocalMind made this file longer and noted its first size
            File.WriteAllText(file_, "x") : File.WriteAllText(file_ & ".lmfix", a.Size.ToString())
            Dim exe = Path.Combine(engine, If(OperatingSystem.IsWindows(), "sd-cli.exe", "sd-cli"))
            File.WriteAllText(exe, "") : File.WriteAllText(Path.Combine(engine, "cudart64_13.dll"), "")
            File.WriteAllText(Path.Combine(engine, "version.txt"), "engines-cuda13/sd-master-1310-abcdef1-bin-win-cuda13-x64.zip")
            Assert.False(a.IsInstalled())
            LocalMindModels.Folder = mind
            Assert.True(a.IsInstalled()) : Assert.Equal(file_, a.Target())
            Dim e As New SdEngine(New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30})
            Assert.Equal("cuda13", e.Shared_.Flavor) : Assert.Empty(e.Assets())
            Assert.Null(New SdEngine(New GpuInfo With {.Name = "NVIDIA GeForce RTX 3060", .VramBytes = 12L << 30}).Shared_)
            e.Shared_.MarkFailed()
            Assert.Equal({"sd-cuda", "sd-cudart"}, New SdEngine(New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30}).Assets())
        Finally
            LocalMindModels.Folder = ""
            Paths.BaseDir = old
            Directory.Delete(dir, True)
        End Try
    End Sub

    <Fact>
    Public Sub Cracks_everywhere_are_not_repaired_with_wide_marks()
        ' a net of cracks: wide marks would cover nearly everything
        Dim net_(400 * 400 - 1) As Byte, folds(400 * 400 - 1) As Byte
        For y = 0 To 399
            For x = 0 To 399
                If x Mod 16 < 4 OrElse y Mod 16 < 4 Then net_(y * 400 + x) = 255
                If Math.Abs(x - y) < 6 OrElse Math.Abs(y - 200) < 5 Then folds(y * 400 + x) = 255
            Next
        Next
        Assert.True(ScratchFinder.IsCracked(net_, 400, 400))
        Assert.True(ScratchFinder.Severity(folds) = 1.0 AndAlso Not ScratchFinder.IsCracked(folds, 400, 400))
        Assert.False(ScratchFinder.IsCracked(New Byte(400 * 400 - 1) {}, 400, 400))
        Assert.Equal(1056, ScratchFinder.CrackSide(New Pic(370, 557), True)) : Assert.Equal(600, ScratchFinder.CrackSide(New Pic(300, 200), True))
        Assert.Equal(1536, ScratchFinder.CrackSide(New Pic(4000, 3000), True))
    End Sub

    <Fact>
    Public Sub The_median_leaves_out_thin_lines()
        Dim a(60 * 50 - 1) As Byte
        For i = 0 To a.Length - 1 : a(i) = CByte(If(i Mod 60 = 30, 250, If(i Mod 60 < 30, 80, 120))) : Next
        Dim m = Planes.Median(a, 60, 50, 5)
        For y = 0 To 49
            Assert.Equal(80, CInt(m(y * 60 + 10))) : Assert.Equal(120, CInt(m(y * 60 + 50))) : Assert.InRange(CInt(m(y * 60 + 30)), 80, 120)
        Next
    End Sub

    <Fact>
    Public Sub Png_files_come_back_the_same()
        Dim p = PictureTests.Gradient(37, 23), f = Path.GetTempFileName()
        For i = 0 To p.D.Length - 1 Step 7 : p.D(i) = CByte(i Mod 251) : Next
        Png.Save(p, f)
        Assert.Equal(p.D, Png.Load(f).D)
        File.Delete(f)
        Dim real = Environment.GetEnvironmentVariable("PASTTINT_PNG")          ' one written by the engine, and the same as ppm
        If Not String.IsNullOrEmpty(real) Then Assert.Equal(ReadPpm(real & ".ppm").D, Png.Load(real).D)
    End Sub

    <Fact>
    Public Sub A_curve_can_be_undone()
        Dim curve(255) As Byte
        For v = 0 To 255 : curve(v) = CByte(Math.Clamp((v - 40) * 255 \ 120, 0, 255)) : Next
        Dim back = SeedCleaner.Inverse(curve)
        For v = 41 To 159 : Assert.InRange(back(curve(v)), v - 0.6F, v + 0.6F) : Next
        For v = 1 To 255 : Assert.True(back(v) >= back(v - 1)) : Next
    End Sub

    <Fact>
    Public Sub Brightness_comes_back_and_what_changed_is_taken_from_the_true_picture()
        Dim t = PictureTests.Gradient(300, 200), y = PictureTests.Gradient(300, 200)
        For i = 0 To y.D.Length - 1 : y.D(i) = CByte(Math.Min(255, y.D(i) * 0.7 + 60)) : Next
        Dim m = SeedCleaner.MatchTones(t, y, True)
        For Each i In {30000, 90150, 150300} : Assert.InRange(CInt(m.D(i)), t.D(i) - 5, t.D(i) + 5) : Next
        ' a dark spot (a moustache) that is missing in the cleaned picture
        Dim real = PictureTests.Plain(300, 200, 180), clean = PictureTests.Plain(300, 200, 184)
        For yy = 90 To 109 : For xx = 100 To 139 : For c = 0 To 2 : real.D((yy * 300 + xx) * 3 + c) = 60 : Next : Next : Next
        SeedCleaner.KeepTrue(clean, real, 1, {New Face With {.X = 200, .Y = 40, .W = 40, .H = 50}}, 1)
        Assert.Equal(60, CInt(clean.D((100 * 300 + 120) * 3)))
        Assert.Equal(184, CInt(clean.D((20 * 300 + 20) * 3)))
        Assert.Equal(180, CInt(clean.D((65 * 300 + 220) * 3)))
    End Sub

    <Fact>
    Public Sub Whole_run()
        Dim folder = Environment.GetEnvironmentVariable("PASTTINT_MODELS")
        If String.IsNullOrEmpty(folder) Then Return
        Paths.BaseDir = folder
        If Environment.GetEnvironmentVariable("PASTTINT_SEED") = "1" Then SdEngine.Forced = "seed3b"
        Dim inp = Environment.GetEnvironmentVariable("PASTTINT_IN"), out = Environment.GetEnvironmentVariable("PASTTINT_OUT")
        For Each f In Directory.GetFiles(inp, "*.ppm").OrderBy(Function(x) x)
            Dim w As New Work(ReadPpm(f), New Recipe With {.Scale = CInt(If(Environment.GetEnvironmentVariable("PASTTINT_SCALE"), "1"))})
            Dim part = w.Source.InnerPart()
            w.Crop(part.X, part.Y, part.W, part.H)
            Dim clock = Stopwatch.StartNew(), last = "", log_ = New List(Of String)
            Using n As New Nets(-1) With {.Seed = If(Environment.GetEnvironmentVariable("PASTTINT_SEED") = "1", New SdEngine(Nothing), Nothing)}
                w.Run(n, Sub(r)
                             If r.Text <> last Then log_.Add($"{clock.Elapsed.TotalSeconds:0.0} {r.Text}") : last = r.Text
                         End Sub, CancellationToken.None)
            End Using
            log_.Add($"{clock.Elapsed.TotalSeconds:0.0} end; mono {w.Mono}, part {part}, faces {If(w.Faces, New List(Of Face)).Count} usable {If(w.Faces, New List(Of Face)).Where(AddressOf FaceRestorer.Usable).Count()}")
            Assert.False(w.NeedsRun())
            Dim t = Stopwatch.StartNew()
            Dim res = w.Result()
            log_.Add($"rendered {res.W} x {res.H} in {t.ElapsedMilliseconds} ms")
            WritePpm(res, Path.Combine(out, Path.GetFileName(f)))
            WritePpm(w.Source, Path.Combine(out, "src-" & Path.GetFileName(f)))
            WritePpm(w.Repaired, Path.Combine(out, "rep-" & Path.GetFileName(f)))
            File.WriteAllLines(Path.Combine(out, Path.GetFileName(f) & ".txt"), log_)
        Next
    End Sub

    Private Shared Function ReadPpm(f As String) As Pic
        Dim b = File.ReadAllBytes(f)
        Dim pos = 0, v As New List(Of Integer)
        While v.Count < 4
            Dim s = ""
            While b(pos) > 32 : s &= ChrW(b(pos)) : pos += 1 : End While
            pos += 1
            v.Add(If(s.StartsWith("P"), 6, Integer.Parse(s)))
        End While
        Dim p As New Pic(v(1), v(2))
        For i = 0 To v(1) * v(2) - 1 : For c = 0 To 2 : p.D(i * 3 + c) = b(pos + i * 3 + 2 - c) : Next : Next
        Return p
    End Function

    Private Shared Sub WritePpm(p As Pic, f As String)
        Using fs = File.Create(f)
            fs.Write(Text.Encoding.ASCII.GetBytes($"P6{vbLf}{p.W} {p.H}{vbLf}255{vbLf}"))
            Dim r(p.D.Length - 1) As Byte
            For i = 0 To p.W * p.H - 1 : For c = 0 To 2 : r(i * 3 + c) = p.D(i * 3 + 2 - c) : Next : Next
            fs.Write(r)
        End Using
    End Sub
End Class
