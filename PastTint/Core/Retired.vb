Imports System.IO

''' <summary>Files that earlier versions downloaded and this version no longer uses. Only PastTint's own tools folder, only by exact name.</summary>
Public Module Retired
    Private ReadOnly Models As String() = {"scratch.onnx", "lama.onnx", "yunet.onnx", "gfpgan.onnx", "realesr_general_x4v3.onnx", "realesrgan_x4plus.onnx",
        "ddcolor_vivid.onnx", "ddcolor_soft.onnx", "ddcolor_artistic.onnx", "ddcolor_light.onnx", "qwen-image-edit-2511-Q4_K_M.gguf"}
    Private ReadOnly Runtime As String() = {"onnxruntime.dll", "onnxruntime_providers_shared.dll", "DirectML.dll", "onnxruntime.ok", "directml.ok"}
    ''' <summary>Downloads that were never finished: "id-checksum.part".</summary>
    Private ReadOnly Ids As String() = {"scratch", "lama", "yunet", "gfpgan", "x4fast", "x4plus", "vivid", "soft", "artistic", "light", "onnxruntime", "directml"}

    Public Function Find() As List(Of FileInfo)
        Dim l As New List(Of FileInfo)
        Try
            Dim m = Path.Combine(Paths.Tools, "models"), r = Path.Combine(Paths.Tools, "onnxruntime")
            l.AddRange(Models.Select(Function(n) New FileInfo(Path.Combine(m, n))))
            l.AddRange(Runtime.Select(Function(n) New FileInfo(Path.Combine(r, n))))
            For Each d In {m, r}.Where(Function(x) Directory.Exists(x))
                l.AddRange(Directory.GetFiles(d, "*.part").Where(Function(f) Ids.Any(Function(i) Path.GetFileName(f) Like i & "-????????.part")).Select(Function(f) New FileInfo(f)))
            Next
            Return l.Where(Function(f) f.Exists).OrderByDescending(Function(f) f.Length).ToList()
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            Log.Write("Could not look for old files", ex)
            Return New List(Of FileInfo)
        End Try
    End Function

    ''' <summary>Deletes exactly these files. Returns the ones that could not be deleted.</summary>
    Public Function Delete(files As IEnumerable(Of FileInfo)) As List(Of FileInfo)
        Dim left As New List(Of FileInfo)
        For Each f In files
            Try
                File.Delete(f.FullName)
                Log.Write("Deleted old file " & f.FullName)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                left.Add(f)
                Log.Write("Could not delete " & f.FullName, ex)
            End Try
        Next
        Try
            Dim r = Path.Combine(Paths.Tools, "onnxruntime")
            If Directory.Exists(r) AndAlso Not Directory.EnumerateFileSystemEntries(r).Any() Then Directory.Delete(r)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
        Return left
    End Function
End Module
