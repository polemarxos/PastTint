Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

Public Enum Tool
    Move
    Repair
    Keep
    Paint
    Crop
End Enum

''' <summary>The photo: zoom, before and after, brushes and crop frame.</summary>
Public Class Canvas
    Inherits Control

    Private _work As Work
    Private _zoom As Double = 1          ' screen pixels per pixel of the photo
    Private _ox As Double, _oy As Double ' where the photo starts on the screen
    Private _fit As Boolean = True
    Private _tool As Tool
    Private _bmp As Bitmap, _buf As Integer()
    Private _stale As Boolean = True
    Private _split As Double = 0.5
    Private _compare As Boolean
    Private _showOriginal As Boolean
    Private _mouse As Point = New Point(-999, -999)
    Private _panFrom As Point, _panning As Boolean, _splitting As Boolean, _painting As Boolean
    Private _last As PointF, _grey As Double, _cropGrip As Integer = -1, _cropFrom As PointF, _cropOld As RectangleF
    Public Property Crop As RectangleF
    ''' <summary>Diameter of the brush on the screen.</summary>
    Public Property BrushSize As Integer = 40
    Public Property BrushColor As Color = Color.Firebrick
    Public Property Erasing As Boolean
    Public Property Smart As Boolean = True
    Public Property Locked As Boolean
    Public Event StrokeStarting As EventHandler
    Public Event StrokeDone As EventHandler
    Public Event ColorPicked As EventHandler
    Public Event ViewChanged As EventHandler

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.Selectable, True)
        BackColor = Theme.Back
        TabStop = True
        AccessibleName = Lang.T("Φωτογραφία", "Photo")
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then _bmp?.Dispose()
        MyBase.Dispose(disposing)
    End Sub

    Public Property Work As Work
        Get
            Return _work
        End Get
        Set(value As Work)
            If value Is _work Then Return
            _work = value
            _showOriginal = False
            FitView()
        End Set
    End Property

    Public Property Tool As Tool
        Get
            Return _tool
        End Get
        Set(value As Tool)
            _tool = value
            If value = Tool.Crop AndAlso _work IsNot Nothing Then Crop = New RectangleF(0, 0, _work.Source.W, _work.Source.H)
            Redraw()
            SetCursor(_mouse)
        End Set
    End Property

    Public Property Compare As Boolean
        Get
            Return _compare
        End Get
        Set(value As Boolean)
            _compare = value
            Redraw()
        End Set
    End Property

    Public Property ShowOriginal As Boolean
        Get
            Return _showOriginal
        End Get
        Set(value As Boolean)
            If _showOriginal = value Then Return
            _showOriginal = value
            Redraw()
        End Set
    End Property

    Public ReadOnly Property Zoom As Double
        Get
            Return _zoom
        End Get
    End Property

    ''' <summary>The picture itself changed (not only what is drawn over it).</summary>
    Public Sub Redraw()
        _stale = True
        Invalidate()
    End Sub

    Public Sub FitView()
        _fit = True
        If _work Is Nothing OrElse Width < 20 OrElse Height < 20 Then
            Redraw()
            Return
        End If
        Dim m = Dip(20)
        _zoom = Math.Min(Math.Max(10, Width - 2 * m) / CDbl(_work.Source.W), Math.Max(10, Height - 2 * m) / CDbl(_work.Source.H))
        _zoom = Math.Min(_zoom, 4)
        _ox = (Width - _work.Source.W * _zoom) / 2
        _oy = (Height - _work.Source.H * _zoom) / 2
        Redraw()
        RaiseEvent ViewChanged(Me, EventArgs.Empty)
    End Sub

    Public Sub ZoomTo(z As Double, at As Point)
        If _work Is Nothing Then Return
        Dim least = Math.Min(0.05, _zoom)
        z = Math.Clamp(z, least, 16)
        _ox = at.X - (at.X - _ox) * z / _zoom
        _oy = at.Y - (at.Y - _oy) * z / _zoom
        _zoom = z
        _fit = False
        KeepInView()
        Redraw()
        RaiseEvent ViewChanged(Me, EventArgs.Empty)
    End Sub

    Private Sub KeepInView()
        Dim w = _work.Source.W * _zoom, h = _work.Source.H * _zoom
        Dim m = Dip(60)
        _ox = Math.Clamp(_ox, Math.Min(m - w, 0), Math.Max(Width - m, 0))
        _oy = Math.Clamp(_oy, Math.Min(m - h, 0), Math.Max(Height - m, 0))
    End Sub

    Protected Overrides Sub OnResize(e As EventArgs)
        MyBase.OnResize(e)
        If _fit Then FitView() Else Redraw()
    End Sub

    Private Function ToPhoto(p As Point) As PointF
        Return New PointF(CSng((p.X - _ox) / _zoom), CSng((p.Y - _oy) / _zoom))
    End Function

    ''' <summary>The part of the photo that is on the screen, in screen pixels.</summary>
    Private Function Seen() As Rectangle
        Dim r = Rectangle.FromLTRB(CInt(Math.Round(_ox)), CInt(Math.Round(_oy)), CInt(Math.Round(_ox + _work.Source.W * _zoom)), CInt(Math.Round(_oy + _work.Source.H * _zoom)))
        Return Rectangle.Intersect(r, ClientRectangle)
    End Function

    Private Function SplitX() As Integer
        Return CInt(_ox + _work.Source.W * _zoom * _split)
    End Function

    Private Function Comparing() As Boolean
        Return _compare AndAlso _work IsNot Nothing AndAlso _work.HasResult AndAlso Not _showOriginal AndAlso _tool = Tool.Move
    End Function

    Private Sub Build(r As Rectangle)
        If _bmp Is Nothing OrElse _bmp.Width <> r.Width OrElse _bmp.Height <> r.Height Then
            _bmp?.Dispose()
            _bmp = New Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)
            _buf = New Integer(r.Width * r.Height - 1) {}
        End If
        Dim sc = _work.ResultScale
        Dim marking = _tool = Tool.Repair OrElse _tool = Tool.Keep
        ' damage is easier to see in the original
        Dim split = If(_showOriginal OrElse marking, r.Width, If(Comparing(), SplitX() - r.X, 0))
        _work.Render(_buf, r.Width, r.Height, (r.X - _ox) / _zoom * sc, (r.Y - _oy) / _zoom * sc, sc / _zoom, split, marking)
        Dim d = _bmp.LockBits(New Rectangle(0, 0, r.Width, r.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb)
        Marshal.Copy(_buf, 0, d.Scan0, _buf.Length)
        _bmp.UnlockBits(d)
        _stale = False
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        g.Clear(BackColor)
        If _work Is Nothing Then Return
        Dim r = Seen()
        If r.Width < 1 OrElse r.Height < 1 Then Return
        If _stale Then Build(r)
        g.InterpolationMode = InterpolationMode.NearestNeighbor
        g.PixelOffsetMode = PixelOffsetMode.Half
        g.DrawImage(_bmp, r)
        g.PixelOffsetMode = PixelOffsetMode.Default
        g.SmoothingMode = SmoothingMode.AntiAlias
        If Comparing() Then
            Dim x = SplitX()
            Using p As New Pen(Color.FromArgb(230, Color.White), Dip(2)) : g.DrawLine(p, x, r.Top, x, r.Bottom) : End Using
            Dim cy = r.Top + r.Height \ 2, k = Dip(15)
            Using b As New SolidBrush(Color.White) : g.FillEllipse(b, x - k, cy - k, 2 * k, 2 * k) : End Using
            Using p As New Pen(Color.FromArgb(40, 60, 90), Dip(2)) With {.StartCap = LineCap.Round, .EndCap = LineCap.Round, .LineJoin = LineJoin.Round}
                g.DrawLines(p, {New Point(x - Dip(4), cy - Dip(5)), New Point(x - Dip(9), cy), New Point(x - Dip(4), cy + Dip(5))})
                g.DrawLines(p, {New Point(x + Dip(4), cy - Dip(5)), New Point(x + Dip(9), cy), New Point(x + Dip(4), cy + Dip(5))})
            End Using
            Tag_(g, Lang.T("Πριν", "Before"), r.Left + Dip(10), r.Top + Dip(10), False)
            Tag_(g, Lang.T("Μετά", "After"), r.Right - Dip(10), r.Top + Dip(10), True)
        ElseIf _showOriginal AndAlso _work.HasResult Then
            Tag_(g, Lang.T("Πρωτότυπο", "Original"), r.Left + Dip(10), r.Top + Dip(10), False)
        End If
        If _tool = Tool.Crop Then DrawCrop(g, r)
        If IsBrush() AndAlso Not Locked AndAlso ClientRectangle.Contains(_mouse) Then
            Dim d = BrushSize
            Using p As New Pen(Color.FromArgb(200, Color.Black), 3) : g.DrawEllipse(p, _mouse.X - d / 2.0F, _mouse.Y - d / 2.0F, d, d) : End Using
            Using p As New Pen(If(_tool = Tool.Paint AndAlso Not Erasing, BrushColor, Color.White), 1.5F) : g.DrawEllipse(p, _mouse.X - d / 2.0F, _mouse.Y - d / 2.0F, d, d) : End Using
        End If
    End Sub

    Private Sub Tag_(g As Graphics, t As String, x As Integer, y As Integer, right_ As Boolean)
        Dim w = TextWidth(t, Theme.F(9, True)) + Dip(18)
        Dim r = New Rectangle(If(right_, x - w, x), y, w, Dip(24))
        Using b As New SolidBrush(Color.FromArgb(165, 15, 18, 24)), p = Theme.Round(r, Dip(12)) : g.FillPath(b, p) : End Using
        Using b As New SolidBrush(Color.White), f As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
            g.DrawString(t, Theme.F(9, True), b, r, f)
        End Using
    End Sub

    Private Function IsBrush() As Boolean
        Return _tool = Tool.Repair OrElse _tool = Tool.Keep OrElse _tool = Tool.Paint
    End Function

    ' ---------- crop ----------

    Private Function CropOnScreen() As RectangleF
        Return New RectangleF(CSng(_ox + Crop.X * _zoom), CSng(_oy + Crop.Y * _zoom), CSng(Crop.Width * _zoom), CSng(Crop.Height * _zoom))
    End Function

    Private Function Grips(c As RectangleF) As PointF()
        Dim mx = c.X + c.Width / 2, my = c.Y + c.Height / 2
        Return {New PointF(c.X, c.Y), New PointF(mx, c.Y), New PointF(c.Right, c.Y), New PointF(c.Right, my), New PointF(c.Right, c.Bottom), New PointF(mx, c.Bottom), New PointF(c.X, c.Bottom), New PointF(c.X, my)}
    End Function

    Private Sub DrawCrop(g As Graphics, r As Rectangle)
        Dim c = CropOnScreen()
        Using reg As New Region(r), b As New SolidBrush(Color.FromArgb(150, 0, 0, 0))
            reg.Exclude(c)
            g.FillRegion(b, reg)
        End Using
        Using p As New Pen(Color.White, Dip(2)), thin As New Pen(Color.FromArgb(110, Color.White))
            For i = 1 To 2
                g.DrawLine(thin, c.X + c.Width * i / 3, c.Y, c.X + c.Width * i / 3, c.Bottom)
                g.DrawLine(thin, c.X, c.Y + c.Height * i / 3, c.Right, c.Y + c.Height * i / 3)
            Next
            g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height)
        End Using
        Dim k = Dip(6)
        For Each q In Grips(c)
            Using b As New SolidBrush(Color.White) : g.FillEllipse(b, q.X - k, q.Y - k, 2 * k, 2 * k) : End Using
        Next
    End Sub

    Private Function GripAt(p As Point) As Integer
        Dim c = CropOnScreen(), all = Grips(c)
        For Each i In {0, 2, 4, 6, 1, 3, 5, 7}
            If Math.Abs(all(i).X - p.X) <= Dip(12) AndAlso Math.Abs(all(i).Y - p.Y) <= Dip(12) Then Return i
        Next
        Return If(c.Contains(p), 8, -1)
    End Function

    Private Sub MoveCrop(p As PointF)
        Dim dx = p.X - _cropFrom.X, dy = p.Y - _cropFrom.Y, o = _cropOld
        Dim w = CSng(_work.Source.W), h = CSng(_work.Source.H), least = Math.Min(16, Math.Min(w, h))
        If _cropGrip = 8 Then
            Crop = New RectangleF(Math.Clamp(o.X + dx, 0, w - o.Width), Math.Clamp(o.Y + dy, 0, h - o.Height), o.Width, o.Height)
        Else
            Dim l = o.X, t = o.Y, r = o.Right, b = o.Bottom
            If {0, 6, 7}.Contains(_cropGrip) Then l = Math.Clamp(l + dx, 0, r - least)
            If {2, 3, 4}.Contains(_cropGrip) Then r = Math.Clamp(r + dx, l + least, w)
            If {0, 1, 2}.Contains(_cropGrip) Then t = Math.Clamp(t + dy, 0, b - least)
            If {4, 5, 6}.Contains(_cropGrip) Then b = Math.Clamp(b + dy, t + least, h)
            Crop = RectangleF.FromLTRB(l, t, r, b)
        End If
        Invalidate()
    End Sub

    ' ---------- mouse ----------

    Private Sub SetCursor(p As Point)
        If _work Is Nothing Then Cursor = Cursors.Default : Return
        If _tool = Tool.Crop Then
            Dim i = GripAt(p)
            Cursor = If(i < 0, Cursors.Default, If(i = 8, Cursors.SizeAll, {Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE}(i Mod 4)))
        ElseIf IsBrush() Then
            Cursor = If(Locked, Cursors.Default, Cursors.Cross)
        ElseIf Comparing() AndAlso Math.Abs(p.X - SplitX()) < Dip(16) Then
            Cursor = Cursors.SizeWE
        Else
            Cursor = Cursors.SizeAll
        End If
    End Sub

    Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
        MyBase.OnMouseDown(e)
        Focus()
        If _work Is Nothing OrElse _panning OrElse _painting OrElse _splitting OrElse _cropGrip >= 0 Then Return
        If e.Button = MouseButtons.Middle OrElse (e.Button = MouseButtons.Left AndAlso (ModifierKeys And Keys.Shift) <> 0 AndAlso _tool <> Tool.Crop) Then
            StartPan(e.Location)
        ElseIf e.Button = MouseButtons.Right AndAlso _tool = Tool.Paint Then
            Dim r = Seen()
            If r.Contains(e.Location) AndAlso Not _stale Then
                BrushColor = Color.FromArgb(_buf((e.Y - r.Y) * r.Width + e.X - r.X))
                RaiseEvent ColorPicked(Me, EventArgs.Empty)
            End If
        ElseIf e.Button = MouseButtons.Left Then
            If _tool = Tool.Crop Then
                _cropGrip = GripAt(e.Location) : _cropFrom = ToPhoto(e.Location) : _cropOld = Crop
            ElseIf IsBrush() Then
                If Locked Then Return
                RaiseEvent StrokeStarting(Me, EventArgs.Empty)
                _painting = True
                _last = ToPhoto(e.Location)
                _grey = Brush.GreyAt(_work.Source, Math.Clamp(_last.X, 0, _work.Source.W - 1), Math.Clamp(_last.Y, 0, _work.Source.H - 1))
                Dab(_last)
                Touched()
            ElseIf Comparing() AndAlso Math.Abs(e.X - SplitX()) < Dip(16) Then
                _splitting = True
            Else
                StartPan(e.Location)
            End If
        End If
    End Sub

    Private Sub StartPan(p As Point)
        _panning = True
        _panFrom = p
        Cursor = Cursors.SizeAll
    End Sub

    Private Sub Dab(p As PointF)
        Dim r = BrushSize / 2.0 / _zoom
        If _tool = Tool.Paint Then
            Dim l = 0F, a = 0F, b = 0F
            LabColor.FromRgb(BrushColor.R, BrushColor.G, BrushColor.B, l, a, b)
            Brush.Paint(_work, p.X, p.Y, r, CSByte(Math.Clamp(a, -127, 127)), CSByte(Math.Clamp(b, -127, 127)), Erasing, If(Smart AndAlso Not Erasing, 0.2, 1), _grey)
        Else
            Brush.Mark(_work, p.X, p.Y, Math.Max(0.6, r), CByte(If(_tool = Tool.Repair, 1, 2)))
        End If
    End Sub

    Private Sub Touched()
        If _tool <> Tool.Paint Then _work.MarksChanged()
        Redraw()
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        If _work Is Nothing Then Return
        _mouse = e.Location
        If _panning Then
            _ox += e.X - _panFrom.X : _oy += e.Y - _panFrom.Y
            _panFrom = e.Location
            _fit = False
            KeepInView()
            Redraw()
        ElseIf _splitting Then
            _split = Math.Clamp((e.X - _ox) / (_work.Source.W * _zoom), 0, 1)
            Redraw()
        ElseIf _painting Then
            Dim p = ToPhoto(e.Location)
            Dim gap = Math.Max(0.5, BrushSize / 2.0 / _zoom * 0.35)
            Dim dist = Math.Sqrt((p.X - _last.X) ^ 2 + (p.Y - _last.Y) ^ 2)
            Dim n = CInt(Math.Min(400, Math.Ceiling(dist / gap)))
            For i = 1 To n
                Dab(New PointF(CSng(_last.X + (p.X - _last.X) * i / n), CSng(_last.Y + (p.Y - _last.Y) * i / n)))
            Next
            If n > 0 Then _last = p : Touched()
        ElseIf _cropGrip >= 0 Then
            MoveCrop(ToPhoto(e.Location))
        Else
            SetCursor(e.Location)
            If IsBrush() Then Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
        MyBase.OnMouseUp(e)
        Finish()
    End Sub

    Protected Overrides Sub OnMouseCaptureChanged(e As EventArgs)
        MyBase.OnMouseCaptureChanged(e)
        If Not Capture Then Finish()
    End Sub

    Private Sub Finish()
        Dim stroke = _painting
        _panning = False : _splitting = False : _painting = False : _cropGrip = -1
        If stroke Then RaiseEvent StrokeDone(Me, EventArgs.Empty)
        SetCursor(_mouse)
    End Sub

    Protected Overrides Sub OnMouseLeave(e As EventArgs)
        MyBase.OnMouseLeave(e)
        _mouse = New Point(-999, -999)
        Invalidate()
    End Sub

    Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
        MyBase.OnMouseWheel(e)
        If _painting Then Return
        ZoomTo(_zoom * If(e.Delta > 0, 1.2, 1 / 1.2), e.Location)
    End Sub

    Protected Overrides Sub OnMouseDoubleClick(e As MouseEventArgs)
        MyBase.OnMouseDoubleClick(e)
        If _tool = Tool.Move AndAlso e.Button = MouseButtons.Left Then FitView()
    End Sub

    ' for the self-test
    Friend Sub TestSplit(v As Double)
        _split = v
        Redraw()
    End Sub
    Friend Sub TestHover(p As Point)
        _mouse = p
        Invalidate()
    End Sub
End Class
