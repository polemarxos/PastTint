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
End Class

Public Class LogicTests
    <Fact>
    Public Sub Recipe_values_are_limited()
        Dim r As New Recipe With {.Scale = 3, .Saturation = 9, .Warmth = Double.NaN}
        r.Fix()
        Assert.Equal((1, 1.6, 0.0), (r.Scale, r.Saturation, r.Warmth))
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

Public Class NeutralTests
    <Fact>
    Public Sub Brown_photo_becomes_grey_from_black_to_white()
        Dim p As New Pic(100, 50)
        For i = 0 To 4999 : Dim v = 40 + (i Mod 100) : p.D(i * 3) = CByte(v \ 2) : p.D(i * 3 + 1) = CByte(v * 3 \ 4) : p.D(i * 3 + 2) = CByte(v) : Next
        Dim r = Redrawer.Neutral(p)
        Assert.True(Enumerable.Range(0, 5000).All(Function(i) r.D(i * 3) = r.D(i * 3 + 1) AndAlso r.D(i * 3) = r.D(i * 3 + 2)))
        Assert.True(r.D.Min() < 5 AndAlso r.D.Max() > 250)
    End Sub
End Class

Public Class MemoryTests
    <Fact>
    Public Sub Memory_line_and_highest_values()
        Const Gb As Long = 1L << 30
        Dim most As New MemoryUse
        most.Raise(New MemoryUse With {.Vram = 14 * Gb, .VramTotal = 16 * Gb, .Ram = 20 * Gb, .RamTotal = 32 * Gb})
        most.Raise(New MemoryUse With {.Vram = 3 * Gb, .VramTotal = 16 * Gb, .Ram = 27 * Gb, .RamTotal = 32 * Gb})
        Dim now_ As New MemoryUse With {.Vram = 3 * Gb, .VramTotal = 16 * Gb, .Ram = 21 * Gb, .RamTotal = 32 * Gb}
        Dim dot = Globalization.NumberFormatInfo.CurrentInfo.NumberDecimalSeparator
        Assert.Equal("VRAM 3.0 / 16 GB (max 14.0)  ·  RAM 21.0 / 32 GB (max 27.0)", MemoryInfo.Summary(now_, most).Replace(dot, "."))
        Assert.Equal("RAM 21.0 / 32 GB", MemoryInfo.Summary(New MemoryUse With {.Ram = 21 * Gb, .RamTotal = 32 * Gb}).Replace(dot, "."))
        Assert.Equal("", MemoryInfo.Summary(New MemoryUse))
        Assert.Equal("luid_0x00000000_0x0000D3F2", MemoryInfo.LuidName(0, &HD3F2UI))
    End Sub
End Class

Public Class EngineTests
    <Fact>
    Public Sub A_picture_moved_by_the_model_loses_only_the_margin()
        Dim photo = New Pic(640, 480)
        For y = 0 To 479 : For x = 0 To 639 : For c = 0 To 2
            photo.D((y * 640 + x) * 3 + c) = CByte(128 + 60 * Math.Sin(x / 23.0 + c) * Math.Cos(y / 17.0) + 50 * Math.Sin((x + 2 * y) / 41.0))
        Next : Next : Next
        Dim seen = (W:=0, H:=0)
        SdEngine.Pretend = Sub(i, o, text)
                               Dim p = Png.Load(i), r As New Pic(p.W, p.H)
                               seen = (p.W, p.H)
                               For y = 0 To p.H - 1 : For x = 0 To p.W - 1 : For c = 0 To 2
                                   r.D((y * p.W + x) * 3 + c) = p.D((y * p.W + Math.Min(p.W - 1, x + 40)) * 3 + c)
                               Next : Next : Next
                               Png.Save(r, o)
                           End Sub
        Redrawer.TestPixels = 640 * 480
        Try
            Dim d = Redrawer.Draw(New SdEngine(Nothing), photo, "", 1, False, False, Nothing, CancellationToken.None)
            Assert.Equal((640, 480), (d.W, d.H)) : Assert.Equal((768, 544), seen)
            Dim off = 0.0
            For y = 10 To 469 : For x = 0 To 39 : off += Math.Abs(CInt(d.D((y * 640 + x) * 3)) - photo.D((y * 640 + x) * 3)) : Next : Next
            Assert.InRange(off / (460 * 40), 0, 6)
            ' far away and larger
            Dim far As New Mixing.Place With {.Dx = 0.1, .Dy = -0.03, .Zoom = 1.06}
            Dim found = Mixing.Locate(photo, Mixing.MoveBack(photo, far))
            Assert.InRange(found.Zoom * far.Zoom, 0.985, 1.015) : Assert.InRange(found.Dx, -0.115, -0.08) : Assert.InRange(found.Dy, 0.015, 0.045)
        Finally
            SdEngine.Pretend = Nothing
            Redrawer.TestPixels = 0
        End Try
    End Sub


    Private Shared Function Card(name As String, gb As Double) As GpuInfo
        Return New GpuInfo With {.Name = name, .VramBytes = CLng(gb * (1L << 30))}
    End Function

    <Fact>
    Public Sub The_model_follows_the_card()
        For Each c In {(15.6, True, False, "edit8"), (11.8, True, False, "edit8"), (11.8, True, True, "qwen8"), (10.0, True, False, "qwen8"), (7.8, True, False, "qwen8"),
                       (15.9, False, False, "qwen4"), (5.8, True, False, "qwen4"), (4.0, True, False, "")}
            Assert.Equal(c.Item4, SdEngine.DrawModelFor(c.Item1, c.Item2, c.Item3))
        Next
        Assert.Equal({"edit8", "editlora", "editvae", "editllm", "editvision"}, SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), False).Where(Function(x) x.StartsWith("edit") OrElse x.StartsWith("qwen")).ToArray())
        Assert.Empty(SdEngine.Needs(Nothing, True))
        Assert.Equal((8, "1"), SdEngine.Pace("edit8", True)) : Assert.Equal((20, "2.5"), SdEngine.Pace("edit8", False))
        Assert.Equal((4, "1"), SdEngine.Pace("qwen8", True)) : Assert.Equal((20, "6"), SdEngine.Pace("qwen4", False))
        SdEngine.Light = True
        Try
            Assert.Contains("qwen8", SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), False))
            Assert.DoesNotContain("edit8", SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), False))
            Assert.Equal("edit8", New SdEngine(Card("NVIDIA GeForce RTX 5070 Ti", 15.6)).DefaultModel)
        Finally
            SdEngine.Light = False
        End Try
        SdEngine.Lightning = False
        Try
            Assert.DoesNotContain("editlora", SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), False))
        Finally
            SdEngine.Lightning = True
        End Try
        Assert.Equal({"qwen8", "qwenlora", "qwenvae", "qwenllm", "qwenvision"}, SdEngine.Needs(Card("NVIDIA GeForce RTX 5050", 7.8), False).Where(Function(x) x.StartsWith("qwen")).ToArray())
        Assert.Contains("sd-vulkan", SdEngine.Needs(Card("AMD Radeon", 16), False))
        Assert.Contains("seed7b", SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), True))
        Assert.DoesNotContain("seedvae", SdEngine.Needs(Card("NVIDIA GeForce RTX 5070 Ti", 15.6), False))
        For Each c In {("NVIDIA GeForce RTX 5070 Ti", 581.57, "cuda13"), ("NVIDIA GeForce RTX 5070 Ti", 572.1, "cuda12"), ("NVIDIA GeForce RTX 4080", 581.57, "cuda12"), ("Quadro RTX 5000", 581.57, "cuda12")}
            Assert.Equal(c.Item3, LocalMindEngine.KindFor(c.Item1, c.Item2))
        Next
    End Sub

    <Fact>
    Public Sub Every_file_has_an_address_and_a_checksum()
        For Each a In Asset.All
            Assert.Equal(64, a.Sha256.Length) : Assert.StartsWith("https://", a.Url) : Assert.True(a.Size > 0)
        Next
        For Each g In {Card("NVIDIA GeForce RTX 5070 Ti", 15.6), Card("AMD Radeon", 8), Card("NVIDIA GeForce RTX 3060", 12)}
            For Each id In SdEngine.Needs(g, True) : Assert.NotNull(Asset.ById(id)) : Next
        Next
    End Sub

    <Fact>
    Public Sub The_prompt_follows_the_colour_switch()
        Assert.Contains("realistic colors", Prompt.Words(True, True)) : Assert.Contains("black and white", Prompt.Words(False, False))
        Assert.Contains("Keep the colors", Prompt.Words(False, True)) : Assert.DoesNotContain("black and white", Prompt.Words(False, True))
        For Each s In {Prompt.Words(True, False), Prompt.Words(False, False)} : Assert.Contains("animal", s) : Assert.DoesNotContain("""", s) : Next
    End Sub

    <Fact>
    Public Sub Drawing_size_is_one_megapixel()
        For Each s In {(370, 557), (4000, 3000), (655, 1024), (16147, 2477)}
            Dim d = Redrawer.DrawSize(s.Item1, s.Item2)
            Assert.Equal((0, 0), (d.W Mod 32, d.H Mod 32)) : Assert.InRange(CDbl(d.W) * d.H, 700000.0, 1150000.0)
        Next
        Assert.False(Redrawer.NeedsDetail(832, 1248, 740, 1114)) : Assert.True(Redrawer.NeedsDetail(1184, 896, 4000, 3000))
    End Sub

    <Fact>
    Public Sub Parts_cover_everything()
        For Each n In {500, 1024, 1025, 3000}
            Dim p = Redrawer.Parts(n, 1024, 96)
            Assert.Equal(0, p(0)) : Assert.True(p.Last() + 1024 >= n)
            For i = 1 To p.Length - 1 : Assert.True(p(i - 1) + 1024 - p(i) >= 95) : Next
        Next
    End Sub

    <Fact>
    Public Sub A_shifted_picture_is_moved_back()
        Dim a As New Pic(320, 240), b As New Pic(320, 240)
        Dim v = Function(x As Integer, y As Integer) CByte(128 + 60 * Math.Sin(x / 23.0) * Math.Cos(y / 17.0) + 50 * Math.Sin((x + 2 * y) / 41.0))
        For y = 0 To 239 : For x = 0 To 319 : For c = 0 To 2
            a.D((y * 320 + x) * 3 + c) = v(x, y) : b.D((y * 320 + x) * 3 + c) = v(x - 8, y + 4)
        Next : Next : Next
        Dim place = Mixing.Locate(a, b), r = Mixing.MoveBack(b, place), o = (120 * 320 + 160) * 3
        Assert.InRange(place.Dx * 320, 7.0, 9.0) : Assert.InRange(place.Dy * 320, -5.0, -3.0)
        Assert.InRange(CInt(r.D(o)), a.D(o) - 6, a.D(o) + 6)
        ' the edge that the model left out comes from the photo, not from streaks
        Dim filled = Mixing.MoveBack(b, place, Redrawer.EdgeFill(a, r)), off = 0.0, streaks = 0.0
        For y = 20 To 219 : For x = 316 To 319
            Dim i = (y * 320 + x) * 3
            off += Math.Abs(CInt(filled.D(i)) - a.D(i)) : streaks += Math.Abs(CInt(r.D(i)) - a.D(i))
        Next : Next
        Dim edge = $"{off} {streaks}"
        Assert.True(off < streaks, edge)
    End Sub

    <Fact>
    Public Sub Whole_run_with_a_pretended_model()
        Dim asked = ""
        SdEngine.Pretend = Sub(i, o, text)
                               asked = text
                               Dim p = Png.Load(i)
                               For k = 0 To p.D.Length - 1 Step 3 : p.D(k + 2) = CByte(Math.Min(255, p.D(k + 2) + 40)) : Next
                               Png.Save(p, o)
                           End Sub
        Try
            Dim w As New Work(PictureTests.Gradient(370, 557), New Recipe), e As New SdEngine(Nothing)
            Assert.True(w.Small AndAlso w.Recipe.Scale = 2 AndAlso w.NeedsRun() AndAlso Not w.HasResult)
            w.Run(e, Nothing, CancellationToken.None)
            Assert.Equal((740, 1114, 2), (w.Base.W, w.Base.H, w.ResultScale))
            Assert.False(w.NeedsRun()) : Assert.Contains("color photo", asked)
            Dim plain = w.Result()
            ' the original comes back in one place: its brightness, not its tint
            Brush.Original(w, 185, 280, 40, False)
            Dim r = w.Result(), inside = (560 * 740 + 370) * 3, outside = (100 * 740 + 100) * 3
            Assert.Equal(plain.D(outside), r.D(outside)) : Assert.False(w.NeedsRun())
            Assert.InRange(CInt(r.D(inside)), plain.D(inside) - 8, plain.D(inside) + 8)
            Brush.Original(w, 185, 280, 60, True)
            Assert.Equal(plain.D, w.Result().D)
            ' another version, and another size without drawing again
            w.Seed += 1 : Assert.True(w.NeedsRun()) : w.Seed -= 1
            asked = "" : w.Recipe.Scale = 4 : w.Run(e, Nothing, CancellationToken.None)
            Assert.Equal((1480, ""), (w.Base.W, asked))
            w.Recipe.Colorize = False : w.Run(e, Nothing, CancellationToken.None) : Assert.Contains("black and white", asked)
        Finally
            SdEngine.Pretend = Nothing
        End Try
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
    Public Sub The_settings_know_where_each_file_comes_from()
        Dim before = Paths.BaseDir, dir = Directory.CreateTempSubdirectory("pt-").FullName
        Dim amd As New GpuInfo With {.Name = "AMD Radeon RX 7600", .VramBytes = 8L << 30}
        Try
            Paths.BaseDir = Path.Combine(dir, "PastTint")
            Dim own = Path.Combine(Paths.Tools, "models"), zoom = Path.Combine(dir, "ZoomClear", "tools", "models"), mind = Path.Combine(dir, "LocalMind", "Models")
            Dim put = Sub(folder As String, id As String)
                          Directory.CreateDirectory(folder)
                          File.WriteAllText(Path.Combine(folder, Asset.ById(id).FileName), "x") : File.WriteAllText(Path.Combine(folder, Asset.ById(id).FileName & ".lmfix"), Asset.ById(id).Size.ToString())
                      End Sub
            put(zoom, "qwenvae") : put(mind, "qwenllm")
            Directory.CreateDirectory(own)
            Using s = File.Create(Path.Combine(own, Asset.ById("qwenlora").FileName)) : s.SetLength(Asset.ById("qwenlora").Size) : End Using
            LocalMindModels.Search()
            Dim l = Sources.List(amd, False, True)
            Dim at_ = Function(id As String) l.Single(Function(r) r.Title = Asset.ById(id).Title)
            Assert.Equal("ZoomClear", at_("qwenvae").From) : Assert.Equal("LocalMind", at_("qwenllm").From) : Assert.Equal("PastTint", at_("qwenlora").From)
            Assert.True(at_("qwen4").Missing) : Assert.Equal(own, at_("qwen4").Place) : Assert.True(at_("sd-vulkan").Missing)
            Assert.Equal(Asset.Missing(SdEngine.Needs(amd, True)).Sum(Function(a) a.Size), l.Where(Function(r) r.Missing).Sum(Function(r) r.Size))
            Assert.DoesNotContain(Sources.List(amd, False, False), Function(r) r.Title = Asset.ById("qwenlora").Title)
            Assert.Empty(Sources.List(Nothing, False, True))
        Finally
            Directory.Delete(dir, True)
            LocalMindModels.Search()
            Paths.BaseDir = before
        End Try
    End Sub

    <Fact>
    Public Sub Only_old_files_are_deleted()
        Dim before = Paths.BaseDir, dir = Directory.CreateTempSubdirectory("pt-").FullName
        Try
            Paths.BaseDir = dir
            Dim models = Path.Combine(dir, "tools", "models"), runtime = Path.Combine(dir, "tools", "onnxruntime")
            For Each d In {models, runtime} : Directory.CreateDirectory(d) : Next
            Dim old = {Path.Combine(models, "lama.onnx"), Path.Combine(models, "ddcolor_vivid.onnx"), Path.Combine(models, "lama-0123abcd.part"), Path.Combine(runtime, "onnxruntime.dll"), Path.Combine(runtime, "directml.ok")}
            Dim keep = Asset.All.Where(Function(a) a.FileName IsNot Nothing).Select(Function(a) Path.Combine(models, a.FileName)).Concat({Path.Combine(models, "my own.onnx"), Path.Combine(models, "qwen8-0123abcd.part")}).ToArray()
            For Each f In old.Concat(keep) : File.WriteAllText(f, "x") : Next
            Assert.Equal(old.Order(), Retired.Find().Select(Function(f) f.FullName).Order())
            Assert.Empty(Retired.Delete(Retired.Find()))
            Assert.All(old, Sub(f) Assert.False(File.Exists(f))) : Assert.All(keep, Sub(f) Assert.True(File.Exists(f)))
            Assert.False(Directory.Exists(runtime)) : Assert.Empty(Retired.Find())
        Finally
            Paths.BaseDir = before
            Directory.Delete(dir, True)
        End Try
    End Sub

    <Fact>
    Public Sub Models_and_engine_of_ZoomClear_are_used()
        Dim old = Paths.BaseDir, dir = Directory.CreateTempSubdirectory("pt-").FullName
        Dim amd As New GpuInfo With {.Name = "AMD Radeon RX 7600", .VramBytes = 8L << 30}
        Try
            Paths.BaseDir = Path.Combine(dir, "PastTint")
            Dim zoom = Path.Combine(dir, "ZoomClear 1.2"), models = Path.Combine(zoom, "tools", "models"), engine = Path.Combine(zoom, "tools", "sd-vulkan")
            For Each d In {models, engine} : Directory.CreateDirectory(d) : Next
            Dim put = Sub(name As String, size As Long)
                          File.WriteAllText(Path.Combine(models, name), "x") : File.WriteAllText(Path.Combine(models, name & ".lmfix"), size.ToString())
                      End Sub
            For Each id In {"qwenvae", "qwenllm", "qwenvision", "qwenlora"} : put(Asset.ById(id).FileName, Asset.ById(id).Size) : Next
            ' another model of nearly the same size is not taken for the official one
            put("other_int8_convrot.safetensors", 7256784368)
            Dim exe = Path.Combine(engine, If(OperatingSystem.IsWindows(), "sd-cli.exe", "sd-cli"))
            File.WriteAllText(exe, "")
            Assert.Equal({"sd-vulkan", "qwen4", "qwenlora", "qwenvae", "qwenllm", "qwenvision"}, Asset.Missing(SdEngine.Needs(amd, False)).Select(Function(a) a.Id).ToArray())
            ' found by its name, next to PastTint
            LocalMindModels.Search()
            Assert.Equal({"sd-vulkan", "qwen4"}, Asset.Missing(SdEngine.Needs(amd, False)).Select(Function(a) a.Id).ToArray())
            Assert.False(Asset.ById("qwen8").IsInstalled())
            File.WriteAllText(Path.Combine(engine, "sd-vulkan.ok"), Asset.ById("sd-vulkan").Sha256)
            Assert.Equal({"qwen4"}, Asset.Missing(SdEngine.Needs(amd, False)).Select(Function(a) a.Id).ToArray())
            Assert.Equal(engine, LocalMindModels.PackageFolder({"sd-vulkan"}))
            ' an engine of another version is not used
            File.WriteAllText(Path.Combine(engine, "sd-vulkan.ok"), "other")
            Assert.Null(LocalMindModels.PackageFolder({"sd-vulkan"}))
        Finally
            Directory.Delete(dir, True)
            LocalMindModels.Search()
            Paths.BaseDir = old
        End Try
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
End Class
