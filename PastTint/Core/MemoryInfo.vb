Imports System.Runtime.InteropServices

''' <summary>Graphics memory and RAM in use. Uses the counters of Windows, which work for NVIDIA, AMD and Intel.</summary>
Public Module MemoryInfo
    <StructLayout(LayoutKind.Sequential)>
    Private Structure MemoryStatus
        Public Length As UInteger, Load As UInteger
        Public TotalPhys As ULong, FreePhys As ULong, TotalPage As ULong, FreePage As ULong, TotalVirtual As ULong, FreeVirtual As ULong, FreeExtended As ULong
    End Structure

    <DllImport("kernel32.dll")> Private Function GlobalMemoryStatusEx(ByRef m As MemoryStatus) As Boolean
    End Function
    <DllImport("pdh.dll", CharSet:=CharSet.Unicode)> Private Function PdhOpenQuery(source As String, user As IntPtr, ByRef query As IntPtr) As Integer
    End Function
    <DllImport("pdh.dll", CharSet:=CharSet.Unicode)> Private Function PdhAddEnglishCounter(query As IntPtr, path As String, user As IntPtr, ByRef counter As IntPtr) As Integer
    End Function
    <DllImport("pdh.dll")> Private Function PdhCollectQueryData(query As IntPtr) As Integer
    End Function
    <DllImport("pdh.dll", CharSet:=CharSet.Unicode)> Private Function PdhGetFormattedCounterArray(counter As IntPtr, format As UInteger, ByRef size As UInteger, ByRef count As UInteger, buffer As IntPtr) As Integer
    End Function

    Private ReadOnly _gate As New Object
    Private _query As IntPtr, _counter As IntPtr, _failed As Boolean

    ''' <summary>Only for the self-test: used and whole memory in bytes, on PCs without a card.</summary>
    Friend Property Pretend As MemoryUse

    ''' <summary>What the whole PC uses right now, not only PastTint.</summary>
    Public Function Now(gpu As GpuInfo) As MemoryUse
        If Pretend IsNot Nothing Then Return Pretend
        Dim r As New MemoryUse
        If Not OperatingSystem.IsWindows() Then Return r
        Dim m As New MemoryStatus With {.Length = CUInt(Marshal.SizeOf(Of MemoryStatus)())}
        If GlobalMemoryStatusEx(m) Then r.Ram = CLng(m.TotalPhys - m.FreePhys) : r.RamTotal = CLng(m.TotalPhys)
        If gpu IsNot Nothing AndAlso gpu.VramBytes > 0 Then
            Dim used = VramUsed(gpu.Luid)
            If used >= 0 Then r.Vram = Math.Min(used, gpu.VramBytes) : r.VramTotal = gpu.VramBytes
        End If
        Return r
    End Function

    Private Function VramUsed(luid As String) As Long
        If Not OperatingSystem.IsWindows() Then Return -1
        SyncLock _gate
            If _failed Then Return -1
            Dim buffer As IntPtr
            Try
                If _query = IntPtr.Zero AndAlso (PdhOpenQuery(Nothing, IntPtr.Zero, _query) <> 0 OrElse PdhAddEnglishCounter(_query, "\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, _counter) <> 0) Then
                    _failed = True
                    Return -1
                End If
                If PdhCollectQueryData(_query) <> 0 Then Return -1
                Const Large As UInteger = &H400
                Dim size, count As UInteger
                PdhGetFormattedCounterArray(_counter, Large, size, count, IntPtr.Zero)
                If size = 0 Then Return -1
                buffer = Marshal.AllocHGlobal(CInt(size))
                If PdhGetFormattedCounterArray(_counter, Large, size, count, buffer) <> 0 Then Return -1
                ' every entry: pointer to the name, status (4) + nothing (4), value (8)
                Dim entry = IntPtr.Size + 16, sum = 0L, found = False
                For i = 0 To CInt(count) - 1
                    Dim name = If(Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, i * entry)), "")
                    If Not name.StartsWith(luid, StringComparison.OrdinalIgnoreCase) Then Continue For
                    sum += Marshal.ReadInt64(buffer, i * entry + IntPtr.Size + 8)
                    found = True
                Next
                Return If(found, sum, -1)
            Catch ex As Exception When TypeOf ex Is DllNotFoundException OrElse TypeOf ex Is EntryPointNotFoundException
                _failed = True
                Return -1
            Finally
                If buffer <> IntPtr.Zero Then Marshal.FreeHGlobal(buffer)
            End Try
        End SyncLock
    End Function

    ''' <summary>The name of a card in the counters of Windows: "luid_0x00000000_0x0000D3F2".</summary>
    Public Function LuidName(high As Integer, low As UInteger) As String
        Return $"luid_0x{high:X8}_0x{low:X8}"
    End Function

    ''' <summary>"VRAM 12.3 / 16 GB (max 14.8)  ·  RAM 21.0 / 32 GB (max 27.5)". Totals of 0 are left out.</summary>
    Public Function Summary(use As MemoryUse, Optional peak As MemoryUse = Nothing) As String
        Const Gb As Double = 1L << 30
        Dim say = Function(name As String, used As Long, total As Long, most As Long) $"{name} {used / Gb:0.0} / {total / Gb:0} GB" & If(most > 0, $" (max {most / Gb:0.0})", "")
        Dim l As New List(Of String)
        If use.VramTotal > 0 Then l.Add(say("VRAM", use.Vram, use.VramTotal, If(peak Is Nothing, 0, peak.Vram)))
        If use.RamTotal > 0 Then l.Add(say("RAM", use.Ram, use.RamTotal, If(peak Is Nothing, 0, peak.Ram)))
        Return String.Join("  ·  ", l)
    End Function
End Module

''' <summary>Memory in use, in bytes; a total of 0 means that Windows doesn't say.</summary>
Public Class MemoryUse
    Public Property Vram As Long
    Public Property VramTotal As Long
    Public Property Ram As Long
    Public Property RamTotal As Long

    ''' <summary>Keeps the highest values.</summary>
    Public Sub Raise(u As MemoryUse)
        Vram = Math.Max(Vram, u.Vram) : VramTotal = Math.Max(VramTotal, u.VramTotal)
        Ram = Math.Max(Ram, u.Ram) : RamTotal = Math.Max(RamTotal, u.RamTotal)
    End Sub
End Class
