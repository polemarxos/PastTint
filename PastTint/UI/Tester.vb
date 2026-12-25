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
        Try
            If Not opts.Contains("nonet") Then
                Dim ids = Recipe.ColorModels.SelectMany(Function(m) New Recipe With {.ColorModel = m}.Needs(Nothing)).Distinct().ToArray()
                Task.Run(Function() Downloader.EnsureAsync(ids, Nothing, CancellationToken.None)).GetAwaiter().GetResult()
                Say(Asset.Missing(ids).Count = 0, "models downloaded")
            End If
        Catch ex As Exception
            Say(False, ex.ToString())
        End Try
        If Not opts.Contains("nonet") Then
            Try
                SeedWorks(photos)
            Catch ex As Exception
                Say(False, "SeedVR2: " & ex.ToString())
            Finally
                SdEngine.Forced = Nothing
                LocalMindModels.Folder = ""
            End Try
        End If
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
        Return If(_failed = 0, 0, 2)
    End Function

    ''' <summary>
    ''' SeedVR2 on the processor with a small part of a photo: with the app's own engine, and then with the CUDA 13 engine and the
    ''' models of a pretended LocalMind, as on a PC with an RTX 50 card.
    ''' </summary>
    Private Sub SeedWorks(photos As String)
        SdEngine.Forced = "seed3b"
        Dim ids = New Recipe().Needs(Nothing)
        Task.Run(Function() Downloader.EnsureAsync(ids, Nothing, CancellationToken.None)).GetAwaiter().GetResult()
        Say(ids.Contains("sd-cpu") AndAlso ids.Contains("seed3b") AndAlso Asset.Missing(ids).Count = 0, "SeedVR2 downloaded")
        Dim part = PhotoFiles.Load(Path.Combine(photos, "officers.jpg")).Crop(290, 170, 176, 208)
        Dim go = Sub(name As String, gpu As GpuInfo, scale As Integer)
                     Dim w As New Work(part, New Recipe With {.Scale = scale})
                     Dim note = "", clock = Stopwatch.StartNew()
                     Task.Run(Sub()
                                  Using n As New Nets(-1) With {.Seed = New SdEngine(gpu)}
                                      w.Run(n, Nothing, CancellationToken.None)
                                      note = n.Note
                                  End Using
                              End Sub).GetAwaiter().GetResult()
                     PhotoFiles.Save(w.Result(), Path.Combine(_out, "seed-" & name & ".png"), Path.Combine(photos, "officers.jpg"), scale)
                     Say(note = "" AndAlso w.Base.W = part.W * scale AndAlso Not w.NeedsRun(), $"SeedVR2, {name}: {w.Base.W} x {w.Base.H} in {clock.Elapsed.TotalSeconds:0} s {note}")
                 End Sub
        go("own", Nothing, 1)
        ' a photo must also come out when the engine can't work
        Dim broken As New SdEngine(New GpuInfo With {.Name = "AMD test", .VramBytes = 8L << 30})
        Using n As New Nets(-1) With {.Seed = broken}
            Dim w As New Work(part, New Recipe With {.Faces = False, .Colorize = False})
            w.Run(n, Nothing, CancellationToken.None)
            Say(n.Note <> "" AndAlso w.HasResult AndAlso w.NeedsRun(), "without an engine the small network takes over: " & n.Note)
        End Using
        Dim mind = Path.Combine(_out, "LocalMind")
        If Not Directory.Exists(mind) Then Return
        ' the models move to LocalMind: they must be found there and not be downloaded again
        Dim store = Path.Combine(mind, "Models", "Images")
        Directory.CreateDirectory(store)
        For Each id In {"seed3b", "seedvae"} : File.Move(Asset.ById(id).Target(), Path.Combine(store, "other-name-" & id & ".safetensors")) : Next
        LocalMindModels.Folder = mind
        Dim card As New GpuInfo With {.Name = "NVIDIA GeForce RTX 5070 Ti", .VramBytes = 16L << 30}
        Dim e As New SdEngine(card)
        Say(e.Shared_ IsNot Nothing AndAlso e.Shared_.Flavor = "cuda13", "CUDA 13 engine of LocalMind found: " & e.Shared_?.Tag)
        Say(Asset.Missing(New Recipe().Needs(card)).Count = 0, "nothing to download when LocalMind has it")
        go("localmind", card, 2)
        SdEngine.Forced = Nothing
        Say(SdEngine.ModelFor(15.9) = "seed7b" AndAlso New Recipe().Needs(card).Contains("seed7b"), "16 GB: SeedVR2 7B")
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

    Private Sub Windows(tag As String, photos As String(), full As Boolean)
        Dim settings As New AppSettings With {.WindowW = Dip(1360), .WindowH = Dip(840)}
        Using f As New MainForm(settings)
            f.Show()
            Shot(f, tag & "-0-empty")
            f.AddFiles(photos)
            Say(f.Photos.Count = photos.Length, $"{f.Photos.Count} photos opened")
            Wait(3000)
            Shot(f, tag & "-1-original")
            For i = 0 To If(full, f.Photos.Count - 1, 0)
                f.TestSelect(i)
                f.TestCropBorders()
                Dim w = f.Photos(i).Work
                Dim failure As Exception = Nothing
                Dim clock = Stopwatch.StartNew()
                Dim run_ = f.TestRun(Nothing, Sub(ex) failure = ex)
                If i = 0 Then
                    Wait(5000)
                    Shot(f, tag & "-2-working")
                End If
                Dim ended = Finish(run_, 1500)
                Say(ended AndAlso run_.Result AndAlso w.HasResult AndAlso Not w.NeedsRun(), $"restored {f.Photos(i).Name} {w.Source.W} x {w.Source.H} in {clock.Elapsed.TotalSeconds:0} s, {If(w.Faces?.Count, 0)} faces" & If(failure Is Nothing, "", failure.ToString()))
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
            f.TestTool(Tool.Repair)
            Shot(f, tag & "-5-repair")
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
            For Each d In {(DirectCast(New SettingsDialog(settings), Form), "8-settings"), (New BatchDialog(12, "C:\Photos", settings), "9-batch")}
                Using d.Item1
                    d.Item1.Show(f)
                    Shot(d.Item1, tag & "-" & d.Item2)
                End Using
            Next
        End Using
    End Sub
End Module
