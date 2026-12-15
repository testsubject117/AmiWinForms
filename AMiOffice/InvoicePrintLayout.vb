Option Strict On
Option Explicit On

Imports System.Globalization

Public NotInheritable Class InvoicePrintLayout
    Private Sub New()
    End Sub

    Public Shared Function RequiresUnusualTotalAcknowledgment(total As Decimal) As Boolean
        Return total > 0D AndAlso (total > 500D OrElse total < 11D)
    End Function

    Public Shared Function BuildLines(draft As InvoiceDraft, printDate As Date) As List(Of String)
        If draft Is Nothing Then Throw New ArgumentNullException(NameOf(draft))
        If draft.Cards.Count = 0 Then Throw New InvalidOperationException("The invoice has no ShopCards.")

        Dim firstCard As InvoiceCardDraft = draft.Cards(0)
        Dim lines As New List(Of String) From {
            RightAligned(draft.InvoiceNumber.ToString(CultureInfo.InvariantCulture), 79),
            ""
        }

        AppendFaaCertification(lines, draft.PrintFaaStamp)
        lines.Add(Space(8) & If(String.IsNullOrWhiteSpace(draft.CustomerDisplayName), firstCard.ShopCard.CustomerName, draft.CustomerDisplayName))
        lines.Add(Space(8) & draft.CustomerAddressLine1)
        lines.Add(Space(8) & draft.CustomerAddressLine2)
        lines.Add(Space(8) & draft.CustomerAddressLine3)
        lines.Add(BuildTopLine(draft))
        lines.Add(BuildDateAndContainerLine(firstCard.ShopCard, draft, printDate))
        lines.Add("")

        lines.AddRange(BuildDetailLines(draft))

        lines.Add("")
        lines.Add(RightAligned("TOTAL " & draft.Total.ToString("0.00", CultureInfo.InvariantCulture), 79))
        lines.Add("")
        lines.AddRange(BuildFooterSpecificationLines(draft))
        AppendAcceptance(lines, draft.AcceptanceCriteria)
        lines.Add("")
        lines.Add(RightAligned(draft.CertifiedInspector, 79))
        Return lines
    End Function

    Public Shared Function BuildFooterSpecificationLines(draft As InvoiceDraft) As List(Of String)
        Dim lines As New List(Of String)()
        Dim materialEntries As New List(Of String)()
        Dim processSpecifications As New List(Of String)()
        Dim magneticSpecifications As New List(Of String)()
        Dim penetrantSpecifications As New List(Of String)()

        For Each card As InvoiceCardDraft In draft.Cards
            AddDistinct(materialEntries, MaterialHeatState(card))
            AddDistinct(processSpecifications, If(card.ShopCard.GetSection(2, 6) <> "", "MIL-S-5002DA1", ""))
            AddDistinct(processSpecifications, If(card.ShopCard.GetSection(2, 5) <> "", "QQ-P-35C", ""))
            For Each field As Integer In {7, 8, 9, 10, 11}
                AddDistinct(processSpecifications, card.ShopCard.GetSection(2, field))
            Next
            AddDistinct(processSpecifications, card.ShopCard.GetSection(8, 10))
            AddDistinct(processSpecifications, card.ShopCard.GetSection(8, 11))
            AddDistinct(magneticSpecifications, If(card.ShopCard.GetSection(4, 2) <> "", "ASTM-E-1444-01", ""))
            AddDistinct(magneticSpecifications, card.ShopCard.GetSection(4, 3))
            AddDistinct(penetrantSpecifications, If(card.ShopCard.GetSection(5, 2) <> "", "MIL-STD-6866N1", ""))
            AddDistinct(penetrantSpecifications, card.ShopCard.GetSection(5, 3))
        Next

        AppendWrapped(lines, String.Join("/", materialEntries), 0)
        AppendWrapped(lines, String.Join("/", processSpecifications), 7)
        AppendWrapped(lines, String.Join("/", magneticSpecifications), 14)
        AppendWrapped(lines, String.Join("/", penetrantSpecifications), 23)
        If lines.Count > 0 Then lines.Add("")
        Return lines
    End Function

    Private Shared Function MaterialHeatState(card As InvoiceCardDraft) As String
        Dim values As New List(Of String)()
        AddDistinct(values, card.ShopCard.Material)
        AddDistinct(values, card.ShopCard.HeatTreat)
        AddDistinct(values, card.WorkState.ToUpperInvariant())
        Return String.Join("/", values)
    End Function

    Private Shared Sub AddDistinct(values As List(Of String), value As String)
        value = If(value, "").Trim().Trim("/"c)
        If value <> "" AndAlso Not values.Any(Function(existing) existing.Equals(value, StringComparison.OrdinalIgnoreCase)) Then
            values.Add(value)
        End If
    End Sub

    Private Shared Sub AppendWrapped(lines As List(Of String), value As String, indent As Integer)
        value = If(value, "").Trim()
        If value = "" Then Return
        Dim width As Integer = 79 - indent
        For offset As Integer = 0 To value.Length - 1 Step width
            lines.Add(Space(indent) & value.Substring(offset, Math.Min(width, value.Length - offset)))
        Next
    End Sub

    Public Shared Function BuildDetailLines(draft As InvoiceDraft) As List(Of String)
        Dim bodyRows As List(Of String) = draft.BodyLines.Take(InvoiceBodyBuilder.MaximumLines).ToList()
        Dim details As New List(Of String)()
        Dim rowIndex As Integer

        For Each card As InvoiceCardDraft In draft.Cards
            For procedureIndex As Integer = 0 To card.Procedures.Count - 1
                If rowIndex >= bodyRows.Count Then Exit For
                Dim characters() As Char = Space(79).ToCharArray()
                If procedureIndex = 0 Then Put(characters, 1, QuantityAndWeight(card.ShopCard))
                Put(characters, 13, Truncate(If(bodyRows(rowIndex), ""), InvoiceBodyBuilder.LineWidth))
                Put(characters, 57, UnitText(card.Procedures(procedureIndex)))
                Put(characters, 72, card.Procedures(procedureIndex).Amount.ToString("0.00", CultureInfo.InvariantCulture).PadLeft(8))
                details.Add(New String(characters).TrimEnd())
                rowIndex += 1
            Next
        Next

        While rowIndex < bodyRows.Count
            details.Add(Space(12) & Truncate(If(bodyRows(rowIndex), "").TrimEnd(), InvoiceBodyBuilder.LineWidth))
            rowIndex += 1
        End While
        Return details
    End Function

    Private Shared Function QuantityAndWeight(record As ShopCardRecord) As String
        Dim quantity As String = If(record.QuantityReceived, "").Trim()
        Dim weight As String = If(record.Weight, "").Trim()
        Dim result As String = quantity
        If weight <> "" Then result &= If(result = "", "", " ") & weight & "#"
        Return Truncate(result, 12).PadRight(12)
    End Function

    Private Shared Function UnitText(procedure As InvoiceProcedureDraft) As String
        If String.Equals(procedure.BillingUnit, "M/C", StringComparison.OrdinalIgnoreCase) Then Return "M/C"
        Dim price As Decimal = If(procedure.PriceListEntry Is Nothing, 0D, procedure.PriceListEntry.Price)
        Return price.ToString("0.00", CultureInfo.InvariantCulture) & procedure.BillingUnit.Replace("0001/", "/")
    End Function

    Private Shared Function BuildTopLine(draft As InvoiceDraft) As String
        If String.IsNullOrWhiteSpace(draft.EngineModel) AndAlso String.IsNullOrWhiteSpace(draft.EngineSerialNumber) Then Return ""
        Return "ENGINE MDL: " & draft.EngineModel & Space(2) & "SER#: " & draft.EngineSerialNumber
    End Function

    Private Shared Sub AppendFaaCertification(lines As List(Of String), enabled As Boolean)
        If enabled Then
            lines.Add("All work was performed in")
            lines.Add("accordance with FAA approved")
            lines.Add("data, manufacturers data, or")
            lines.Add("applicable AMS/MIL")
            lines.Add("specifications as required")
            lines.Add("by customer.")
            lines.Add("FAA Station # VMGR331L")
            lines.Add("")
        Else
            For index As Integer = 1 To 8
                lines.Add("")
            Next
        End If
    End Sub

    Private Shared Function BuildDateAndContainerLine(record As ShopCardRecord, draft As InvoiceDraft, printDate As Date) As String
        Dim characters() As Char = Space(79).ToCharArray()
        Put(characters, 1, printDate.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture))
        Put(characters, 14, draft.DateReceived)
        Put(characters, 27, draft.DateTested)
        Put(characters, 39, record.PONumber & draft.PONumberSuffix)

        Dim panTotal As Decimal
        Dim boxTotal As Decimal
        Dim crateTotal As Decimal
        For Each card As InvoiceCardDraft In draft.Cards
            panTotal += LeadingNumber(card.ShopCard.NumberOfPans)
            AddBoxesAndCrates(card.ShopCard, boxTotal, crateTotal)
        Next

        Dim containers As New List(Of String)()
        If panTotal <> 0D Then containers.Add(DosNumber(panTotal) & "Pan ")
        If boxTotal <> 0D Then containers.Add(DosNumber(boxTotal) & "Box ")
        If crateTotal <> 0D Then containers.Add(DosNumber(crateTotal) & "Crate ")
        Put(characters, 64, String.Concat(containers))
        Return New String(characters).TrimEnd()
    End Function

    Private Shared Sub AddBoxesAndCrates(record As ShopCardRecord, ByRef boxes As Decimal, ByRef crates As Decimal)
        Dim legacyValue As String = If(record.NumberOfBoxes, "").Trim()
        Dim separator As Integer = legacyValue.IndexOf("CR", StringComparison.OrdinalIgnoreCase)
        If separator < 0 Then
            boxes += LeadingNumber(legacyValue)
        Else
            crates += LeadingNumber(legacyValue)
            boxes += LeadingNumber(legacyValue.Substring(separator + 2))
        End If
        crates += LeadingNumber(record.NumberOfCrates)
    End Sub

    Private Shared Function LeadingNumber(value As String) As Decimal
        value = If(value, "").TrimStart()
        Dim length As Integer
        While length < value.Length AndAlso (Char.IsDigit(value(length)) OrElse value(length) = "."c)
            length += 1
        End While
        If length = 0 Then Return 0D
        Dim result As Decimal
        If Decimal.TryParse(value.Substring(0, length), NumberStyles.Number, CultureInfo.InvariantCulture, result) Then Return result
        Return 0D
    End Function

    Private Shared Function DosNumber(value As Decimal) As String
        Return value.ToString("0.############################", CultureInfo.InvariantCulture)
    End Function

    Private Shared Sub Put(characters() As Char, column As Integer, value As String)
        value = If(value, "")
        Dim start As Integer = column - 1
        For index As Integer = 0 To value.Length - 1
            If start + index >= characters.Length Then Exit For
            characters(start + index) = value(index)
        Next
    End Sub

    Private Shared Sub AppendAcceptance(lines As List(Of String), criteria As InvoiceAcceptanceCriteria)
        If criteria Is Nothing OrElse Not criteria.IsInitialized Then Return

        lines.Add("MAGNETIC ACCEPTANCE CRITERIA".PadRight(40) & "PENETRANT ACCEPTANCE CRITERIA")
        For magneticSlot As Integer = 1 To 27 Step 2
            Dim penetrantSlot As Integer = magneticSlot + 28
            Dim row As String = Pair(criteria, magneticSlot).PadRight(40) & Pair(criteria, penetrantSlot)
            If row.Trim() <> "" Then lines.Add(row.TrimEnd())
        Next
        If criteria.MagneticReasonRejected <> "" OrElse criteria.PenetrantReasonRejected <> "" Then
            lines.Add(("Rejected: " & criteria.MagneticReasonRejected).PadRight(40) &
                      "Rejected: " & criteria.PenetrantReasonRejected)
        End If
        If criteria.UseMilStd1907N3 Then lines.Add("MIL-STD-1907N3")
        If criteria.UseMilStd1907 Then lines.Add("MIL-STD-1907")
    End Sub

    Private Shared Function Pair(criteria As InvoiceAcceptanceCriteria, slot As Integer) As String
        Dim accepted As String = criteria.Values(slot)
        Dim rejected As String = criteria.Values(slot + 1)
        If accepted = "" AndAlso rejected = "" Then Return ""
        Return "Accepted " & accepted & "  Rejected " & rejected
    End Function

    Private Shared Function RightAligned(value As String, width As Integer) As String
        value = If(value, "")
        If value.Length >= width Then Return Truncate(value, width)
        Return value.PadLeft(width)
    End Function

    Private Shared Function Truncate(value As String, width As Integer) As String
        Return If(value.Length <= width, value, value.Substring(0, width))
    End Function
End Class
