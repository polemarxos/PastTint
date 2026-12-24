Imports System.IO
Imports System.Threading
Imports Microsoft.ML.OnnxRuntime
Imports Microsoft.ML.OnnxRuntime.Tensors

''' <summary>Runs the networks. Only one is kept in memory; if the graphics card fails, the processor takes over.</summary>
Public Class Nets
    Implements IDisposable

    Private ReadOnly _gpu As Integer
    Private _session As InferenceSession
    Private _id As String
    Private _onGpu As Boolean
    ''' <summary>Networks that did not work on the graphics card in this run of the program.</summary>
    Private Shared ReadOnly Failed As New HashSet(Of String)

    ''' <param name="gpuIndex">DirectML number of the graphics card, or -1 for the processor.</param>
    Public Sub New(gpuIndex As Integer)
        _gpu = gpuIndex
        Engines.UseOnnx()
    End Sub

    Public ReadOnly Property OnGpu As Boolean
        Get
            Return _gpu >= 0
        End Get
    End Property

    Private Sub Open(id As String, gpu As Boolean)
        If _id = id AndAlso _onGpu = gpu Then Return
        Close()
        Dim file = Asset.ById(id).Target()
        If Not IO.File.Exists(file) Then Throw New FileNotFoundException(Lang.T("Λείπει ένα αρχείο μοντέλου: ", "A model file is missing: ") & file)
        Using so As New SessionOptions
            ' the arena never gives memory back, and these models take turns
            so.EnableCpuMemArena = False
            so.EnableMemoryPattern = False
            so.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
            so.LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR
            If gpu Then
                so.AppendExecutionProvider_DML(_gpu)
            Else
                so.IntraOpNumThreads = Math.Max(1, If(Environment.ProcessorCount > 4, Environment.ProcessorCount - 1, Environment.ProcessorCount))
            End If
            _session = New InferenceSession(file, so)
        End Using
        _id = id
        _onGpu = gpu
    End Sub

    Private Sub Close()
        _session?.Dispose()
        _session = Nothing
        _id = Nothing
    End Sub

    ''' <summary>Returns all outputs by name.</summary>
    Public Function Run(id As String, ParamArray inputs As DenseTensor(Of Single)()) As Dictionary(Of String, Single())
        Dim gpu = OnGpu
        SyncLock Failed
            If Failed.Contains(id) Then gpu = False
        End SyncLock
        If gpu Then
            Try
                Dim r = RunOn(id, True, inputs)
                If r.Values.All(Function(v) Sane(v)) Then Return r
                Log.Write(id & " gave unusable numbers on the graphics card, using the processor")
            Catch ex As Exception When TypeOf ex Is OnnxRuntimeException OrElse TypeOf ex Is EntryPointNotFoundException OrElse TypeOf ex Is Runtime.InteropServices.SEHException
                Log.Write(id & " did not run on the graphics card, using the processor", ex)
            End Try
            SyncLock Failed
                Failed.Add(id)
            End SyncLock
        End If
        Return RunOn(id, False, inputs)
    End Function

    Private Shared Function Sane(v As Single()) As Boolean
        For i = 0 To v.Length - 1 Step Math.Max(1, v.Length \ 997)
            If Not Single.IsFinite(v(i)) Then Return False
        Next
        Return True
    End Function

    Private Function RunOn(id As String, gpu As Boolean, inputs As DenseTensor(Of Single)()) As Dictionary(Of String, Single())
        Open(id, gpu)
        Dim names = _session.InputNames
        Dim feed = inputs.Select(Function(t, i) NamedOnnxValue.CreateFromTensor(names(i), t)).ToList()
        Using res = _session.Run(feed)
            Dim d As New Dictionary(Of String, Single())
            For Each r In res
                Dim t = r.AsTensor(Of Single)()
                Dim dense = TryCast(t, DenseTensor(Of Single))
                d(r.Name) = If(dense IsNot Nothing, dense.Buffer.ToArray(), t.ToArray())
            Next
            Return d
        End Using
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        Close()
    End Sub
End Class

Public Class StepReport
    Public Property Text As String
    ''' <summary>0 to 1 inside this step.</summary>
    Public Property Fraction As Double
End Class
