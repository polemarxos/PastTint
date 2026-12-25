''' <summary>What to do with a photo. Every photo has its own copy.</summary>
Public Class Recipe
    ''' <summary>1, 2 or 4 times the size of the photo.</summary>
    Public Property Scale As Integer = 1
    Public Property Colorize As Boolean = True
    Public Property Saturation As Double = 1
    Public Property Warmth As Double = 0

    Public Function Copy() As Recipe
        Return DirectCast(MemberwiseClone(), Recipe)
    End Function

    ''' <summary>Puts values from a settings file back into their limits.</summary>
    Public Sub Fix()
        Saturation = Limit(Saturation, 0, 1.6, 1)
        Warmth = Limit(Warmth, -1, 1, 0)
        If Scale <> 2 AndAlso Scale <> 4 Then Scale = 1
    End Sub

    Private Shared Function Limit(v As Double, lo As Double, hi As Double, fallback As Double) As Double
        Return If(Double.IsNaN(v), fallback, Math.Clamp(v, lo, hi))
    End Function
End Class

''' <summary>What the model is told. The user never sees or changes it.</summary>
Public Module Prompt
    Private Const Repair As String = "Restore this old damaged photo. Remove all scratches, cracks, folds, tears, stains and dust, and fill the damaged places so that they match what is around them. "
    Private Const Keep As String = "Keep every person, animal and object that is in the photo, with the same faces, hair, expressions, clothes, poses, background and framing. Do not add anything and do not remove anything. "

    ''' <summary>Only for comparing wordings in the self-test.</summary>
    Friend Property TryWords As String
    Friend Property TryNeutral As Boolean?

    Public Function Words(colorize As Boolean, ownColours As Boolean) As String
        If TryWords IsNot Nothing Then Return TryWords
        Return Repair & Keep & If(colorize, "Make it a sharp, clean color photo with natural, realistic colors.",
                               If(ownColours, "Keep the colors of the photo. Make it sharp and clean.", "Keep it a black and white photo. Make it sharp and clean."))
    End Function
End Module

Public Class StepReport
    Public Property Text As String
    Public Property Fraction As Double
End Class
