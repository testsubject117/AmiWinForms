Option Strict On
Option Explicit On

Public NotInheritable Class InvoiceReviewCardSelection
    Private Sub New()
    End Sub

    Public Shared Function TryGetCardIndex(value As String, cardCount As Integer, ByRef cardIndex As Integer) As Boolean
        cardIndex = -1
        If value Is Nothing Then Return False

        Dim cardPosition As Integer
        If Not Integer.TryParse(value.Trim(), cardPosition) OrElse cardPosition < 1 OrElse cardPosition > cardCount Then
            Return False
        End If

        cardIndex = cardPosition - 1
        Return True
    End Function
End Class
