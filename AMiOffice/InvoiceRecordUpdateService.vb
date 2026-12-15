Option Strict On
Option Explicit On

Imports System.Globalization
Imports System.IO
Imports System.Text

Public NotInheritable Class InvoiceRecordUpdateService
    Private Sub New()
    End Sub

    Public Shared Function RequiresOverwriteConfirmation(existing As InvoiceChkRecord, currentCompany As String) As Boolean
        Return existing IsNot Nothing AndAlso existing.IsFound AndAlso
               Not String.IsNullOrWhiteSpace(existing.CompanyCode) AndAlso
               Not existing.CompanyCode.Trim().Equals(If(currentCompany, "").Trim(), StringComparison.OrdinalIgnoreCase)
    End Function

    Public Shared Sub Apply(dataDirectory As String, draft As InvoiceDraft, transactionDate As Date)
        If String.IsNullOrWhiteSpace(dataDirectory) Then Throw New ArgumentException("Invoice data directory is required.", NameOf(dataDirectory))
        If draft Is Nothing Then Throw New ArgumentNullException(NameOf(draft))
        If draft.Cards.Count = 0 Then Throw New InvalidOperationException("The invoice has no ShopCards.")

        Dim paths As List(Of String) = AffectedPaths(dataDirectory, transactionDate)
        Dim snapshots As Dictionary(Of String, Byte()) = CaptureSnapshots(paths)

        Try
            AppendJournal(Path.Combine(dataDirectory, "JOURNAL.CUR"), draft, transactionDate)
            AppendLogBook(Path.Combine(dataDirectory, "LOGBOOK." & transactionDate.ToString("yy", CultureInfo.InvariantCulture)), draft, transactionDate)
            UpdateMonthTracking(dataDirectory, draft.InvoiceNumber, transactionDate)
            WriteInvoiceCheck(Path.Combine(dataDirectory, "INVOICE.CHK"), draft)
            WriteInspector(Path.Combine(dataDirectory, "INSPECT.DAT"), draft.InvoiceNumber, draft.InspectorNumber)
            WriteDosValues(Path.Combine(dataDirectory, "INVOICE.NUM"), {draft.InvoiceNumber.ToString(CultureInfo.InvariantCulture)})
        Catch
            RestoreSnapshots(snapshots)
            Throw
        End Try
    End Sub

    Private Shared Function AffectedPaths(dataDirectory As String, transactionDate As Date) As List(Of String)
        Return New List(Of String) From {
            Path.Combine(dataDirectory, "JOURNAL.CUR"),
            Path.Combine(dataDirectory, "LOGBOOK." & transactionDate.ToString("yy", CultureInfo.InvariantCulture)),
            Path.Combine(dataDirectory, "LASTINVO.ICE"),
            Path.Combine(dataDirectory, "MONTH.INV"),
            Path.Combine(dataDirectory, "INVOICE.CHK"),
            Path.Combine(dataDirectory, "INSPECT.DAT"),
            Path.Combine(dataDirectory, "INVOICE.NUM")
        }
    End Function

    Private Shared Function CaptureSnapshots(paths As IEnumerable(Of String)) As Dictionary(Of String, Byte())
        Dim snapshots As New Dictionary(Of String, Byte())(StringComparer.OrdinalIgnoreCase)
        For Each path As String In paths
            snapshots(path) = If(File.Exists(path), File.ReadAllBytes(path), Nothing)
        Next
        Return snapshots
    End Function

    Private Shared Sub RestoreSnapshots(snapshots As Dictionary(Of String, Byte()))
        Dim failures As New List(Of String)()
        For Each item In snapshots
            Try
                If item.Value Is Nothing Then
                    If File.Exists(item.Key) Then File.Delete(item.Key)
                Else
                    File.WriteAllBytes(item.Key, item.Value)
                End If
            Catch ex As Exception
                failures.Add(Path.GetFileName(item.Key) & ": " & ex.Message)
            End Try
        Next
        If failures.Count > 0 Then Throw New IOException("Invoice update failed and rollback was incomplete: " & String.Join("; ", failures))
    End Sub

    Private Shared Sub AppendJournal(path As String, draft As InvoiceDraft, transactionDate As Date)
        Using stream As New FileStream(path, FileMode.Append, FileAccess.Write, FileShare.None)
            Using writer As New StreamWriter(stream, Encoding.ASCII)
                For Each card As InvoiceCardDraft In draft.Cards
                    For Each procedure As InvoiceProcedureDraft In card.Procedures
                        WriteDosValue(writer, transactionDate.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture))
                        WriteDosValue(writer, draft.InvoiceNumber.ToString(CultureInfo.InvariantCulture), False)
                        WriteDosValue(writer, card.ShopCard.PONumber)
                        WriteDosValue(writer, procedure.Amount.ToString(CultureInfo.InvariantCulture), False)
                        WriteDosValue(writer, card.ShopCard.CustomerName)
                        WriteDosValue(writer, ProcedureName(procedure))
                    Next
                Next
            End Using
        End Using
    End Sub

    Private Shared Sub AppendLogBook(path As String, draft As InvoiceDraft, transactionDate As Date)
        Using stream As New FileStream(path, FileMode.Append, FileAccess.Write, FileShare.None)
            Using writer As New StreamWriter(stream, Encoding.ASCII)
                For Each card As InvoiceCardDraft In draft.Cards
                    Dim specification As String = BuildSpecification(card, draft)
                    WriteDosValue(writer, transactionDate.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture))
                    WriteDosValue(writer, card.ShopCard.CustomerName)
                    WriteDosValue(writer, card.ShopCard.PartNumberAndName)
                    WriteDosValue(writer, draft.InvoiceNumber.ToString(CultureInfo.InvariantCulture), False)
                    WriteDosValue(writer, card.ShopCard.PONumber)
                    WriteDosValue(writer, specification)
                    WriteDosValue(writer, LogBookAcceptedQuantity(card))
                    WriteDosValue(writer, card.QuantityRejected.ToString(CultureInfo.InvariantCulture))
                    WriteDosValue(writer, card.ShopCard.Material)
                    WriteDosValue(writer, card.ShopCard.HeatTreat)
                    WriteDosValue(writer, card.ReasonRejected)
                    WriteDosValue(writer, card.WorkState.ToUpperInvariant())
                Next
            End Using
        End Using
    End Sub

    Friend Shared Function LogBookAcceptedQuantity(card As InvoiceCardDraft) As String
        Dim accepted As String = card.ShopCard.GetSection(7, 3)
        If String.IsNullOrWhiteSpace(accepted) Then Return card.ShopCard.QuantityReceived
        Return accepted
    End Function

    Friend Shared Function BuildSpecification(card As InvoiceCardDraft, draft As InvoiceDraft) As String
        Dim values As New List(Of String)()
        AddDistinct(values, If(card.ShopCard.GetSection(2, 6) <> "", "MIL-S-5002DA1", ""))
        AddDistinct(values, If(card.ShopCard.GetSection(2, 5) <> "", "QQ-P-35C", ""))
        For Each field As Integer In {7, 8, 9, 10, 11}
            AddDistinct(values, card.ShopCard.GetSection(2, field))
        Next
        AddDistinct(values, card.ShopCard.GetSection(8, 10))
        AddDistinct(values, card.ShopCard.GetSection(8, 11))
        AddDistinct(values, card.ShopCard.GetSection(3, 5))
        AddDistinct(values, card.ShopCard.GetSection(1, 10))
        AddDistinct(values, card.ShopCard.GetSection(3, 4))
        AddDistinct(values, If(card.ShopCard.GetSection(4, 2) <> "", "ASTM-E-1444-01", ""))
        AddDistinct(values, card.ShopCard.GetSection(4, 3))
        AddDistinct(values, If(card.ShopCard.GetSection(5, 2) <> "", "MIL-STD-6866N1", ""))
        AddDistinct(values, card.ShopCard.GetSection(5, 3))
        For Each procedure As InvoiceProcedureDraft In card.Procedures
            AddDistinct(values, procedure.SpecificationSuffix.TrimStart("/"c))
        Next
        If (card.ShopCard.CustomerName.Equals("WESTERNC", StringComparison.OrdinalIgnoreCase) OrElse
            card.ShopCard.CustomerName.Equals("PACIFICC", StringComparison.OrdinalIgnoreCase)) AndAlso draft.EngineModel <> "" Then
            values.Add("MOD:" & draft.EngineModel & "/SN:" & draft.EngineSerialNumber)
        End If
        Return String.Join("/", values.Where(Function(value) value <> "").Distinct(StringComparer.OrdinalIgnoreCase))
    End Function

    Private Shared Sub AddDistinct(values As List(Of String), value As String)
        value = If(value, "").Trim().Trim("/"c)
        If value = "" Then Return
        If Not values.Any(Function(existing) existing.Equals(value, StringComparison.OrdinalIgnoreCase)) Then values.Add(value)
    End Sub

    Private Shared Sub UpdateMonthTracking(dataDirectory As String, invoiceNumber As Long, transactionDate As Date)
        Dim lastPath As String = Path.Combine(dataDirectory, "LASTINVO.ICE")
        Dim lastMonth As String = ""
        If File.Exists(lastPath) Then
            Dim values As List(Of String) = ReadDosCsvLine(File.ReadLines(lastPath).FirstOrDefault())
            If values.Count > 1 Then lastMonth = values(1)
        End If

        If lastMonth.Length < 2 OrElse lastMonth.Substring(0, 2) <> transactionDate.ToString("MM", CultureInfo.InvariantCulture) Then
            Dim monthPath As String = Path.Combine(dataDirectory, "MONTH.INV")
            Dim months As List(Of Long) = ReadMonthMarkers(monthPath)
            Dim previousMarker As Long
            Dim inserted As Boolean
            For index As Integer = 0 To months.Count - 1
                Dim marker As Long = months(index)
                If marker = 0L AndAlso Not inserted AndAlso previousMarker <> 0L AndAlso
                   invoiceNumber - previousMarker > 500L Then
                    marker = invoiceNumber - 1L
                    months(index) = marker
                    inserted = True
                End If
                previousMarker = marker
            Next
            WriteDosValues(monthPath, months.Select(Function(value) value.ToString(CultureInfo.InvariantCulture)))
        End If

        File.WriteAllText(lastPath,
                          invoiceNumber.ToString(CultureInfo.InvariantCulture) & "," &
                          ChrW(34) & transactionDate.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture) & ChrW(34) &
                          Environment.NewLine,
                          Encoding.ASCII)
    End Sub

    Private Shared Function ReadMonthMarkers(path As String) As List(Of Long)
        Dim markers As New List(Of Long)()
        If Not File.Exists(path) Then Return markers

        For Each rawLine As String In File.ReadLines(path)
            Dim marker As Long
            If Not Long.TryParse(rawLine.Trim().Trim(""""c), NumberStyles.Integer, CultureInfo.InvariantCulture, marker) Then
                Throw New InvalidDataException("MONTH.INV contains an invalid marker: " & rawLine)
            End If
            markers.Add(marker)
        Next
        Return markers
    End Function

    Private Shared Sub WriteInvoiceCheck(path As String, draft As InvoiceDraft)
        Const recordSize As Integer = 26
        Const invoiceBase As Long = 75000L
        Dim recordNumber As Long = draft.InvoiceNumber - invoiceBase
        If recordNumber < 1 Then Throw New InvalidOperationException("Invoice number is outside the INVOICE.CHK range.")

        Dim company As String = draft.Cards(0).ShopCard.CustomerName
        Dim amount As Decimal = draft.Total
        Dim flag As String = If(amount = 0D, "C", "J")
        Dim buffer(recordSize - 1) As Byte
        Array.Fill(buffer, CByte(32))
        CopyField(buffer, 0, 9, EncodeMbfSingle(CSng(recordNumber)))
        CopyField(buffer, 9, 8, EncodeMbfSingle(CSng(amount)))
        CopyField(buffer, 17, 8, Encoding.ASCII.GetBytes(company.PadRight(8).Substring(0, 8)))
        buffer(25) = CByte(AscW(flag))
        WriteRandomRecord(path, recordNumber, recordSize, buffer)
    End Sub

    Private Shared Sub WriteInspector(path As String, invoiceNumber As Long, inspectorNumber As Integer)
        Const recordSize As Integer = 13
        Const invoiceBase As Long = 277000L
        Dim recordNumber As Long = invoiceNumber - invoiceBase
        If recordNumber < 1 Then Throw New InvalidOperationException("Invoice number is outside the INSPECT.DAT range.")

        Dim buffer(recordSize - 1) As Byte
        Array.Fill(buffer, CByte(32))
        CopyField(buffer, 0, 9, EncodeMbfSingle(CSng(recordNumber)))
        CopyField(buffer, 9, 4, EncodeMbfSingle(CSng(inspectorNumber)))
        WriteRandomRecord(path, recordNumber, recordSize, buffer)
    End Sub

    Private Shared Sub WriteRandomRecord(path As String, recordNumber As Long, recordSize As Integer, buffer() As Byte)
        Using stream As New FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)
            Dim offset As Long = (recordNumber - 1L) * recordSize
            Dim requiredLength As Long = offset + recordSize
            If stream.Length < requiredLength Then stream.SetLength(requiredLength)
            stream.Position = offset
            stream.Write(buffer, 0, buffer.Length)
            stream.Flush(True)
        End Using
    End Sub

    Private Shared Function EncodeMbfSingle(value As Single) As Byte()
        If value = 0.0F Then Return New Byte(3) {}
        Dim ieee() As Byte = BitConverter.GetBytes(value)
        Dim bits As UInteger = BitConverter.ToUInt32(ieee, 0)
        Dim exponent As UInteger = (bits >> 23) And &HFFUI
        If exponent = 0UI OrElse exponent >= 255UI Then Throw New OverflowException("Value cannot be represented as an MBF single.")
        Dim mantissa As UInteger = bits And &H7FFFFFUI
        Dim sign As UInteger = (bits >> 31) And 1UI
        Return {
            CByte(mantissa And &HFFUI),
            CByte((mantissa >> 8) And &HFFUI),
            CByte(((mantissa >> 16) And &H7FUI) Or (sign << 7)),
            CByte(exponent + 1UI)
        }
    End Function

    Private Shared Sub CopyField(target() As Byte, offset As Integer, length As Integer, source() As Byte)
        Dim count As Integer = Math.Min(length, source.Length)
        Array.Copy(source, 0, target, offset, count)
    End Sub

    Private Shared Function ProcedureName(procedure As InvoiceProcedureDraft) As String
        If procedure Is Nothing OrElse procedure.PriceListEntry Is Nothing Then Return ""
        Return procedure.PriceListEntry.ProcedureName
    End Function

    Private Shared Sub WriteDosValues(path As String, values As IEnumerable(Of String))
        Using writer As New StreamWriter(path, append:=False, encoding:=Encoding.ASCII)
            For Each value As String In values
                WriteDosValue(writer, value, IsQuotedValue(value))
            Next
        End Using
    End Sub

    Private Shared Function IsQuotedValue(value As String) As Boolean
        Dim number As Decimal
        Return Not Decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, number)
    End Function

    Private Shared Sub WriteDosValue(writer As StreamWriter, value As String, Optional quoted As Boolean = True)
        value = If(value, "")
        If quoted Then
            writer.WriteLine(ChrW(34) & value.Replace(ChrW(34), ChrW(34) & ChrW(34)) & ChrW(34))
        Else
            writer.WriteLine(value)
        End If
    End Sub

    Private Shared Function ReadDosCsvLine(line As String) As List(Of String)
        Dim values As New List(Of String)()
        If line Is Nothing Then Return values
        Dim current As New StringBuilder()
        Dim quoted As Boolean
        For index As Integer = 0 To line.Length - 1
            Dim character As Char = line(index)
            If character = ChrW(34) Then
                If quoted AndAlso index + 1 < line.Length AndAlso line(index + 1) = ChrW(34) Then
                    current.Append(character)
                    index += 1
                Else
                    quoted = Not quoted
                End If
            ElseIf character = ","c AndAlso Not quoted Then
                values.Add(current.ToString().Trim())
                current.Clear()
            Else
                current.Append(character)
            End If
        Next
        values.Add(current.ToString().Trim())
        Return values
    End Function
End Class
