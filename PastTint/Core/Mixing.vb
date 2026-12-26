Imports System.Threading.Tasks

''' <summary>Lays a redrawn picture exactly over the photo.</summary>
Public Module Mixing
    ''' <summary>
    ''' Gives b the large-scale colours of a: redrawn pictures often come out a little warmer or darker. Only slow changes over the
    ''' whole picture: where a single place differs much, something moved there, and following it would leave coloured fog around it.
    ''' </summary>
    Public Function MatchColors(a As Pic, b As Pic) As Pic
        Const Most As Single = 10, Reach As Integer = 3
        Dim sw = Math.Max(2, Math.Min(24, a.W \ 24)), sh = Math.Max(2, Math.Min(24, a.H \ 24))
        Dim la = a.Resize(sw, sh), lb = b.Resize(sw, sh)
        Dim soft(sw * sh * 3 - 1) As Single
        For c = 0 To 2
            Dim ch = c, diff = Enumerable.Range(0, sw * sh).Select(Function(q) CSng(la.D(q * 3 + ch)) - lb.D(q * 3 + ch)).ToArray()
            Dim middle = diff.OrderBy(Function(v) v).ElementAt(diff.Length \ 2)
            For q = 0 To diff.Length - 1 : diff(q) = Math.Clamp(diff(q), middle - Most, middle + Most) : Next
            For y = 0 To sh - 1
                For x = 0 To sw - 1
                    Dim s = 0.0F, n = 0.0F
                    For j = Math.Max(0, y - Reach) To Math.Min(sh - 1, y + Reach)
                        For i = Math.Max(0, x - Reach) To Math.Min(sw - 1, x + Reach)
                            Dim k = 1.0F / (1 + (i - x) * (i - x) + (j - y) * (j - y))
                            s += diff(j * sw + i) * k : n += k
                        Next
                    Next
                    soft((y * sw + x) * 3 + c) = s / n
                Next
            Next
        Next
        Dim r As New Pic(b.W, b.H)
        Parallel.For(0, b.H, Sub(y)
                                 Dim v = Math.Clamp((y + 0.5) * sh / b.H - 0.5, 0, sh - 1), y0 = Math.Min(sh - 2, CInt(Math.Floor(v))), tv = CSng(v - y0)
                                 For x = 0 To b.W - 1
                                     Dim u = Math.Clamp((x + 0.5) * sw / b.W - 0.5, 0, sw - 1), x0 = Math.Min(sw - 2, CInt(Math.Floor(u))), tu = CSng(u - x0)
                                     Dim i = (y * b.W + x) * 3, q = (y0 * sw + x0) * 3
                                     For c = 0 To 2
                                         Dim d = (soft(q + c) * (1 - tu) + soft(q + 3 + c) * tu) * (1 - tv) + (soft(q + sw * 3 + c) * (1 - tu) + soft(q + sw * 3 + 3 + c) * tu) * tv
                                         r.D(i + c) = Pic.ToByte(b.D(i + c) + d)
                                     Next
                                 Next
                             End Sub)
        Return r
    End Function

    Public Structure Place
        Public Dx As Double, Dy As Double, Zoom As Double, Likeness As Double
        ''' <summary>The likeness without moving anything.</summary>
        Public Still As Double
    End Structure

    Private Function Grey(p As Pic, w As Integer, h As Integer) As Single()
        Dim s = p.Resize(w, h), g(w * h - 1) As Single
        For i = 0 To g.Length - 1 : g(i) = Pic.Luma(s.D(i * 3), s.D(i * 3 + 1), s.D(i * 3 + 2)) : Next
        Return g
    End Function

    ''' <summary>
    ''' Redrawing can shift or zoom the picture a little. Finds how: a point (x, y) of a, measured from the centre in widths of
    ''' the picture, lies at (x·Zoom + Dx, y·Zoom + Dy) in b. Likeness is 1 for the same picture and about 0 for an unrelated one.
    ''' </summary>
    Public Function Locate(a As Pic, b As Pic) As Place
        Dim k = 64.0 / Math.Max(a.W, a.H)
        Dim w = Math.Max(8, CInt(a.W * k)), h = Math.Max(8, CInt(a.H * k))
        Dim ga = Grey(a, w, h), gb = Grey(b, w, h)
        Dim still = Compare(ga, gb, w, h, 0, 0, 1)
        Dim starts As New List(Of Place) From {New Place With {.Zoom = 1, .Likeness = still}}
        ' first the whole range in large steps, so that a small likeness nearby does not hide the right place further away
        For iz = -4 To 4 : For ix = -7 To 7 : For iy = -3 To 3
            Dim p As New Place With {.Dx = ix * w / 40.0, .Dy = iy * h / 40.0, .Zoom = 1 + iz * 0.03}
            p.Likeness = Compare(ga, gb, w, h, p.Dx, p.Dy, p.Zoom) - Effort(p, w, h)
            starts.Add(p)
        Next : Next : Next
        Dim best = starts(0)
        For Each first In starts.Skip(1).OrderByDescending(Function(p) p.Likeness).Take(6).Prepend(starts(0)).ToList()
            Dim here = first, stepS = 2.0, stepZ = 0.02
            While stepS >= 0.12
                Dim better = False
                For Each m In {(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)}
                    Dim p As New Place With {.Dx = here.Dx + m.Item1 * stepS, .Dy = here.Dy + m.Item2 * stepS, .Zoom = here.Zoom + m.Item3 * stepZ}
                    If Math.Abs(p.Dx) > w * 0.2 OrElse Math.Abs(p.Dy) > h * 0.12 OrElse Math.Abs(p.Zoom - 1) > 0.14 Then Continue For
                    p.Likeness = Compare(ga, gb, w, h, p.Dx, p.Dy, p.Zoom) - Effort(p, w, h)
                    If p.Likeness > here.Likeness + 0.00001 Then here = p : better = True
                Next
                If Not better Then stepS /= 2 : stepZ /= 2
            End While
            If here.Likeness > best.Likeness + 0.00001 Then best = here
        Next
        best.Likeness += Effort(best, w, h)
        best.Dx /= w : best.Dy /= w : best.Still = still
        Return best
    End Function

    ''' <summary>Of two places that look alike, the nearer one is right.</summary>
    Private Function Effort(p As Place, w As Integer, h As Integer) As Double
        Return 0.05 * (Math.Abs(p.Dx) / w + Math.Abs(p.Dy) / h + Math.Abs(p.Zoom - 1))
    End Function

    Private Function Compare(a As Single(), b As Single(), w As Integer, h As Integer, dx As Double, dy As Double, z As Double) As Double
        Dim n = 0.0, sa = 0.0, sb = 0.0, saa = 0.0, sbb = 0.0, sab = 0.0
        Dim cx = (w - 1) / 2.0, cy = (h - 1) / 2.0
        For y = 2 To h - 3
            For x = 2 To w - 3
                Dim u = (x - cx) * z + cx + dx, v = (y - cy) * z + cy + dy
                If u < 0 OrElse v < 0 OrElse u > w - 1.001 OrElse v > h - 1.001 Then Continue For
                Dim ui = CInt(Math.Floor(u)), vi = CInt(Math.Floor(v)), tu = u - ui, tv = v - vi, q = vi * w + ui
                Dim bv = (b(q) * (1 - tu) + b(q + 1) * tu) * (1 - tv) + (b(q + w) * (1 - tu) + b(q + w + 1) * tu) * tv
                Dim av = CDbl(a(y * w + x))
                n += 1 : sa += av : sb += bv : saa += av * av : sbb += bv * bv : sab += av * bv
            Next
        Next
        ' a corner that happens to look alike says nothing
        If n < 16 OrElse n < 0.55 * (w - 4) * (h - 4) Then Return -1
        Dim va = saa / n - sa / n * (sa / n), vb = sbb / n - sb / n * (sb / n)
        ' flat areas (a clear sky) have nothing to compare: they count as alike when both are flat
        If va < 2 AndAlso vb < 2 Then Return 1
        Return (sab / n - sa / n * (sb / n)) / Math.Sqrt(Math.Max(va, 0.5) * Math.Max(vb, 0.5))
    End Function

    ''' <summary>b moved back so that it lies exactly on a. Where b has nothing to show, a is used.</summary>
    Public Function MoveBack(b As Pic, p As Place, Optional a As Pic = Nothing) As Pic
        If Math.Abs(p.Dx) < 0.0005 AndAlso Math.Abs(p.Dy) < 0.0005 AndAlso Math.Abs(p.Zoom - 1) < 0.0005 Then Return b
        Dim r As New Pic(b.W, b.H), cx = (b.W - 1) / 2.0, cy = (b.H - 1) / 2.0
        Parallel.For(0, b.H, Sub(y)
                                 Dim v0 = 0.0F, v1 = 0.0F, v2 = 0.0F
                                 For x = 0 To b.W - 1
                                     Dim u = (x - cx) * p.Zoom + cx + p.Dx * b.W, v = (y - cy) * p.Zoom + cy + p.Dy * b.W
                                     b.Sample(u, v, v0, v1, v2)
                                     Dim i = (y * b.W + x) * 3
                                     If a IsNot Nothing Then
                                         ' a soft change over the last pixels before the edge
                                         Dim k = CSng(Math.Clamp(Math.Min(Math.Min(u, b.W - 1 - u), Math.Min(v, b.H - 1 - v)) / 12, 0, 1))
                                         If (p.Dx * b.W < -1 AndAlso u < 12) OrElse (p.Dx * b.W > 1 AndAlso u > b.W - 13) OrElse (p.Dy * b.W < -1 AndAlso v < 12) OrElse (p.Dy * b.W > 1 AndAlso v > b.H - 13) OrElse k = 0 Then
                                             v0 = a.D(i) + (v0 - a.D(i)) * k : v1 = a.D(i + 1) + (v1 - a.D(i + 1)) * k : v2 = a.D(i + 2) + (v2 - a.D(i + 2)) * k
                                         End If
                                     End If
                                     r.D(i) = Pic.ToByte(v0) : r.D(i + 1) = Pic.ToByte(v1) : r.D(i + 2) = Pic.ToByte(v2)
                                 Next
                             End Sub)
        Return r
    End Function
End Module
