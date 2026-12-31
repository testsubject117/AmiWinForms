Option Strict On
Option Explicit On

' DOS INVOICE.TXT 4250-4260 (TOTCHECK): the unusual-total warning is raised once, when the
' print is first confirmed. The print confirmation is then asked again, and the next
' confirmation passes through and re-arms the warning. Update-only (U) never warns.
Public NotInheritable Class InvoiceReviewActionGate
    Private _warned As Boolean

    Public Function ShouldWarnBeforePrint(total As Decimal) As Boolean
        If Not InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(total) Then
            _warned = False
            Return False
        End If
        If _warned Then
            _warned = False
            Return False
        End If
        _warned = True
        Return True
    End Function
End Class
