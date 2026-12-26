Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks

Public Class EngineException
    Inherits Exception
    Public Property Memory As Boolean
    Public Sub New(message As String)
        MyBase.New(message)
    End Sub
End Class

''' <summary>
''' Runs stable-diffusion.cpp (sd-cli.exe), the same engine as LocalMind: once per step, so the graphics memory is free again
''' as soon as a step is done.
''' </summary>
Public Class SdEngine
    Public ReadOnly Package As String
    Public ReadOnly VramGb As Double
    Private Shared _running As Process
    Private Shared ReadOnly Gate As New Object

    ''' <summary>LocalMind's engine, when this PC has one that fits.</summary>
    Public ReadOnly Shared_ As LocalMindEngine

    Public Sub New(gpu As GpuInfo)
        Package = PackageFor(gpu)
        If Package = "sd-cuda" Then Shared_ = LocalMindEngine.Find(gpu)
        VramGb = If(gpu Is Nothing, 0, gpu.VramGb)
    End Sub

    Public Shared Function PackageFor(gpu As GpuInfo) As String
        If gpu Is Nothing Then Return "sd-cpu"
        Return If(gpu.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase), "sd-cuda", "sd-vulkan")
    End Function

    ''' <summary>The files this engine consists of.</summary>
    Public Shared Function AssetsFor(package As String) As String()
        Return If(package = "sd-cuda", {"sd-cuda", "sd-cudart"}, {package})
    End Function

    ''' <summary>What has to be downloaded for the engine: nothing when LocalMind's or ZoomClear's is used.</summary>
    Public Function Assets() As String()
        Return If(Shared_ Is Nothing AndAlso OtherFolder() Is Nothing, AssetsFor(Package), {})
    End Function

    ''' <summary>ZoomClear's copy of the same engine, when PastTint has none of its own.</summary>
    Private Function OtherFolder() As String
        Dim ids = AssetsFor(Package)
        Return If(Asset.Missing(ids).Count = 0, Nothing, LocalMindModels.PackageFolder(ids))
    End Function

    Public ReadOnly Property OnGpu As Boolean
        Get
            Return Package <> "sd-cpu"
        End Get
    End Property

    ''' <summary>The SeedVR2 that suits the graphics card.</summary>
    Public ReadOnly Property Model As String
        Get
            ' cards report a little less than their name says: 12 GB is 11.7 to 12.0
            Return If(VramGb >= 11, "seed7b", "seed3b")
        End Get
    End Property

    ''' <summary>The model that redraws on this card: Qwen-Image Edit 2511, on smaller cards Qwen-Image 2.1; empty when it can't run either.</summary>
    Public ReadOnly Property DrawModel As String
        Get
            Return DrawModelFor(VramGb, Package = "sd-cuda", TooLarge OrElse Light)
        End Get
    End Property

    ''' <summary>Qwen-Image Edit 2511 ran out of memory: Qwen-Image 2.1 until PastTint is closed.</summary>
    Public Shared Property TooLarge As Boolean
    ''' <summary>From the settings: Qwen-Image 2.1 also on cards that can run Qwen-Image Edit 2511.</summary>
    Public Shared Property Light As Boolean

    ''' <summary>What this card gets when nothing is chosen.</summary>
    Public ReadOnly Property DefaultModel As String
        Get
            Return DrawModelFor(VramGb, Package = "sd-cuda")
        End Get
    End Property
    ''' <summary>Only for the self-test: a PC without a card uses this small model.</summary>
    Friend Shared Property Forced As String
    ''' <summary>Only for the self-test: (input, output, text) instead of the model.</summary>
    Friend Shared Property Pretend As Action(Of String, String, String)

    Public Shared Function DrawModelFor(vramGb As Double, nvidia As Boolean, Optional light As Boolean = False) As String
        If Forced IsNot Nothing Then Return Forced
        ' cards report a little less than their name says: 6 GB is 5.6 to 6.0, 8 GB 7.6 to 8.0, 12 GB 11.7 to 12.0
        If vramGb < 5.3 Then Return ""
        If nvidia AndAlso vramGb >= 11 AndAlso Not light Then Return "edit8"
        ' the 8-bit files are made for NVIDIA cards; other cards and very small ones get a smaller file of the same model
        Return If(nvidia AndAlso vramGb >= 7.3, "qwen8", "qwen4")
    End Function

    ''' <summary>From the settings: the Lightning LoRA draws in a few steps; without it the model takes its full number of steps.</summary>
    Public Shared Property Lightning As Boolean = True

    ''' <summary>Steps and guidance, as LocalMind uses them.</summary>
    Public Shared Function Pace(model As String, lightning As Boolean) As (Steps As Integer, Cfg As String)
        If lightning Then Return (If(IsEdit(model), 8, 4), "1")
        Return (20, If(IsEdit(model), "2.5", "6"))
    End Function

    ''' <summary>True for Qwen-Image Edit 2511, False for Qwen-Image 2.1.</summary>
    Public Shared Function IsEdit(model As String) As Boolean
        Return model.StartsWith("edit", StringComparison.Ordinal)
    End Function

    ''' <summary>Everything that is needed on this PC; nothing when it can't run a model.</summary>
    Public Shared Function Needs(gpu As GpuInfo, detail As Boolean) As String()
        Dim e As New SdEngine(gpu), m = e.DrawModel
        If m = "" Then Return {}
        Dim l = e.Assets().Concat(PartsOf(m, Lightning))
        Return If(detail, l.Concat({e.Model, "seedvae"}), l).ToArray()
    End Function

    ''' <summary>A model and the files that belong to it.</summary>
    Public Shared Function PartsOf(model As String, lightning As Boolean) As String()
        Return {model}.Concat({"lora", "vae", "llm", "vision"}.Where(Function(x) x <> "lora" OrElse lightning).Select(Function(x) If(IsEdit(model), "edit", "qwen") & x)).ToArray()
    End Function

    ''' <summary>The model for a choice in the settings.</summary>
    Public Function ModelFor(light As Boolean) As String
        Return DrawModelFor(VramGb, Package = "sd-cuda", light)
    End Function

    ''' <summary>The largest part of a photo that fits into the memory at once.</summary>
    Public ReadOnly Property PartSize As Integer
        Get
            Return If(VramGb >= 15, 1024, If(VramGb >= 11.5, 768, 512))
        End Get
    End Property

    Public Function Exe() As String
        If Shared_ IsNot Nothing AndAlso File.Exists(Shared_.Exe) Then Return Shared_.Exe
        Dim dir = If(OtherFolder(), Path.Combine(Paths.Tools, Asset.ById(Package).Folder))
        Dim hit = Directory.GetFiles(dir, If(OperatingSystem.IsWindows(), "sd-cli.exe", "sd-cli"), SearchOption.AllDirectories).FirstOrDefault()
        If hit Is Nothing Then Throw New FileNotFoundException(Lang.T("Λείπει η μηχανή AI.", "The AI engine is missing."))
        Return hit
    End Function

    ''' <summary>SeedVR2 cleans pictures that already have their final size. All parts of one photo share one loading of the model.</summary>
    Public Sub Restore(files As List(Of (Input As String, Output As String)), folder As String, progress As Action(Of Double), ct As CancellationToken)
        If Pretend IsNot Nothing Then
            For Each f In files : File.Copy(f.Input, f.Output) : Next
            Return
        End If
        Dim script = Path.Combine(folder, "seedvr2.dgl")
        IO.File.WriteAllText(script, SeedScript(files, Asset.ById(Model).Target(), Asset.ById("seedvae").Target(), OnGpu AndAlso VramGb < 15), New UTF8Encoding(False))
        Dim args As New List(Of String) From {"-M", "dgl", "--script", script, "-v"}
        If Package = "sd-cuda" Then args.AddRange({"--max-vram", "-0.75"})
        Run(args.ToArray(), files.Last().Output, progress, ct)
    End Sub

    ''' <summary>Draws a picture again with Qwen-Image Edit 2511 (8 steps) or Qwen-Image 2.1 (4 steps) and its Lightning LoRA, or 20 steps without it, with the settings LocalMind uses.</summary>
    Public Sub Redraw(input As String, output As String, w As Integer, h As Integer, text As String, seed As Integer, progress As Action(Of Double), ct As CancellationToken)
        If Pretend IsNot Nothing Then
            For i = 1 To 20
                ct.ThrowIfCancellationRequested()
                Thread.Sleep(60)
                progress?.Invoke(i / 20.0)
            Next
            Pretend.Invoke(input, output, text)
            Return
        End If
        Dim id = DrawModel, edit = IsEdit(id), kind = If(edit, "edit", "qwen")
        Dim lora = Asset.ById(kind & "lora").Target(), model_ = Asset.ById(id).Target()
        Dim speed = Pace(id, Lightning)
        Log.Write($"Drawing {w} x {h} in {speed.Steps} steps, cfg {speed.Cfg}: {model_}, " & If(Lightning, "LoRA " & Path.GetFileName(lora), "no LoRA"))
        Dim args As New List(Of String) From {
            "--diffusion-model", model_, "--vae", Asset.ById(kind & "vae").Target(),
            "--llm", Asset.ById(kind & "llm").Target(), "--llm_vision", Asset.ById(kind & "vision").Target(),
            "-p", text & If(Lightning, $"<lora:{Path.GetFileNameWithoutExtension(lora)}:1>", ""),
            "--cfg-scale", speed.Cfg, "--steps", speed.Steps.ToString(), "--sampling-method", "euler",
            "-W", w.ToString(), "-H", h.ToString(), "--seed", seed.ToString(), "-r", input}
        If Lightning Then args.AddRange({"--lora-model-dir", Path.GetDirectoryName(lora)})
        If edit Then args.AddRange({"--flow-shift", "3"})
        If Not OnGpu Then
            args.AddRange({"--params-backend", "disk"})
        ElseIf VramGb < 33 Then
            ' parts of the model wait in the memory of the PC until the card needs them
            args.Add("--offload-to-cpu")
            Dim all = New FileInfo(model_).Length + Asset.ById(kind & "llm").Size
            If all > GC.GetGCMemoryInfo().TotalAvailableMemoryBytes * 0.6 Then args.Add("--mmap")
            args.Add("--vae-tiling")
        End If
        If Package = "sd-cuda" Then args.AddRange({"--attn-type", "off,diffusion=flash", "--max-vram", "-0.75"})
        args.AddRange({"--conditioning-cache-size", "0", "-o", output, "-v"})
        Run(args.ToArray(), output, progress, ct)
    End Sub

    Friend Shared Function Quote(s As String) As String
        Return """" & s.Replace("\", "/").Replace("""", "\""") & """"
    End Function

    ''' <summary>After the SeedVR2 example of stable-diffusion.cpp, without enlarging and for several pictures.</summary>
    Public Shared Function SeedScript(files As List(Of (Input As String, Output As String)), dit As String, vae As String, waitInRam As Boolean) As String
        Dim sb As New StringBuilder
        Dim wait = If(waitInRam, ", params_backend = ""cpu""", "")
        sb.Append("# version: 0.0.0" & vbLf & vbLf)
        sb.Append("fn restore(path, target, dit, vae, embedding, rng) {
    frames = tensor::unsqueeze(image::load(path, channels = 3), axis = 3)
    shape = tensor::shape(frames)
    width = shape[1]
    height = shape[2]
    aligned_width = math::ceil_div(width, 16) * 16
    aligned_height = math::ceil_div(height, 16) * 16
    planar = tensor::permute(tensor::cast(frames, ""f32""), axes = [1, 2, 3, 0])
    pixels = tensor::div(planar, 255.0)
    padded = tensor::pad(pixels, [0, aligned_width - width, 0, aligned_height - height])
    ready = tensor::reshape(padded, [aligned_width, aligned_height, 1, 3, 1])
    encoded = vae_encode(vae, ready, rng = rng, posterior = ""mode"")
    condition_latent = vae_to_dit_latents(vae, encoded)
    encoded_shape = tensor::shape(encoded)
    mask = tensor::full([encoded_shape[0], encoded_shape[1], encoded_shape[2], 1, encoded_shape[4]], 1)
    condition = { crossattn = embedding, concat = tensor::concat([condition_latent, mask], axis = 3) }
    noise = tensor::randn_like(condition_latent, rng = rng)
    sigmas = tensor::vector([1.0, 0.0])
    latent = sample(noise, sigmas, predict = predictor(dit, condition), method = ""euler"", rng = rng)
    decoded = vae_decode(vae, dit_to_vae_latents(vae, latent), dtype = ""f32"")
    cropped = tensor::crop(decoded, axes = [0, 1, 2], start = [0, 0, 0], size = [width, height, 1])
    flat = tensor::reshape(cropped, [width, height, 1, 3])
    output = tensor::cast(tensor::mul(tensor::permute(flat, axes = [3, 0, 1, 2]), 255.0), ""u8"")
    return image::save(target, output[:, :, :, 0])
}

".Replace(vbCrLf, vbLf))
        sb.Append("fn main() {" & vbLf)
        sb.Append($"    dit = load_dit({Quote(dit)}{wait})" & vbLf & $"    vae = load_vae({Quote(vae)})" & vbLf)
        sb.Append("    rng = make_rng(""cuda"", seed = 42)" & vbLf & "    embedding = seedvr2::positive_embedding(dit)" & vbLf)
        For i = 0 To files.Count - 1
            sb.Append($"    saved{i} = restore({Quote(files(i).Input)}, {Quote(files(i).Output)}, dit, vae, embedding, rng)" & vbLf)
        Next
        sb.Append($"    return {{output_path = saved{files.Count - 1}}}" & vbLf & "}" & vbLf)
        Return sb.ToString()
    End Function

    ' ---------- running ----------

    Private Shared ReadOnly StepText As New Regex("(\d+)/(\d+)\s*-\s*[\d.]+\s*(?:s/it|it/s)")

    Public Shared Function ReadProgress(line As String) As Double
        Dim m = StepText.Match(If(line, ""))
        If Not m.Success Then Return -1
        Return Math.Clamp(Integer.Parse(m.Groups(1).Value) / CDbl(Math.Max(1, Integer.Parse(m.Groups(2).Value))), 0, 1)
    End Function

    Private Sub Run(args As String(), output As String, progress As Action(Of Double), ct As CancellationToken)
        ct.ThrowIfCancellationRequested()
        Dim exe_ = Exe()
        Dim si As New ProcessStartInfo(exe_) With {.UseShellExecute = False, .CreateNoWindow = True, .RedirectStandardOutput = True, .RedirectStandardError = True,
            .StandardOutputEncoding = Encoding.UTF8, .StandardErrorEncoding = Encoding.UTF8, .WorkingDirectory = Path.GetDirectoryName(exe_)}
        For Each a In args : si.ArgumentList.Add(a) : Next
        Dim lines As New Queue(Of String)
        Dim clock = Stopwatch.StartNew()
        Dim take = Sub(s As Object, e As DataReceivedEventArgs)
                       If e.Data Is Nothing Then Return
                       SyncLock lines
                           lines.Enqueue(e.Data)
                           If lines.Count > 160 Then lines.Dequeue()
                       End SyncLock
                       Dim f = ReadProgress(e.Data)
                       If f >= 0 Then progress?.Invoke(f)
                   End Sub
        Dim code As Integer
        Using p As New Process With {.StartInfo = si}
            AddHandler p.OutputDataReceived, New DataReceivedEventHandler(Sub(s, e) take(s, e))
            AddHandler p.ErrorDataReceived, New DataReceivedEventHandler(Sub(s, e) take(s, e))
            p.Start()
            SyncLock Gate : _running = p : End SyncLock
            Try
                p.BeginOutputReadLine()
                p.BeginErrorReadLine()
                Using ct.Register(Sub() Kill(p))
                    p.WaitForExit()
                End Using
                code = p.ExitCode
            Finally
                SyncLock Gate : _running = Nothing : End SyncLock
            End Try
        End Using
        ct.ThrowIfCancellationRequested()
        Dim all As String
        SyncLock lines : all = String.Join(vbLf, lines) : End SyncLock
        If code = 0 AndAlso File.Exists(output) Then
            Log.Write($"{If(Shared_ Is Nothing, Package, "LocalMind " & Shared_.Flavor)} {args(0)} {args(1)}: {clock.Elapsed.TotalSeconds:0.0} s")
            Return
        End If
        Log.Write($"{Package} failed with code {code}: {String.Join(" ", args)}{vbLf}{all}")
        Dim mem = Regex.IsMatch(all, "out of memory|failed to allocate|ErrorOutOfDeviceMemory|cudaMalloc failed", RegexOptions.IgnoreCase)
        If mem Then Throw New EngineException(Lang.T("Δεν έφτασε η μνήμη της κάρτας γραφικών.", "The graphics card ran out of memory.")) With {.Memory = True}
        If Shared_ IsNot Nothing Then
            Shared_.MarkFailed()
            Throw New EngineException(Lang.T("Η μηχανή AI του LocalMind δεν τα κατάφερε με αυτή τη δουλειά.", "LocalMind's AI engine could not do this job."))
        End If
        Dim why = all.Split(vbLf).Where(Function(l) l.Contains("[E]") OrElse l.Contains("ERROR", StringComparison.OrdinalIgnoreCase)).LastOrDefault()
        Throw New EngineException(Lang.T("Η μηχανή AI σταμάτησε με σφάλμα.", "The AI engine stopped with an error.") & If(why Is Nothing, "", vbCrLf & why.Trim()))
    End Sub

    Private Shared Sub Kill(p As Process)
        Try
            If Not p.HasExited Then p.Kill(True)
        Catch
        End Try
    End Sub

    ''' <summary>Called when the app closes: the engine must not go on alone.</summary>
    Public Shared Sub StopAll()
        SyncLock Gate
            If _running IsNot Nothing Then Kill(_running)
        End SyncLock
    End Sub
End Class
