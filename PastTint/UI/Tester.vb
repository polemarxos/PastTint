Imports System.Drawing
Imports System.IO
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

''' <summary>
''' PastTint.exe --selftest [folder for results] [folder with photos] [nonet]: downloads the models, restores every photo like a
''' user would, paints, crops, saves, and takes pictures of every window. Used by the automatic build.
''' </summary>
Public Module Tester
    Private _out As String
    Private _failed As Integer

    Private Sub Say(ok As Boolean, text As String)
        If Not ok Then _failed += 1
        File.AppendAllText(Path.Combine(_out, "selftest.txt"), If(ok, "ok    ", "FAIL  ") & text & Environment.NewLine)
    End Sub

    Public Function Run(outDir As String, photos As String, opts As String()) As Integer
        _out = Path.GetFullPath(outDir)
        Directory.CreateDirectory(_out)
        Say(True, "graphics cards: " & String.Join(", ", Gpu.List().Select(Function(g) $"{g.Index} {g.Name} {g.VramGb:0.0} GB")))
        If opts.Contains("real") Then
            Try
                RealRun(photos, opts)
            Catch ex As Exception
                Say(False, ex.ToString())
            End Try
            Return If(_failed = 0, 0, 2)
        End If
        ' the real model needs a graphics card or hours: here the windows are tested, with a simple picture change in its place
        SdEngine.Pretend = Sub(input, output, text)
                               Dim p = Png.Load(input).Clone()
                               For i = 0 To p.D.Length - 1 Step 3
                                   Dim v = CInt(p.D(i + 1))
                                   p.D(i) = Pic.ToByte(v * 1.5F) : p.D(i + 1) = Pic.ToByte(v * 1.7F) : p.D(i + 2) = Pic.ToByte(v * 1.9F)
                               Next
                               Png.Save(p, output)
                           End Sub
        For Each look In {(True, True), (False, False)}
            Theme.Dark = look.Item1
            Lang.Greek = look.Item2
            Dim tag = If(look.Item1, "dark-el", "light-en")
            Try
                Windows(tag, Directory.GetFiles(photos).Where(Function(f) f.EndsWith(".jpg")).OrderBy(Function(f) f).ToArray(), look.Item1)
            Catch ex As Exception
                Say(False, "windows " & tag & ": " & ex.ToString())
            End Try
        Next
        Try
            If Directory.Exists(Path.Combine(photos, "shots")) Then Shots(Path.Combine(photos, "shots"))
        Catch ex As Exception
            Say(False, "screenshots: " & ex.ToString())
        End Try
        Return If(_failed = 0, 0, 2)
    End Function

    ''' <summary>
    ''' The real models on the processor, at a small size: Qwen-Image 2.1 or Edit 2511 with the app's own engine, then SeedVR2 with the
    ''' CUDA 13 engine and the files of a pretended LocalMind, as on a PC with an RTX 50 card. Takes about two hours.
    ''' The PASTTINT_ variables try other ways, and then it only draws.
    ''' </summary>
    Private Sub RealRun(photos As String, opts As String())
        SdEngine.Forced = If(Environment.GetEnvironmentVariable("PASTTINT_MODEL"), "qwen4")
        Redrawer.TestPixels = 544 * 544
        Dim get_ = Sub(ids As String())
                       Task.Run(Function() Downloader.EnsureAsync(ids, Nothing, CancellationToken.None)).GetAwaiter().GetResult()
                       Say(Asset.Missing(ids).Count = 0, "downloaded: " & String.Join(", ", ids))
                   End Sub
        Dim other = Environment.GetEnvironmentVariable("PASTTINT_WORDS"), grey = Environment.GetEnvironmentVariable("PASTTINT_NEUTRAL")
        Dim compare = other <> "" OrElse grey <> ""
        If other <> "" Then Prompt.TryWords = other
        If grey <> "" Then Prompt.TryNeutral = grey = "1"
        Dim room = Environment.GetEnvironmentVariable("PASTTINT_MARGIN")
        If room <> "" Then Redrawer.TryMargin = room = "1"
        SdEngine.Lightning = Environment.GetEnvironmentVariable("PASTTINT_LORA") <> "0"
        Dim side = Environment.GetEnvironmentVariable("PASTTINT_SIDE")
        If side <> "" Then Redrawer.TestPixels = CDbl(side) * CDbl(side)
        get_(SdEngine.Needs(Nothing, Not compare))
        Dim w As Work = Nothing
        For Each part_ In {(File:="officers", X:=60, Y:=150, Size:=640), (File:="street", X:=0, Y:=0, Size:=0)}
            Dim whole = PhotoFiles.Load(Path.Combine(photos, part_.File & ".jpg"))
            If part_.Size > 0 Then whole = whole.Crop(part_.X, part_.Y, part_.Size, part_.Size)
            ' already the size of the drawing: nothing to enlarge
            Dim small = Redrawer.DrawSize(whole.W, whole.H)
            Dim one As New Work(whole.Resize(small.W, small.H), New Recipe)
            one.Recipe.Scale = 1
            Dim clock = Stopwatch.StartNew()
            Task.Run(Sub() one.Run(New SdEngine(Nothing), Nothing, CancellationToken.None)).GetAwaiter().GetResult()
            Png.Save(one.Source, Path.Combine(_out, $"real-{part_.File}-source.png"))
            Png.Save(one.Drawn, Path.Combine(_out, $"real-{part_.File}-drawn.png"))
            Say(one.HasResult AndAlso Not one.NeedsRun(), $"{part_.File} drawn {one.Drawn.W} x {one.Drawn.H} in {clock.Elapsed.TotalMinutes:0} min")
            If w Is Nothing Then w = one
            If (Not compare OrElse Not SdEngine.Lightning) AndAlso w IsNot Nothing Then Exit For
        Next
        If compare Then Return
        Dim mind = Path.Combine(_out, "LocalMind")
        If Not Directory.Exists(mind) Then Return
        ' SeedVR2 3B lies in LocalMind: it must be found there and not be downloaded again
        Dim store = Path.Combine(mind, "Models", "Images")
        Directory.CreateDirectory(store)
        For Each id In {"seed3b", "seedvae"} : File.Move(Asset.ById(id).Target(), Path.Combine(store, "other-name-" & id & ".safetensors")) : Next
        LocalMindModels.Folder = mind
        Dim e As New SdEngine(New GpuInfo With {.Name = "NVIDIA GeForce RTX 5050", .VramBytes = 8L << 30})
        Say(e.Shared_ IsNot Nothing AndAlso e.Shared_.Flavor = "cuda13", "CUDA 13 engine of LocalMind found: " & e.Shared_?.Tag)
        Say(Asset.Missing({"seed3b", "seedvae"}).Count = 0, "nothing to download when LocalMind has it")
        Dim part = w.Drawn.Crop(96, 0, 192, 192), big As Pic = Nothing
        Task.Run(Sub() big = Redrawer.Enlarge(e, part, 384, 384, Nothing, CancellationToken.None)).GetAwaiter().GetResult()
        Png.Save(big, Path.Combine(_out, "real-enlarged.png"))
        Say(big.W = 384, "enlarged with SeedVR2")
    End Sub

    Private Sub Wait(ms As Integer)
        Dim t = Stopwatch.StartNew()
        While t.ElapsedMilliseconds < ms
            Application.DoEvents()
            Thread.Sleep(10)
        End While
    End Sub

    Private Sub Shot(f As Form, name As String)
        Wait(500)
        Using b As New Bitmap(f.Width, f.Height)
            f.DrawToBitmap(b, New Rectangle(Point.Empty, b.Size))
            b.Save(Path.Combine(_out, name & ".png"))
        End Using
        CheckLayout(f, f, name)
    End Sub

    ''' <summary>Finds controls that stick out of their parent, overlap, or have text that does not fit.</summary>
    Private Sub CheckLayout(root As Form, c As Control, name As String)
        Dim shown = c.Controls.Cast(Of Control).Where(Function(k) k.Visible AndAlso k.Width > 0).ToList()
        For Each k In shown
            Dim id = $"{name}: {k.GetType().Name} '{k.Text}'"
            If k.Left < -1 OrElse k.Top < -1 OrElse k.Right > c.ClientSize.Width + 1 OrElse (k.Bottom > c.ClientSize.Height + 1 AndAlso Not (TypeOf c Is Panel AndAlso DirectCast(c, Panel).AutoScroll)) Then Say(False, id & $" sticks out {k.Bounds} of {c.ClientSize}")
            If TypeOf k Is Btn AndAlso k.Text <> "" AndAlso Not TypeOf k Is Choice Then
                Dim b = DirectCast(k, Btn)
                If TextWidth(b.Text, b.Font) + If(b.IconName Is Nothing, 0, Dip(b.IconSize + 8)) > b.Width - Dip(8) Then Say(False, id & " text is cut")
            End If
            If TypeOf k Is Label AndAlso k.Text <> "" AndAlso Not DirectCast(k, Label).AutoEllipsis Then
                Dim need = TextRenderer.MeasureText(k.Text, k.Font, New Size(k.Width, 9999), TextFormatFlags.WordBreak)
                If need.Height > k.Height + Dip(4) Then Say(False, id & $" needs {need.Height} px, has {k.Height}")
            End If
            CheckLayout(root, k, name)
        Next
        For i = 0 To shown.Count - 1
            For j = i + 1 To shown.Count - 1
                If shown(i).Bounds.IntersectsWith(shown(j).Bounds) Then Say(False, $"{name}: {shown(i).GetType().Name} '{shown(i).Text}' overlaps {shown(j).GetType().Name} '{shown(j).Text}'")
            Next
        Next
    End Sub

    Private Function Finish(t As Task, seconds As Integer) As Boolean
        Dim clock = Stopwatch.StartNew()
        While Not t.IsCompleted AndAlso clock.Elapsed.TotalSeconds < seconds : Wait(50) : End While
        Return t.IsCompleted
    End Function

    ''' <summary>The pictures for the README and the website: the window with a result that Qwen-Image 2.1 really drew (it needs hours here).</summary>
    Private Sub Shots(folder As String)
        SdEngine.Pretend = Sub(input, output, text)
                               Dim p = Png.Load(input)
                               Png.Save(Png.Load(Path.Combine(folder, "result.png")).Resize(p.W, p.H), output)
                           End Sub
        Redrawer.TryMargin = False
        Prompt.TryNeutral = False
        MemoryInfo.Pretend = Nothing
        Theme.Dark = True
        Lang.Greek = False
        Dim settings As New AppSettings With {.WindowW = Dip(1360), .WindowH = Dip(840)}
        Using f As New MainForm(settings)
            f.Show()
            f.AddFiles({Path.Combine(folder, "officers.png")})
            Wait(2000)
            Dim run_ = f.TestRun(Nothing, Sub(ex) Say(False, ex.ToString()))
            Say(Finish(run_, 300) AndAlso run_.Result, "screenshots: restored")
            f.TestForgetTime()
            Dim p = f.Photos(0), src = p.Work.Source
            Shot(f, "shot-1-before-after")
            f.TestTool(Tool.Original)
            p.History.Begin(p.Work, True, False)
            Brush.Original(p.Work, src.W * 0.31, src.H * 0.62, src.W * 0.06, False)
            p.History.Commit(p.Work)
            f.TestCanvas.Redraw()
            f.TestCanvas.TestHover(New Point(f.TestCanvas.Width \ 2, f.TestCanvas.Height \ 2))
            Shot(f, "shot-2-original")
            f.TestUndo(True)
            f.TestTool(Tool.Paint)
            p.History.Begin(p.Work, False, True)
            For x = 0 To 20 : Brush.Paint(p.Work, src.W * (0.5 + 0.004 * x), src.H * (0.62 + 0.007 * x), src.W * 0.05, 20, -45, False, 1, 0) : Next
            p.History.Commit(p.Work)
            f.TestCanvas.Redraw()
            Shot(f, "shot-3-paint")
            f.TestTool(Tool.Move)
            Using d As New SettingsDialog(settings, New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30})
                d.Show(f)
                Shot(d, "shot-4-settings")
            End Using
        End Using
    End Sub

    Private Sub Windows(tag As String, photos As String(), full As Boolean)
        Dim settings As New AppSettings With {.WindowW = Dip(1360), .WindowH = Dip(840)}
        Using f As New MainForm(settings)
            f.Show()
            MemoryInfo.Pretend = Nothing
            Shot(f, tag & "-0-empty")
            f.AddFiles(photos)
            Say(f.Photos.Count = photos.Length, $"{f.Photos.Count} photos opened")
            Wait(3000)
            Say(f.TestMemory.Contains("RAM "), "memory: " & f.TestMemory)
            ' GitHub's PCs have no card: values for the pictures
            MemoryInfo.Pretend = New MemoryUse With {.Vram = 15247000000, .VramTotal = 16700000000, .Ram = 28450000000, .RamTotal = 34000000000}
            Shot(f, tag & "-1-original")
            For i = 0 To If(full, f.Photos.Count - 1, 0)
                f.TestSelect(i)
                f.TestCropBorders()
                Dim w = f.Photos(i).Work
                Dim failure As Exception = Nothing
                Dim clock = Stopwatch.StartNew()
                Dim run_ = f.TestRun(Nothing, Sub(ex) failure = ex)
                If i = 0 Then
                    Wait(400)
                    Shot(f, tag & "-2-working")
                End If
                Dim ended = Finish(run_, 1500)
                Say(ended AndAlso run_.Result AndAlso w.HasResult AndAlso Not w.NeedsRun(), $"restored {f.Photos(i).Name} {w.Source.W} x {w.Source.H} in {clock.Elapsed.TotalSeconds:0} s" & If(failure Is Nothing, "", failure.ToString()))
                Wait(300)
                Shot(f, tag & "-3-result-" & i)
                Dim draw = Stopwatch.StartNew()
                For n = 1 To 5 : f.TestCanvas.Redraw() : f.TestCanvas.Update() : Next
                Say(True, $"one drawing takes {draw.ElapsedMilliseconds / 5:0} ms")
            Next
            f.TestSelect(0)
            Dim p = f.Photos(0), src = p.Work.Source
            ' paint: undo and redo must give the same picture back
            f.TestTool(Tool.Paint)
            Dim before = p.Work.Result()
            p.History.Begin(p.Work, False, True)
            For x = 0 To 20 : Brush.Paint(p.Work, src.W * (0.2 + 0.01 * x), src.H * 0.75, src.W * 0.05, 50, 30, False, 1, 0) : Next
            p.History.Commit(p.Work)
            f.TestCanvas.Redraw()
            Dim painted = p.Work.Result()
            f.TestCanvas.TestHover(New Point(f.TestCanvas.Width \ 2, f.TestCanvas.Height \ 2))
            Shot(f, tag & "-4-paint")
            f.TestUndo(True)
            Dim undone = p.Work.Result().D.AsSpan().SequenceEqual(before.D)
            f.TestUndo(False)
            Say(undone AndAlso Not painted.D.AsSpan().SequenceEqual(before.D) AndAlso p.Work.Result().D.AsSpan().SequenceEqual(painted.D), "paint, undo, redo")
            f.TestUndo(True)
            ' the original comes back where it is painted, and only there
            f.TestTool(Tool.Original)
            p.History.Begin(p.Work, True, False)
            Brush.Original(p.Work, src.W * 0.5, src.H * 0.3, src.W * 0.15, False)
            p.History.Commit(p.Work)
            f.TestCanvas.Redraw()
            Dim brought = p.Work.Result(), at_ = (CInt(src.H * 0.3) * p.Work.ResultScale * brought.W + CInt(src.W * 0.5) * p.Work.ResultScale) * 3
            f.TestCanvas.TestHover(New Point(f.TestCanvas.Width \ 2, f.TestCanvas.Height \ 3))
            Shot(f, tag & "-5-original")
            f.TestUndo(True)
            Say(brought.D(3000) = before.D(3000) AndAlso p.Work.Result().D.AsSpan().SequenceEqual(before.D) AndAlso Not brought.D.AsSpan().SequenceEqual(before.D), "original brush and undo")
            For Each ext In {"jpg", "png", "tif"}
                Dim target = Path.Combine(_out, tag & "-saved." & ext)
                Dim t = f.TestSave(target)
                Dim ok = Finish(t, 60) AndAlso t.IsCompletedSuccessfully
                If ok Then
                    Dim back = PhotoFiles.Load(target)
                    ok = back.W = p.Work.Base.W AndAlso back.H = p.Work.Base.H AndAlso (ext = "jpg" OrElse back.D.AsSpan().SequenceEqual(p.Work.Result().D))
                End If
                Say(ok, "saved and opened again as " & ext & If(t.Exception Is Nothing, "", t.Exception.ToString()))
            Next
            f.TestTool(Tool.Crop)
            Shot(f, tag & "-6-crop")
            f.TestTool(Tool.Paint)
            f.Size = f.MinimumSize
            Shot(f, tag & "-7-small")
            f.TestTool(Tool.Move)
            If full Then
                ' all photos, one of them twice as large
                f.Photos(1).Work.Recipe.Scale = 2
                Dim all_ = f.TestBatch(Path.Combine(_out, "batch"))
                Dim done_ = Finish(all_, 1500) AndAlso all_.IsCompletedSuccessfully
                Dim files = Directory.GetFiles(Path.Combine(_out, "batch"))
                Dim src2 = f.Photos(1).Work.Source
                Dim large = files.Select(Function(n) PhotoFiles.Load(n)).Any(Function(q) q.W = src2.W * 2 AndAlso q.H = src2.H * 2)
                Say(done_ AndAlso all_.Result = 2 AndAlso files.Length = 2 AndAlso large, $"all at once: {files.Length} files, enlarged {large}" & If(all_.Exception Is Nothing, "", all_.Exception.ToString()))
            End If
            ' files like the ones 1.2.1 left behind
            For Each o In {("models", "lama.onnx", 208044816L), ("models", "gfpgan.onnx", 340256686L), ("models", "ddcolor_vivid.onnx", 469652383L), ("models", "scratch.onnx", 75378775L), ("onnxruntime", "DirectML.dll", 18000000L)}
                Directory.CreateDirectory(Path.Combine(Paths.Tools, o.Item1))
                Using s = File.Create(Path.Combine(Paths.Tools, o.Item1, o.Item2)) : s.SetLength(o.Item3) : End Using
            Next
            Dim old = Retired.Find()
            ' a PC with a 16 GB card, and a ZoomClear that has some of the files
            Dim zoom = Path.Combine(_out, "ZoomClear", "tools", "models")
            Directory.CreateDirectory(zoom)
            For Each id In {"editllm", "editvision", "seed7b", "seedvae"}
                Dim a = Asset.ById(id)
                File.WriteAllText(Path.Combine(zoom, a.FileName), "x")
                File.WriteAllText(Path.Combine(zoom, a.FileName & ".lmfix"), a.Size.ToString())
            Next
            LocalMindModels.Folder = Path.Combine(_out, "ZoomClear")
            Dim card As New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30}
            Dim list = Sources.List(card, False, True)
            Say(list.Count = 9 AndAlso list.Where(Function(r) r.From = "ZoomClear").Count() = 4, $"files of the choice: {list.Count}, from ZoomClear {list.Where(Function(r) r.From = "ZoomClear").Count()}")
            For Each d In {(DirectCast(New SettingsDialog(settings, card), Form), "8-settings"), (New BatchDialog(12, "C:\Photos", settings), "9-batch"), (New OldFilesDialog(old), "10-old-files")}
                Using d.Item1
                    d.Item1.Show(f)
                    Shot(d.Item1, tag & "-" & d.Item2)
                End Using
            Next
            LocalMindModels.Folder = ""
            Directory.Delete(Path.Combine(_out, "ZoomClear"), True)
            Say(old.Count = 5 AndAlso Retired.Delete(old).Count = 0 AndAlso Retired.Find().Count = 0, "old files found and deleted")
        End Using
    End Sub
End Module
