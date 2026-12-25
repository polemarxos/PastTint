Imports System.IO
Imports System.IO.Compression

''' <summary>Reads and writes the simple PNG files that are exchanged with the engine (8 bits, colour or grey, not interlaced).</summary>
Public Module Png
    Private ReadOnly Mark As Byte() = {137, 80, 78, 71, 13, 10, 26, 10}
    Private ReadOnly Table As UInteger() = Enumerable.Range(0, 256).Select(
        Function(n)
            Dim c = CUInt(n)
            For k = 0 To 7 : c = If((c And 1UI) <> 0, &HEDB88320UI Xor (c >> 1), c >> 1) : Next
            Return c
        End Function).ToArray()

    Private Function Crc(a As Byte(), b As Byte()) As UInteger
        Dim c = UInteger.MaxValue
        For Each v In a : c = Table(CInt((c Xor v) And 255UI)) Xor (c >> 8) : Next
        For Each v In b : c = Table(CInt((c Xor v) And 255UI)) Xor (c >> 8) : Next
        Return c Xor UInteger.MaxValue
    End Function

    Private Function Big(v As UInteger) As Byte()
        Return {CByte(v >> 24), CByte((v >> 16) And 255UI), CByte((v >> 8) And 255UI), CByte(v And 255UI)}
    End Function

    Private Sub Chunk(s As Stream, name As String, data As Byte())
        Dim id = Text.Encoding.ASCII.GetBytes(name)
        s.Write(Big(CUInt(data.Length))) : s.Write(id) : s.Write(data) : s.Write(Big(Crc(id, data)))
    End Sub

    Public Sub Save(p As Pic, file As String)
        Using raw As New MemoryStream
            Using z As New ZLibStream(raw, CompressionLevel.Fastest, True)
                Dim row(p.W * 3) As Byte          ' the first byte is the filter: none
                For y = 0 To p.H - 1
                    For x = 0 To p.W - 1
                        Dim i = (y * p.W + x) * 3, o = x * 3 + 1
                        row(o) = p.D(i + 2) : row(o + 1) = p.D(i + 1) : row(o + 2) = p.D(i)
                    Next
                    z.Write(row)
                Next
            End Using
            Using f = IO.File.Create(file)
                f.Write(Mark)
                Chunk(f, "IHDR", Big(CUInt(p.W)).Concat(Big(CUInt(p.H))).Concat(New Byte() {8, 2, 0, 0, 0}).ToArray())
                Chunk(f, "IDAT", raw.ToArray())
                Chunk(f, "IEND", {})
            End Using
        End Using
    End Sub

    Public Function Load(file As String) As Pic
        Dim b = IO.File.ReadAllBytes(file)
        If b.Length < 33 OrElse Not b.AsSpan(0, 8).SequenceEqual(Mark) Then Throw New InvalidDataException("Not a PNG file")
        Dim num = Function(i As Integer) (CInt(b(i)) << 24) Or (CInt(b(i + 1)) << 16) Or (CInt(b(i + 2)) << 8) Or b(i + 3)
        Dim w = num(16), h = num(20), kind = b(25)
        Dim n = If(kind = 2, 3, If(kind = 6, 4, If(kind = 0, 1, 0)))
        If b(24) <> 8 OrElse n = 0 OrElse b(28) <> 0 Then Throw New InvalidDataException("This kind of PNG file is not supported")
        Dim packed As New MemoryStream, pos = 8
        While pos + 12 <= b.Length
            Dim len = num(pos)
            If len < 0 OrElse pos + 12 + len > b.Length Then Throw New InvalidDataException("Damaged PNG file")
            If Text.Encoding.ASCII.GetString(b, pos + 4, 4) = "IDAT" Then packed.Write(b, pos + 8, len)
            pos += 12 + len
        End While
        packed.Position = 0
        Dim p As New Pic(w, h), stride = w * n
        Dim now(stride - 1) As Byte, up(stride - 1) As Byte
        Using z As New ZLibStream(packed, CompressionMode.Decompress)
            For y = 0 To h - 1
                Dim filter = z.ReadByte()
                z.ReadExactly(now)
                For i = 0 To stride - 1
                    Dim left = If(i >= n, CInt(now(i - n)), 0), above = CInt(up(i)), corner = If(i >= n, CInt(up(i - n)), 0)
                    Dim guess = 0
                    Select Case filter
                        Case 0
                        Case 1 : guess = left
                        Case 2 : guess = above
                        Case 3 : guess = (left + above) \ 2
                        Case 4
                            Dim a = Math.Abs(above - corner), c = Math.Abs(left - corner), d = Math.Abs(left + above - 2 * corner)
                            guess = If(a <= c AndAlso a <= d, left, If(c <= d, above, corner))
                        Case Else : Throw New InvalidDataException("Damaged PNG file")
                    End Select
                    now(i) = CByte((now(i) + guess) And 255)
                Next
                For x = 0 To w - 1
                    Dim o = (y * w + x) * 3, i = x * n
                    p.D(o + 2) = now(i) : p.D(o + 1) = now(i + If(n > 1, 1, 0)) : p.D(o) = now(i + If(n > 1, 2, 0))
                Next
                Dim t = up : up = now : now = t
            Next
        End Using
        Return p
    End Function
End Module
