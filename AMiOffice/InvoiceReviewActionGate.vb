Option Strict On
Option Explicit On

Public Enum InvoiceReviewAction
    None
    PrintAndUpdate
    UpdateOnly
End Enum

Public NotInheritable Class InvoiceReviewActionGate
    Private _acknowledgedTotal As Decimal?

    Public Property PendingAction As InvoiceReviewAction

    Public Function BeginAction(action As InvoiceReviewAction, total As Decimal) As Boolean
        PendingAction = action
        Return InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(total) AndAlso
               (Not _acknowledgedTotal.HasValue OrElse _acknowledgedTotal.Value <> total)
    End Function

    Public Sub Acknowledge(total As Decimal)
        _acknowledgedTotal = total
    End Sub

    Public Sub Cancel()
        PendingAction = InvoiceReviewAction.None
    End Sub
End Class
