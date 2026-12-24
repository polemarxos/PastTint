Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

''' <summary>On/off switch.</summary>
Public Class Switch
    Inherits Control

    Private _on As Boolean
    Public Event Toggled As EventHandler

    Public Property IsOn As Boolean
        Get
            Return _on
        End Get
        Set(value As Boolean)
            If _on = value Then Return
            _on = value
            Invalidate()
        End Set
    End Property

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        Size = New Size(Dip(40), Dip(22))
        Cursor = Cursors.Hand
        AccessibleRole = AccessibleRole.CheckButton
    End Sub

    Protected Overrides Sub OnClick(e As EventArgs)
        IsOn = Not IsOn
        RaiseEvent Toggled(Me, EventArgs.Empty)
        MyBase.OnClick(e)
    End Sub

    Protected Overrides Sub OnEnabledChanged(e As EventArgs)
        MyBase.OnEnabledChanged(e)
        Invalidate()
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        g.Clear(Parent.BackColor)
        Theme.Fill(g, New Rectangle(0, 0, Width - 1, Height - 1), Height \ 2, If(Not Enabled, Theme.Hover, If(IsOn, Theme.Accent, Theme.Mix(Theme.Dim_, Theme.Panel, 0.45))))
        g.SmoothingMode = SmoothingMode.AntiAlias
        Dim d = Height - Dip(6)
        Using b As New SolidBrush(If(Enabled, Color.White, Theme.Dim_))
            g.FillEllipse(b, If(IsOn, Width - d - Dip(3) - 1, Dip(3)), Dip(3) - 0.5F, d, d)
        End Using
    End Sub
End Class

''' <summary>One step of the restoration: title with a switch, and its settings below.</summary>
Public Class StepCard
    Inherits Panel

    Private ReadOnly _title As String, _icon As String
    Public ReadOnly Property Switch As Switch
    Private _bottom As Integer

    Public Sub New(title As String, icon As String, w As Integer, Optional withSwitch As Boolean = True)
        _title = title : _icon = icon
        DoubleBuffered = True
        BackColor = Theme.Panel
        Width = w
        _bottom = Dip(34)
        If withSwitch Then
            Switch = New Switch
            Switch.Location = New Point(w - Switch.Width - Dip(16), Dip(8))
            Switch.AccessibleName = title
            Controls.Add(Switch)
        End If
        Height = _bottom + Dip(8)
    End Sub

    Public Sub AddRow(c As Control, h As Integer)
        c.Bounds = New Rectangle(Dip(16), _bottom + Dip(3), Width - Dip(32), Dip(h))
        Controls.Add(c)
        _bottom = c.Bottom
        Height = _bottom + Dip(9)
    End Sub

    Public Sub EnableRows(on_ As Boolean)
        For Each c As Control In Controls
            If c IsNot Switch Then c.Enabled = on_
        Next
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        Icons.Draw(e.Graphics, _icon, New Rectangle(Dip(16), Dip(10), Dip(18), Dip(18)), Theme.Accent)
        Theme.Text(e.Graphics, _title, Theme.F(9.5F, True), New Rectangle(Dip(42), Dip(6), Width - Dip(102), Dip(26)), Theme.Ink, LeftText)
        Using p As New Pen(Theme.Line)
            e.Graphics.DrawLine(p, Dip(16), Height - 1, Width - Dip(16), Height - 1)
        End Using
    End Sub
End Class

''' <summary>Row of colours to paint with; the last place is for any other colour.</summary>
Public Class SwatchBar
    Inherits Control

    Private Shared ReadOnly Colours As Integer() = {&HE8B896, &HC98E68, &H8A5A3C, &H6B4226, &HD9B36C, &HC23B32, &H7E2430, &HE07A2F, &HE6C229, &H7FA650, &H3F7D3A, &H6B6B3A, &H2F9C95, &H6DB3E8, &H2D55A6, &H1F2A5A, &H7B4FA3, &HE48CB0, &H808080}
    Private _index As Integer = 5
    Private _custom As Color = Color.Empty
    Public Event Picked As EventHandler

    Public Sub New()
        SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        Size = New Size(Dip(24) * (Colours.Length + 1), Dip(28))
        Cursor = Cursors.Hand
        AccessibleName = Lang.T("Χρώματα", "Colours")
    End Sub

    Public Property Value As Color
        Get
            Return If(_index < Colours.Length, Color.FromArgb(255, Color.FromArgb(Colours(_index))), _custom)
        End Get
        Set(v As Color)
            _custom = v
            _index = Colours.Length
            Invalidate()
        End Set
    End Property

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        Dim g = e.Graphics
        g.Clear(Parent.BackColor)
        g.SmoothingMode = SmoothingMode.AntiAlias
        For i = 0 To Colours.Length
            Dim r = New Rectangle(i * Dip(24) + Dip(3), Dip(5), Dip(18), Dip(18))
            If i = Colours.Length AndAlso _custom.IsEmpty Then
                Icons.Draw(g, "plus", Rectangle.Inflate(r, -Dip(1), -Dip(1)), Theme.Dim_)
                Continue For
            End If
            Dim c = If(i < Colours.Length, Color.FromArgb(255, Color.FromArgb(Colours(i))), _custom)
            Using b As New SolidBrush(c) : g.FillEllipse(b, r) : End Using
            If i = _index Then
                Using p As New Pen(Theme.Ink, Dip(2)) : g.DrawEllipse(p, Rectangle.Inflate(r, Dip(2), Dip(2))) : End Using
            End If
        Next
    End Sub

    Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
        MyBase.OnMouseClick(e)
        Dim i = Math.Clamp(e.X \ Dip(24), 0, Colours.Length)
        If i = Colours.Length Then
            Using d As New ColorDialog With {.FullOpen = True, .Color = Value}
                If d.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Value = d.Color
            End Using
        Else
            _index = i
            Invalidate()
        End If
        RaiseEvent Picked(Me, EventArgs.Empty)
    End Sub
End Class
