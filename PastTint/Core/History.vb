''' <summary>Everything the user can change by hand. The arrays are never changed in place after they are stored here.</summary>
Public Class Layers
    Public Property Source As Pic
    Public Property Marks As Byte()
    Public Property Amount As Byte()
    Public Property A As SByte()
    Public Property B As SByte()

    Public Shared Function Of_(w As Work) As Layers
        Return New Layers With {.Source = w.Source, .Marks = w.Marks, .Amount = w.PaintAmount, .A = w.PaintA, .B = w.PaintB}
    End Function

    Public Sub PutInto(w As Work)
        If w.Source IsNot Source Then
            w.PutBack(Source, Marks, Amount, A, B)
        Else
            If w.Marks IsNot Marks Then w.Marks = Marks : w.MarksChanged()
            w.PaintAmount = Amount : w.PaintA = A : w.PaintB = B
        End If
    End Sub
End Class

''' <summary>Undo and redo for one photo.</summary>
Public Class History
    Private ReadOnly _undo As New List(Of (Before As Layers, After As Layers))
    Private ReadOnly _redo As New Stack(Of (Before As Layers, After As Layers))
    Private _before As Layers

    Public ReadOnly Property CanUndo As Boolean
        Get
            Return _undo.Count > 0
        End Get
    End Property

    Public ReadOnly Property CanRedo As Boolean
        Get
            Return _redo.Count > 0
        End Get
    End Property

    ''' <summary>Call before a change. The layers that will be painted on are copied, the old ones stay here.</summary>
    Public Sub Begin(w As Work, marks As Boolean, paint As Boolean)
        _before = Layers.Of_(w)
        If marks AndAlso w.Marks IsNot Nothing Then w.Marks = DirectCast(w.Marks.Clone(), Byte())
        If paint AndAlso w.PaintAmount IsNot Nothing Then
            w.PaintAmount = DirectCast(w.PaintAmount.Clone(), Byte())
            w.PaintA = DirectCast(w.PaintA.Clone(), SByte()) : w.PaintB = DirectCast(w.PaintB.Clone(), SByte())
        End If
    End Sub

    Public Sub Commit(w As Work)
        If _before Is Nothing Then Return
        _undo.Add((_before, Layers.Of_(w)))
        _before = Nothing
        _redo.Clear()
        ' large scans: fewer steps, so that the memory does not fill up
        Dim most = Math.Clamp(CInt(400000000L \ (3L * w.Source.W * w.Source.H + 1)), 4, 60)
        While _undo.Count > most : _undo.RemoveAt(0) : End While
    End Sub

    Public Sub Undo(w As Work)
        If _undo.Count = 0 Then Return
        Dim s = _undo(_undo.Count - 1)
        _undo.RemoveAt(_undo.Count - 1)
        s.Before.PutInto(w)
        _redo.Push(s)
    End Sub

    Public Sub Redo(w As Work)
        If _redo.Count = 0 Then Return
        Dim s = _redo.Pop()
        s.After.PutInto(w)
        _undo.Add(s)
    End Sub
End Class
