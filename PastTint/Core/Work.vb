Imports System.Threading
Imports System.Threading.Tasks

''' <summary>A photo that is being restored: the original, what the user painted, and the results.</summary>
Public Class Work
    Public Property Source As Pic
    Public Property Recipe As Recipe
    Public Property Mono As Boolean
    ''' <summary>A colour print whose dyes have faded: its colours are of no use any more.</summary>
    Public Property Faded As Boolean
    ''' <summary>A small photo: the model draws more pixels than it has, so it is enlarged unless the user says otherwise.</summary>
    Public Property Small As Boolean

    ''' <summary>Where the user brought back the original, 0 to 255. Same size as Source.</summary>
    Public Property Marks As Byte()
    ''' <summary>Painted colours: how strongly, and the a and b of the colour.</summary>
    Public Property PaintAmount As Byte()
    Public Property PaintA As SByte()
    Public Property PaintB As SByte()

    ''' <summary>Another number gives another version of the picture.</summary>
    Public Property Seed As Integer = FirstSeed
    Private Const FirstSeed As Integer = 42

    ' results
    Public Property Drawn As Pic
    Public Property Base As Pic
    ''' <summary>From the brightness of the photo to that of the result.</summary>
    Private _tones As Byte()
    Private _drawKey, _baseKey As String
    Private _stamp As Integer = 1          ' changes with the source
    Private _scale As Integer = 1

    Public Sub New(source As Pic, recipe As Recipe)
        Me.Source = source
        Me.Recipe = recipe.Copy()
        Mono = source.IsMono()
        Faded = Not Mono AndAlso source.IsFaded()
        Small = Math.Max(source.W, source.H) <= 700
        If Small AndAlso Me.Recipe.Scale = 1 Then Me.Recipe.Scale = 2
        ' a photo that already has good colours keeps them
        If OwnColours Then Me.Recipe.Colorize = False
    End Sub

    Public ReadOnly Property OwnColours As Boolean
        Get
            Return Not Mono AndAlso Not Faded
        End Get
    End Property

    Public ReadOnly Property HasResult As Boolean
        Get
            Return Base IsNot Nothing
        End Get
    End Property

    Public ReadOnly Property ResultScale As Integer
        Get
            Return If(HasResult, _scale, 1)
        End Get
    End Property

    ''' <summary>True when "Restore" would change something that the sliders and brushes don't already show live.</summary>
    Public Function NeedsRun() As Boolean
        If Not HasResult Then Return True
        Dim k = Keys(Recipe)
        Return k.Draw <> _drawKey OrElse k.Base <> _baseKey
    End Function

    Private Function Keys(r As Recipe) As (Draw As String, Base As String)
        Dim a = _stamp & "|" & r.Colorize & "|" & Seed
        Return (a, a & "|" & r.Scale)
    End Function

    ''' <summary>True when the size that is set needs SeedVR2.</summary>
    Public Function NeedsDetail(r As Recipe) As Boolean
        Dim d = Redrawer.DrawSize(Source.W, Source.H)
        Return Redrawer.NeedsDetail(d.W, d.H, Source.W * r.Scale, Source.H * r.Scale)
    End Function

    ''' <summary>Runs the steps that are not up to date.</summary>
    Public Sub Run(engine As SdEngine, report As Action(Of StepReport), ct As CancellationToken)
        Dim r = Recipe.Copy(), k = Keys(r)
        Dim say = Sub(text As String, f As Double) report?.Invoke(New StepReport With {.Text = text, .Fraction = f})
        Dim drawn_ = Drawn, base_ = Base
        If k.Draw <> _drawKey OrElse drawn_ Is Nothing Then
            Dim t = Lang.T("Επανασχεδίαση με AI", "Redrawing with AI")
            say(t, 0)
            drawn_ = Redrawer.Draw(engine, Source, Prompt.Words(r.Colorize, OwnColours), Seed, OwnColours AndAlso Not r.Colorize, If(Prompt.TryNeutral, r.Colorize), Sub(f) say(t, f), ct)
            base_ = Nothing
        End If
        If k.Base <> _baseKey OrElse base_ Is Nothing Then
            Dim t = Lang.T("Μέγεθος και λεπτομέρεια", "Size and detail")
            say(t, 0)
            base_ = Redrawer.Enlarge(engine, drawn_, Source.W * r.Scale, Source.H * r.Scale, Sub(f) say(t, f), ct)
        End If
        Dim tones_ = Redrawer.Tones(Source, base_)
        ct.ThrowIfCancellationRequested()
        ' everything worked: show it
        SyncLock Me
            Drawn = drawn_ : Base = base_ : _tones = tones_ : _scale = r.Scale
            _drawKey = k.Draw : _baseKey = k.Base
        End SyncLock
        say("", 1)
    End Sub

    ''' <summary>Frees the results; they can be made again.</summary>
    Public Sub Drop()
        Drawn = Nothing : Base = Nothing : _drawKey = Nothing : _baseKey = Nothing
    End Sub

    Private Sub NewSource(p As Pic)
        Source = p
        _stamp += 1
        Drop()
    End Sub

    Public Sub Rotate(quarters As Integer)
        Dim w = Source.W, h = Source.H
        Marks = Planes.Rotate(Marks, w, h, quarters)
        PaintAmount = Planes.Rotate(PaintAmount, w, h, quarters) : PaintA = Planes.Rotate(PaintA, w, h, quarters) : PaintB = Planes.Rotate(PaintB, w, h, quarters)
        NewSource(Source.Rotate(quarters))
    End Sub

    Public Sub Crop(x As Integer, y As Integer, cw As Integer, ch As Integer)
        Dim w = Source.W
        Marks = Planes.Crop(Marks, w, x, y, cw, ch)
        PaintAmount = Planes.Crop(PaintAmount, w, x, y, cw, ch) : PaintA = Planes.Crop(PaintA, w, x, y, cw, ch) : PaintB = Planes.Crop(PaintB, w, x, y, cw, ch)
        NewSource(Source.Crop(x, y, cw, ch))
    End Sub

    ''' <summary>Puts back a source with its painted layers (undo of a turn or a crop).</summary>
    Public Sub PutBack(p As Pic, marks_ As Byte(), amount As Byte(), a As SByte(), b As SByte())
        Marks = marks_ : PaintAmount = amount : PaintA = a : PaintB = b
        NewSource(p)
    End Sub

    ' ---------- drawing ----------

    ''' <summary>
    ''' Fills dst (one Integer per pixel, 0xFFRRGGBB) with a part of the result. x0, y0 and the step are in pixels of the result
    ''' (or of the photo when there is no result yet). Columns left of split show the original.
    ''' </summary>
    Public Sub Render(dst As Integer(), w As Integer, h As Integer, x0 As Double, y0 As Double, stepSize As Double, split As Integer)
        Dim sc As Double, original As Boolean, r = Recipe.Copy()
        Dim src As Pic, whole = Source, bas As Pic = Nothing, tones As Byte()
        Dim sfx As Double, sfy As Double, rfx = 1.0, rfy = 1.0
        SyncLock Me          ' a run may be finishing on another thread
            sc = ResultScale
            original = Not HasResult
            src = whole.Level(LevelFor(stepSize / sc))
            sfx = src.W / CDbl(whole.W) : sfy = src.H / CDbl(whole.H)
            tones = _tones
            If Not original Then
                bas = Base.Level(LevelFor(stepSize))
                rfx = bas.W / CDbl(Base.W) : rfy = bas.H / CDbl(Base.H)
            End If
        End SyncLock
        Dim sat = CSng(r.Saturation), warm = CSng(r.Warmth * 14)
        Dim pAmt = PaintAmount, pA_ = PaintA, pB_ = PaintB, mk = Marks
        Dim paint = Not original AndAlso pAmt IsNot Nothing, back = Not original AndAlso mk IsNot Nothing
        Dim sw = whole.W, sh = whole.H
        Dim recolour = Math.Abs(sat - 1) > 0.004F OrElse Math.Abs(warm) > 0.01F
        Parallel.For(0, h,
            Sub(j)
                Dim y = y0 + (j + 0.5) * stepSize - 0.5
                Dim b = 0.0F, g = 0.0F, rr = 0.0F, b2 = 0.0F, g2 = 0.0F, r2 = 0.0F
                Dim o = j * w
                For i = 0 To w - 1
                    Dim x = x0 + (i + 0.5) * stepSize - 0.5
                    If original OrElse i < split Then
                        src.Sample(((x + 0.5) / sc) * sfx - 0.5, ((y + 0.5) / sc) * sfy - 0.5, b, g, rr)
                    Else
                        bas.Sample((x + 0.5) * rfx - 0.5, (y + 0.5) * rfy - 0.5, b, g, rr)
                        Dim pw = 0, pi = 0, bk = 0.0F
                        If paint OrElse back Then
                            pi = Math.Clamp(CInt(Math.Floor((y + 0.5) / sc)), 0, sh - 1) * sw + Math.Clamp(CInt(Math.Floor((x + 0.5) / sc)), 0, sw - 1)
                            If paint Then pw = pAmt(pi)
                            If back Then bk = mk(pi) / 255.0F
                        End If
                        If recolour OrElse pw > 0 OrElse bk > 0 Then
                            Dim l = 0.0F, a = 0.0F, bb = 0.0F
                            LabColor.FromRgb(Pic.ToByte(rr), Pic.ToByte(g), Pic.ToByte(b), l, a, bb)
                            If bk > 0 Then
                                ' the photo gives the drawing, in the tones of the result; the colour stays, as far as the brightness allows
                                src.Sample(((x + 0.5) / sc) * sfx - 0.5, ((y + 0.5) / sc) * sfy - 0.5, b2, g2, r2)
                                l += (LabColor.LFromGrey(Look(tones, Pic.Luma(b2, g2, r2))) - l) * bk
                                Dim c = CSng(Math.Sqrt(a * a + bb * bb)), most = LabColor.MostChroma(l, 90)
                                If c > most Then a *= most / c : bb *= most / c
                            End If
                            If recolour Then
                                ' warmth stays out of pure black and white
                                Dim most = If(warm = 0, 0.0F, LabColor.MostChroma(l, 1))
                                a = a * sat + warm * 0.35F * most : bb = bb * sat + warm * most
                            End If
                            If pw > 0 Then
                                Dim t = pw / 255.0F
                                Dim ua = CSng(pA_(pi)), ub = CSng(pB_(pi))
                                Dim c = CSng(Math.Sqrt(ua * ua + ub * ub)), most = LabColor.MostChroma(l, 90)
                                If c > most Then ua *= most / c : ub *= most / c
                                a += (ua - a) * t : bb += (ub - bb) * t
                            End If
                            LabColor.ToRgb(l, a, bb, rr, g, b)
                        End If
                    End If
                    dst(o + i) = &HFF000000 Or (CInt(Pic.ToByte(rr)) << 16) Or (CInt(Pic.ToByte(g)) << 8) Or Pic.ToByte(b)
                Next
            End Sub)
    End Sub

    Private Shared Function Look(t As Byte(), v As Single) As Single
        If v <= 0 Then Return t(0)
        If v >= 255 Then Return t(255)
        Dim i = CInt(Fix(v))
        Return t(i) + (CInt(t(i + 1)) - t(i)) * (v - i)
    End Function

    Private Shared Function LevelFor(stepSize As Double) As Integer
        Return If(stepSize < 1.5, 0, CInt(Math.Floor(Math.Log2(stepSize / 0.75))))
    End Function

    ''' <summary>The finished picture in full size.</summary>
    Public Function Result() As Pic
        Dim w = If(HasResult, Base.W, Source.W), h = If(HasResult, Base.H, Source.H)
        Dim res As New Pic(w, h)
        Const Rows As Integer = 256
        Dim buf(w * Rows - 1) As Integer
        For y = 0 To h - 1 Step Rows
            Dim n = Math.Min(Rows, h - y), top = y
            Render(buf, w, n, 0, y, 1, 0)
            Parallel.For(0, n, Sub(j)
                                   For x = 0 To w - 1
                                       Dim c = buf(j * w + x), o = ((top + j) * w + x) * 3
                                       res.D(o) = CByte(c And 255) : res.D(o + 1) = CByte((c >> 8) And 255) : res.D(o + 2) = CByte((c >> 16) And 255)
                                   Next
                               End Sub)
        Next
        Return res
    End Function
End Class

''' <summary>The painting tools: they write into the layers of a Work.</summary>
Public Module Brush
    ''' <summary>Brings back the original in a round dab with a soft edge, or takes that back again.</summary>
    Public Sub Original(w As Work, cx As Double, cy As Double, radius As Double, erase_ As Boolean)
        If w.Marks Is Nothing Then
            If erase_ Then Return
            w.Marks = New Byte(w.Source.W * w.Source.H - 1) {}
        End If
        Dim box = Area(w.Source, cx, cy, radius)
        For y = box.Top To box.Bottom
            For x = box.Left To box.Right
                Dim d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / Math.Max(0.5, radius)
                If d >= 1 Then Continue For
                Dim k = CInt(If(d < 0.6, 1.0, (1 - d) / 0.4) * 255), i = y * w.Source.W + x
                w.Marks(i) = CByte(If(erase_, Math.Min(CInt(w.Marks(i)), 255 - k), Math.Max(CInt(w.Marks(i)), k)))
            Next
        Next
    End Sub

    ''' <summary>Colours a dab. With tolerance &lt; 1 only what is about as bright as the middle of the dab takes the colour,
    ''' so the paint stays inside a coat or a wall. a and b Nothing (erase) brings back the automatic colour.</summary>
    Public Sub Paint(w As Work, cx As Double, cy As Double, radius As Double, a As SByte, b As SByte, erase_ As Boolean, tolerance As Double, startGrey As Double)
        Dim s = w.Source, n = s.W * s.H
        If w.PaintAmount Is Nothing Then
            If erase_ Then Return
            w.PaintAmount = New Byte(n - 1) {} : w.PaintA = New SByte(n - 1) {} : w.PaintB = New SByte(n - 1) {}
        End If
        Dim box = Area(s, cx, cy, radius)
        For y = box.Top To box.Bottom
            For x = box.Left To box.Right
                Dim d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / Math.Max(0.5, radius)
                If d >= 1 Then Continue For
                Dim v = If(d < 0.6, 1.0, (1 - d) / 0.4)
                Dim i = y * s.W + x
                If tolerance < 1 Then
                    Dim diff = Math.Abs(Pic.Luma(s.D(i * 3), s.D(i * 3 + 1), s.D(i * 3 + 2)) - startGrey) / 255
                    v *= Math.Clamp((tolerance - diff) / Math.Max(0.01, tolerance * 0.35), 0, 1)
                End If
                Dim k = CInt(v * 255)
                If k = 0 Then Continue For
                If erase_ Then
                    w.PaintAmount(i) = CByte(Math.Min(CInt(w.PaintAmount(i)), 255 - k))
                Else
                    ' the new colour covers the old one
                    Dim old = CInt(w.PaintAmount(i)), t = If(old = 0, 1.0, k / 255.0)
                    w.PaintA(i) = CSByte(Math.Round(w.PaintA(i) + (CInt(a) - w.PaintA(i)) * t))
                    w.PaintB(i) = CSByte(Math.Round(w.PaintB(i) + (CInt(b) - w.PaintB(i)) * t))
                    w.PaintAmount(i) = CByte(Math.Max(old, k))
                End If
            Next
        Next
    End Sub

    ''' <summary>Average brightness around a point: the brush compares with it.</summary>
    Public Function GreyAt(s As Pic, cx As Double, cy As Double) As Double
        Dim sum = 0.0, n = 0
        For y = Math.Max(0, CInt(cy) - 2) To Math.Min(s.H - 1, CInt(cy) + 2)
            For x = Math.Max(0, CInt(cx) - 2) To Math.Min(s.W - 1, CInt(cx) + 2)
                Dim i = (y * s.W + x) * 3
                sum += Pic.Luma(s.D(i), s.D(i + 1), s.D(i + 2)) : n += 1
            Next
        Next
        Return If(n = 0, 0, sum / n)
    End Function

    Private Function Area(s As Pic, cx As Double, cy As Double, r As Double) As (Left As Integer, Top As Integer, Right As Integer, Bottom As Integer)
        Return (Math.Max(0, CInt(Math.Floor(cx - r))), Math.Max(0, CInt(Math.Floor(cy - r))), Math.Min(s.W - 1, CInt(Math.Ceiling(cx + r))), Math.Min(s.H - 1, CInt(Math.Ceiling(cy + r))))
    End Function
End Module
