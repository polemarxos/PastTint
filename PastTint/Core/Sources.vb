Imports System.IO

''' <summary>One file of a model: where it is used from, or how much has to be downloaded.</summary>
Public Class SourceRow
    Public Property Title As String
    ''' <summary>"LocalMind", "ZoomClear", "PastTint", "" for another folder. Nothing: it has to be downloaded.</summary>
    Public Property From As String
    ''' <summary>The file, or the folder it will be saved in.</summary>
    Public Property Place As String
    Public Property Size As Long

    Public ReadOnly Property Missing As Boolean
        Get
            Return From Is Nothing
        End Get
    End Property
End Class

Public Module Sources
    ''' <summary>Everything that a choice in the settings needs on this PC: engine, model and what belongs to it, SeedVR2 for large pictures.</summary>
    Public Function List(gpu As GpuInfo, light As Boolean, lightning As Boolean) As List(Of SourceRow)
        Dim e As New SdEngine(gpu), l As New List(Of SourceRow)
        Dim model = e.ModelFor(light)
        If model = "" Then Return l
        For Each id In SdEngine.PartsOf(model, lightning).Concat({e.Model, "seedvae"})
            Dim a = Asset.ById(id), there = a.IsInstalled(), file = a.Target()
            l.Add(New SourceRow With {.Title = a.Title, .Size = a.Size, .From = If(there, Owner(file), Nothing), .Place = If(there, file, Path.Combine(Paths.Tools, a.Folder))})
        Next
        Dim engine = e.Assets()
        If engine.Length = 0 OrElse Asset.Missing(engine).Count = 0 Then
            Dim exe = e.Exe()
            l.Add(New SourceRow With {.Title = "stable-diffusion.cpp" & If(e.Shared_ Is Nothing, "", " · " & e.Shared_.Title), .From = Owner(exe), .Place = exe})
        Else
            For Each a In Asset.Missing(engine)
                l.Add(New SourceRow With {.Title = a.Title, .Size = a.Size, .Place = Path.Combine(Paths.Tools, a.Folder)})
            Next
        End If
        Return l
    End Function

    ''' <summary>The app that a file belongs to.</summary>
    Public Function Owner(file As String) As String
        If file.StartsWith(Paths.Tools & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then Return "PastTint"
        ' the folder nearest to the file counts
        Dim dir = Path.GetDirectoryName(file)
        While dir IsNot Nothing
            Dim name = Path.GetFileName(dir)
            For Each n In {"LocalMind", "ZoomClear"}
                If name.Contains(n, StringComparison.OrdinalIgnoreCase) Then Return n
            Next
            dir = Path.GetDirectoryName(dir)
        End While
        Return ""
    End Function
End Module
