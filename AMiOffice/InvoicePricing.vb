Option Strict On
Option Explicit On

Imports System.Globalization
Imports System.IO
Imports System.Text

Public NotInheritable Class InvoicePriceListEntry
    Public Property ProcedureName As String = ""
    Public Property EffectiveDate As String = ""
    Public Property MinimumCharge As Decimal
    Public Property Price As Decimal
    Public Property PriceType As String = ""
End Class

Public Enum InvoiceSpecialProcedureKind
    None
    SaltSpray
    HighHumidity
    CopperSulfate
End Enum

Public NotInheritable Class InvoiceProcedureDraft
    Public Property PriceListEntry As InvoicePriceListEntry
    Public Property BasisQuantity As Decimal
    Public Property Amount As Decimal
    Public Property BillingUnit As String = ""
    Public Property SpecialKind As InvoiceSpecialProcedureKind
    Public Property SpecialPieceCount As Decimal
    Public Property SpecialQuantityAccepted As Decimal
    Public Property SpecialQuantityRejected As Decimal
    Public Property SpecialSummary As String = ""
    Public Property SpecificationSuffix As String = ""
End Class

Public NotInheritable Class InvoiceAcceptanceSource
    Public Property InspectionMethod As String = ""
    Public Property QuantityAccepted As Integer
    Public Property QuantityRejected As Integer
    Public Property ReasonRejected As String = ""
    Public Property HasMagneticSpecification As Boolean
    Public Property HasPenetrantSpecification As Boolean
End Class

Public NotInheritable Class InvoiceAcceptanceCriteria
    Public Const FirstSlot As Integer = 1
    Public Const LastSlot As Integer = 56

    Private ReadOnly _values(LastSlot) As String

    Public Property MagneticReasonRejected As String = ""
    Public Property PenetrantReasonRejected As String = ""
    Public Property HasMagneticSpecification As Boolean
    Public Property HasPenetrantSpecification As Boolean
    Public Property UseMilStd1907N3 As Boolean
    Public Property UseMilStd1907 As Boolean
    Public Property IsInitialized As Boolean

    Public ReadOnly Property Values As IReadOnlyList(Of String)
        Get
            Return _values
        End Get
    End Property

    Public Sub Initialize(sources As IEnumerable(Of InvoiceAcceptanceSource))
        Array.Clear(_values, 0, _values.Length)
        MagneticReasonRejected = ""
        PenetrantReasonRejected = ""
        HasMagneticSpecification = False
        HasPenetrantSpecification = False
        UseMilStd1907N3 = False
        UseMilStd1907 = False

        Dim magneticSlot As Integer = 1
        Dim penetrantSlot As Integer = 29
        For Each source As InvoiceAcceptanceSource In sources
            Dim method As String = If(source.InspectionMethod, "").Trim().ToUpperInvariant()
            If method = "M" AndAlso magneticSlot <= 27 Then
                _values(magneticSlot) = source.QuantityAccepted.ToString(CultureInfo.InvariantCulture)
                _values(magneticSlot + 1) = source.QuantityRejected.ToString(CultureInfo.InvariantCulture)
                magneticSlot += 2
                MagneticReasonRejected = AppendReason(MagneticReasonRejected, source.ReasonRejected)
            ElseIf method = "P" AndAlso penetrantSlot <= 55 Then
                _values(penetrantSlot) = source.QuantityAccepted.ToString(CultureInfo.InvariantCulture)
                _values(penetrantSlot + 1) = source.QuantityRejected.ToString(CultureInfo.InvariantCulture)
                penetrantSlot += 2
                PenetrantReasonRejected = AppendReason(PenetrantReasonRejected, source.ReasonRejected)
            End If

            HasMagneticSpecification = HasMagneticSpecification OrElse source.HasMagneticSpecification
            HasPenetrantSpecification = HasPenetrantSpecification OrElse source.HasPenetrantSpecification
        Next
        IsInitialized = True
    End Sub

    Public Function TrySetValue(slot As Integer, value As String, ByRef errorMessage As String) As Boolean
        If slot < FirstSlot OrElse slot > LastSlot Then
            errorMessage = "Enter a number from 1 through 56."
            Return False
        End If
        If If(value, "").Contains(""""c) Then
            errorMessage = "Please Dont Use Quotes!"
            Return False
        End If
        If If(value, "").Length > 5 Then
            errorMessage = "5 OR LESS DIGITS PLEASE..."
            Return False
        End If
        _values(slot) = If(value, "")
        errorMessage = ""
        Return True
    End Function

    Private Shared Function AppendReason(existing As String, reason As String) As String
        Dim normalized As String = If(reason, "").Trim()
        If normalized = "" Then Return existing
        Return existing & "\" & normalized
    End Function
End Class

Public NotInheritable Class InvoicePriceCalculation
    Public Property BasisQuantity As Decimal
    Public Property Amount As Decimal
    Public Property BillingUnit As String = ""
    Public Property UsedMinimumCharge As Boolean
End Class

Public NotInheritable Class InvoiceProcedureDefaults
    Private Sub New()
    End Sub

    Public Shared Function FromShopCard(customerCode As String, partText As String) As String
        If String.IsNullOrWhiteSpace(partText) Then Return ""

        Dim part As String = partText.Trim()
        Dim spaceIndex As Integer = part.IndexOfAny({" "c, ControlChars.Tab})
        If spaceIndex > 1 Then part = part.Substring(0, spaceIndex)

        If String.Equals(customerCode?.Trim().Trim(""""c), "PSIBEARI", StringComparison.OrdinalIgnoreCase) Then
            If part.StartsWith("P", StringComparison.OrdinalIgnoreCase) AndAlso part.Length > 1 Then
                part = part.Substring(1)
            End If

            Dim hyphenIndex As Integer = part.IndexOf("-"c)
            If hyphenIndex > 0 Then part = part.Substring(0, hyphenIndex)
        End If

        Return part
    End Function
End Class

Public NotInheritable Class InvoiceCustomerDefaults
    Private Shared ReadOnly FaaStampCustomers As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {
        "STARENGI", "WESTERNC", "ACCESSOR", "DUNLOPAV", "MULTICHR", "AIRCERTI", "CHROMALP",
        "PACIFICC", "BLUESKYA", "UNLIMITE", "WESCOAIR", "ZEPHYRAV", "ZEUSCHEL", "REPAIRTE",
        "EXCELAIR", "TOMCOSER", "HUMMINGB"
    }

    Private Sub New()
    End Sub

    Public Shared Function PrintFaaStamp(customerCode As String) As Boolean
        Return FaaStampCustomers.Contains(If(customerCode, "").Trim().Trim(""""c))
    End Function
End Class

Public NotInheritable Class InvoiceBodyBuilder
    Public Const MaximumLines As Integer = 20
    Public Const LineWidth As Integer = 43
    Private Const ProcedureColumn As Integer = 28
    Private Shared ReadOnly PacificComponentNames As String() = {
        "CAMSHAFT", "BOLTS & NUTS", "PUSH RODS", "ROCKER ARMS", "PISTON PINS",
        "GEARS", "CASE BOLTS", "COUNTERWEIGHT", "OIL PUMP DRIVE", "FULCRUM"
    }

    Private Sub New()
    End Sub

    Public Shared Function BuildCardLines(cards As IEnumerable(Of InvoiceBodyCard)) As List(Of String)
        Dim sourceCards As List(Of InvoiceBodyCard) = If(cards, Enumerable.Empty(Of InvoiceBodyCard)()).ToList()
        Dim rows(MaximumLines - 1) As String

        For Each card As InvoiceBodyCard In sourceCards
            If card Is Nothing Then Continue For

            Dim procedures As List(Of String) = card.Procedures.
                Select(Function(value) If(value, "").Trim()).
                Where(Function(value) value <> "").
                ToList()
            If procedures.Count = 0 Then Continue For

            Dim partText As String = If(card.PartText, "").Trim()
            If Not AddNextEmpty(rows, PartColumn(partText) & procedures(0)) Then Exit For

            For index As Integer = 1 To procedures.Count - 1
                If Not AddNextEmpty(rows, Space(ProcedureColumn) & procedures(index)) Then Exit For
            Next
        Next

        For Each line As String In sourceCards.
            Where(Function(card) card IsNot Nothing).
            SelectMany(Function(card) card.SupplementalLines)
            If Not AddNextEmpty(rows, line) Then Exit For
        Next

        For Each card As InvoiceBodyCard In sourceCards
            If card Is Nothing Then Continue For
            If card.CustomerCode.Trim().Equals("SATURNFA", StringComparison.OrdinalIgnoreCase) Then
                If card.HasMagnetic Then rows(18) = FixedWidth("LOCKHEED vendor code PQA010 (For MAG Only) ")
                If card.HasPenetrant Then rows(18) = FixedWidth("LOCKHEED vendor code PQA010 (For PENE Only)")
            End If
            If card.HasBacProcedure Then rows(17) = FixedWidth("(BAC) Processor Vendor Code, 560449")
        Next

        For Each card As InvoiceBodyCard In sourceCards
            If card Is Nothing OrElse String.IsNullOrWhiteSpace(card.JobRouteNumber) Then Continue For
            If Not AddNextEmpty(rows, card.JobRouteNumber.Trim()) Then Exit For
        Next

        Dim serialText As String = String.Concat(sourceCards.
            Where(Function(card) card IsNot Nothing).
            Select(Function(card) If(card.SerialNumbers, "")))
        For offset As Integer = 0 To serialText.Length - 1 Step LineWidth
            If Not AddNextEmpty(rows, serialText.Substring(offset, Math.Min(LineWidth, serialText.Length - offset))) Then Exit For
        Next

        Dim lastPopulated As Integer = Array.FindLastIndex(rows, Function(value) Not String.IsNullOrEmpty(value))
        If lastPopulated < 0 Then Return New List(Of String)()
        Return rows.Take(lastPopulated + 1).
            Select(Function(value) If(value, Space(LineWidth))).
            ToList()
    End Function

    Public Shared Function BuildPacificComponentLines(quantities As IReadOnlyDictionary(Of Integer, Integer)) As List(Of String)
        Dim entries As New List(Of String)()
        If quantities IsNot Nothing Then
            For index As Integer = 0 To PacificComponentNames.Length - 1
                Dim quantity As Integer
                If quantities.TryGetValue(index, quantity) AndAlso quantity > 0 Then
                    entries.Add(quantity.ToString(Globalization.CultureInfo.InvariantCulture) & " " & PacificComponentNames(index))
                End If
            Next
        End If

        Dim lines As New List(Of String)()
        For index As Integer = 0 To entries.Count - 1 Step 2
            Dim line As String = entries(index).PadRight(21)
            If index + 1 < entries.Count Then line &= entries(index + 1)
            lines.Add(FixedWidth(line))
        Next
        Return lines
    End Function

    Public Shared Function PacificComponentMenuLines() As List(Of String)
        Return PacificComponentNames.
            Select(Function(name, index) index.ToString(Globalization.CultureInfo.InvariantCulture) & " " & name).
            ToList()
    End Function

    Public Shared Function BuildWesternComponentLines(components As IReadOnlyList(Of String),
                                                       quantities As IReadOnlyDictionary(Of Integer, Integer)) As List(Of String)
        Dim entries As New List(Of String)()
        If components IsNot Nothing AndAlso quantities IsNot Nothing Then
            For index As Integer = 0 To components.Count - 1
                Dim quantity As Integer
                If quantities.TryGetValue(index, quantity) AndAlso quantity > 0 Then
                    entries.Add(quantity.ToString(Globalization.CultureInfo.InvariantCulture) & " " & components(index).Trim())
                End If
            Next
        End If

        Dim lines As New List(Of String)()
        Dim indexPosition As Integer
        While indexPosition < entries.Count
            Dim line As String = entries(indexPosition)
            indexPosition += 1
            If indexPosition < entries.Count AndAlso line.Length + entries(indexPosition).Length <= 40 Then
                line &= Space(LineWidth - line.Length - entries(indexPosition).Length) & entries(indexPosition)
                indexPosition += 1
            End If
            lines.Add(FixedWidth(line))
        End While
        Return lines
    End Function

    Public Shared Function BuildDisplayRows(bodyLines As IEnumerable(Of String)) As List(Of String)
        Dim source As List(Of String) = If(bodyLines, Enumerable.Empty(Of String)()).Take(MaximumLines).ToList()
        Dim rows As New List(Of String)(MaximumLines)
        For index As Integer = 0 To MaximumLines - 1
            rows.Add(If(index < source.Count, FixedWidth(If(source(index), "")), Space(LineWidth)))
        Next
        Return rows
    End Function

    Private Shared Function PartColumn(value As String) As String
        If value.Length > ProcedureColumn Then value = value.Substring(0, ProcedureColumn)
        Return value.PadRight(ProcedureColumn)
    End Function

    Private Shared Function FixedWidth(value As String) As String
        If value.Length > LineWidth Then Return value.Substring(0, LineWidth)
        Return value.PadRight(LineWidth)
    End Function

    Private Shared Function AddNextEmpty(rows() As String, value As String) As Boolean
        For index As Integer = 0 To rows.Length - 1
            If Not String.IsNullOrEmpty(rows(index)) Then Continue For
            rows(index) = FixedWidth(value)
            Return True
        Next
        Return False
    End Function
End Class

Public NotInheritable Class InvoiceBodyEditor
    Private Shared ReadOnly OneLineShortcuts As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
        {"A", "Parts within limits of exceptance criteria"},
        {"B", "(BAC) Processor Vendor Code, 560449"},
        {"S", "Salt Spray Verification per 3V 006"},
        {"N", "No verification test run on passivate."},
        {"E", "See attached P.O. for parts list"},
        {"P", "PSD G-1035  G-1036"},
        {"M", "Parts run in mercury free process"},
        {"U", "Mag Perm.-less than 1.2U"},
        {"V", "per ASTM-A342-84 test method 6"},
        {"5", "BMF5202 REV L CLASS C"},
        {"2", "CUST. P.O./CONTRACT DAAH23-01-C-0228"},
        {"3", "FLIGHT SAFTEY PARTS - CRITICAL"},
        {"4", "QE-STD-1 REV D"}
    }

    Private Sub New()
    End Sub

    Public Shared Function RowIndex(letter As String) As Integer
        If String.IsNullOrWhiteSpace(letter) OrElse letter.Trim().Length <> 1 Then Return -1
        Dim index As Integer = AscW(Char.ToUpperInvariant(letter.Trim()(0))) - AscW("A"c)
        Return If(index >= 0 AndAlso index < InvoiceBodyBuilder.MaximumLines, index, -1)
    End Function

    Public Shared Function Swap(rows As IList(Of String), firstIndex As Integer, secondIndex As Integer) As Boolean
        If Not ValidRowsAndIndex(rows, firstIndex) OrElse Not ValidRowsAndIndex(rows, secondIndex) Then Return False
        Dim temporary As String = rows(firstIndex)
        rows(firstIndex) = rows(secondIndex)
        rows(secondIndex) = temporary
        Return True
    End Function

    Public Shared Function Delete(rows As IList(Of String), rowIndex As Integer) As Boolean
        If Not ValidRowsAndIndex(rows, rowIndex) Then Return False
        rows(rowIndex) = Space(InvoiceBodyBuilder.LineWidth)
        Return True
    End Function

    Public Shared Function Add(rows As IList(Of String), rowIndex As Integer, value As String, ByRef errorMessage As String) As Boolean
        errorMessage = ""
        If Not ValidRowsAndIndex(rows, rowIndex) Then
            errorMessage = "Enter a row letter from A through T."
            Return False
        End If

        Dim input As String = If(value, "")
        If input = "" Then Return True
        If input.StartsWith("=", StringComparison.Ordinal) Then input = " " & input.Substring(1)

        Dim shortcut As String = input.Trim()
        Dim oneLine As String = Nothing
        If OneLineShortcuts.TryGetValue(shortcut, oneLine) Then
            Return WriteLines(rows, rowIndex, {oneLine}, errorMessage)
        End If

        Select Case shortcut.ToUpperInvariant()
            Case "1"
                Return WriteLines(rows, rowIndex, {
                    "INSTALLATION MODEL 737 SERIES",
                    "BOEING COMMERCIAL SEATTLE WASHINGTON"
                }, errorMessage)
            Case "D"
                Return WriteLines(rows, rowIndex, {
                    "Degrease and Impressed for not less than 20",
                    "minutes in a solution of 1 volume of nitric",
                    "acid (sp gr 1.42) and 9 volume of water at",
                    "room temperature. Certs Required"
                }, errorMessage)
            Case "G"
                Return WriteLines(rows, rowIndex, {
                    "Sensitivity Level 2 to the limits of",
                    "PRD-T-0084 GR.B Rev. D."
                }, errorMessage)
            Case "H"
                Return WriteLines(rows, rowIndex, {
                    "Boeing PSD#'S 6-38",
                    "Installation Eligibility 767 Seattle",
                    "Boeing Commercial"
                }, errorMessage)
            Case "8", "9"
                Return WritePsiPreset(rows, shortcut, errorMessage)
        End Select

        If input.Length > InvoiceBodyBuilder.LineWidth Then
            errorMessage = "Line must be 43 characters or less."
            Return False
        End If
        rows(rowIndex) = FixedWidth(input)
        Return True
    End Function

    Private Shared Function WritePsiPreset(rows As IList(Of String), shortcut As String, ByRef errorMessage As String) As Boolean
        Dim common As String() = {
            "A) G.E.: M50TF4-S17  CL-A TO THE LIMIT OF 3",
            "B) G.E.: P3TF2-S26 CL-C TO THE LIMITS OF",
            "   P29TF7-S6 CL-A",
            "C) N.W.L.: ACCEPTANCE CRITERIA BMF5203 G",
            "   CL-A DO NOT ETCH CLEAN AS PART OF FINAL",
            "   PENETRANT INSPECTION.",
            "D) ARKWIN: QCP 1107-1F ACCEPTANCE CRITERIA",
            "   PER MIL-STD-1907-N3 GRADE A",
            "E) BOEING: BAC5423-W / BSS7039 AND PS012-M",
            "   100% AFTER FINAL MACHINING."
        }
        For index As Integer = 0 To common.Length - 1
            rows(index + 4) = FixedWidth(common(index))
        Next
        rows(18) = FixedWidth("(BAC) Processor Vendor Code, 560449")

        Dim finalLines As String() = If(shortcut = "8",
            {"F) MIL-STD-6866-NI TYPE 1 METHOD B", "   SENSITIVITY LEVEL 2 TO LIMITS", "   PRD-T-0085 REV.E GRADE B."},
            {"F) MIL-STD-6866-N2 TYPE 1 METHOD B", "   SENSITIVITY LEVEL 3 TO LIMITS OF 9U9222D", "   PRD-T-0084 REV.E GRADE B.", "ASTM-E-1417-99A    BMF5203 REV G CLASS C"})
        For index As Integer = 0 To finalLines.Length - 1
            rows(index + 14) = FixedWidth(finalLines(index))
        Next
        Return True
    End Function

    Private Shared Function WriteLines(rows As IList(Of String), rowIndex As Integer, values As IEnumerable(Of String), ByRef errorMessage As String) As Boolean
        Dim lines As List(Of String) = values.ToList()
        If rowIndex + lines.Count > InvoiceBodyBuilder.MaximumLines Then
            errorMessage = "NOT ENOUGH ROOM THERE"
            Return False
        End If
        For index As Integer = 0 To lines.Count - 1
            If lines(index).Length > InvoiceBodyBuilder.LineWidth Then
                errorMessage = "Line must be 43 characters or less."
                Return False
            End If
            rows(rowIndex + index) = FixedWidth(lines(index))
        Next
        Return True
    End Function

    Private Shared Function ValidRowsAndIndex(rows As IList(Of String), index As Integer) As Boolean
        Return rows IsNot Nothing AndAlso rows.Count = InvoiceBodyBuilder.MaximumLines AndAlso
            index >= 0 AndAlso index < InvoiceBodyBuilder.MaximumLines
    End Function

    Private Shared Function FixedWidth(value As String) As String
        If value.Length > InvoiceBodyBuilder.LineWidth Then Return value.Substring(0, InvoiceBodyBuilder.LineWidth)
        Return value.PadRight(InvoiceBodyBuilder.LineWidth)
    End Function
End Class

Public NotInheritable Class InvoiceWesternComponentReader
    Private Sub New()
    End Sub

    Public Shared Function ReadAll(filePath As String) As List(Of String)
        If String.IsNullOrWhiteSpace(filePath) Then Throw New ArgumentException("WESTERNC component path is required.", NameOf(filePath))
        If Not File.Exists(filePath) Then Throw New FileNotFoundException("WESTERNC.DAT was not found.", filePath)

        Dim components As New List(Of String)()
        For Each rawLine As String In File.ReadLines(filePath)
            Dim line As String = rawLine.TrimEnd(ChrW(26)).Trim()
            If line = "" Then Continue For
            If line.Length < 2 OrElse line(0) <> """"c OrElse line(line.Length - 1) <> """"c Then
                Throw New InvalidDataException("WESTERNC component record must be quoted.")
            End If
            Dim component As String = line.Substring(1, line.Length - 2).Replace("""""", """")
            If component.Trim() = "" Then Throw New InvalidDataException("WESTERNC component name is required.")
            components.Add(component)
        Next
        Return components
    End Function
End Class

Public NotInheritable Class InvoiceBodyCard
    Public Property CustomerCode As String = ""
    Public Property PartText As String = ""
    Public Property JobRouteNumber As String = ""
    Public Property SerialNumbers As String = ""
    Public Property HasMagnetic As Boolean
    Public Property HasPenetrant As Boolean
    Public Property HasBacProcedure As Boolean
    Public ReadOnly Property Procedures As New List(Of String)()
    Public ReadOnly Property SupplementalLines As New List(Of String)()
End Class

Public NotInheritable Class InvoicePriceListReader
    Private Sub New()
    End Sub

    Public Shared Function ReadAll(filePath As String) As List(Of InvoicePriceListEntry)
        If String.IsNullOrWhiteSpace(filePath) Then Throw New ArgumentException("Price-list path is required.", NameOf(filePath))
        If Not File.Exists(filePath) Then Throw New FileNotFoundException("Customer price list was not found.", filePath)

        Dim entries As New List(Of InvoicePriceListEntry)()
        For Each rawLine As String In File.ReadLines(filePath)
            Dim line As String = rawLine.TrimEnd(ChrW(26))
            If String.IsNullOrWhiteSpace(line) Then Continue For
            entries.Add(ParseLine(line))
        Next
        Return entries
    End Function

    Public Shared Sub Append(filePath As String, entry As InvoicePriceListEntry)
        If String.IsNullOrWhiteSpace(filePath) Then Throw New ArgumentException("Price-list path is required.", NameOf(filePath))
        If entry Is Nothing Then Throw New ArgumentNullException(NameOf(entry))

        Dim line As String = QuoteDos(entry.ProcedureName) & "," &
                             QuoteDos(entry.EffectiveDate) & "," &
                             entry.MinimumCharge.ToString("F4", CultureInfo.InvariantCulture) & "," &
                             entry.Price.ToString("F4", CultureInfo.InvariantCulture) & "," &
                             QuoteDos(entry.PriceType)
        Using stream As New FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.None)
            Using writer As New StreamWriter(stream, Encoding.ASCII)
                writer.WriteLine(line)
            End Using
        End Using
    End Sub

    Private Shared Function QuoteDos(value As String) As String
        Dim quote As String = ChrW(34)
        Return quote & If(value, "").Replace(quote, quote & quote) & quote
    End Function

    Public Shared Function ParseLine(line As String) As InvoicePriceListEntry
        If line Is Nothing Then Throw New ArgumentNullException(NameOf(line))

        Dim fields As List(Of String) = ParseDosFields(line)
        If fields.Count < 5 Then Throw New InvalidDataException("Price-list record must contain five fields.")

        Return New InvoicePriceListEntry With {
            .ProcedureName = fields(0),
            .EffectiveDate = fields(1),
            .MinimumCharge = ParseDecimal(fields(2), "minimum charge"),
            .Price = ParseDecimal(fields(3), "price"),
            .PriceType = fields(4).Trim().ToUpperInvariant()
        }
    End Function

    Private Shared Function ParseDosFields(line As String) As List(Of String)
        Dim fields As New List(Of String)()
        Dim current As New StringBuilder()
        Dim inQuotes As Boolean
        Dim index As Integer

        While index < line.Length
            Dim character As Char = line(index)
            If character = """"c Then
                If inQuotes AndAlso index + 1 < line.Length AndAlso line(index + 1) = """"c Then
                    current.Append(""""c)
                    index += 1
                Else
                    inQuotes = Not inQuotes
                End If
            ElseIf character = ","c AndAlso Not inQuotes Then
                fields.Add(current.ToString().Trim())
                current.Clear()
            Else
                current.Append(character)
            End If
            index += 1
        End While

        If inQuotes Then Throw New InvalidDataException("Price-list record contains an unterminated quote.")
        fields.Add(current.ToString().Trim())
        Return fields
    End Function

    Private Shared Function ParseDecimal(value As String, fieldName As String) As Decimal
        Dim parsed As Decimal
        If Decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, parsed) Then Return parsed
        Throw New InvalidDataException("Price-list " & fieldName & " is not a valid number: " & value)
    End Function
End Class

Public NotInheritable Class InvoiceSpecialPricing
    Private Sub New()
    End Sub

    Public Shared Function Identify(procedureName As String) As InvoiceSpecialProcedureKind
        Dim normalized As String = If(procedureName, "").ToUpperInvariant()
        If normalized.Contains("SALT") Then Return InvoiceSpecialProcedureKind.SaltSpray
        If normalized.Contains("HIGH H") Then Return InvoiceSpecialProcedureKind.HighHumidity
        If normalized.Contains("COPPER SUL") Then Return InvoiceSpecialProcedureKind.CopperSulfate
        Return InvoiceSpecialProcedureKind.None
    End Function

    Public Shared Function SectionField(kind As InvoiceSpecialProcedureKind) As Integer
        Select Case kind
            Case InvoiceSpecialProcedureKind.SaltSpray
                Return 14
            Case InvoiceSpecialProcedureKind.HighHumidity
                Return 19
            Case InvoiceSpecialProcedureKind.CopperSulfate
                Return 17
            Case Else
                Return 0
        End Select
    End Function

    Public Shared Function DisplayName(kind As InvoiceSpecialProcedureKind) As String
        Select Case kind
            Case InvoiceSpecialProcedureKind.SaltSpray
                Return "Salt Spray"
            Case InvoiceSpecialProcedureKind.HighHumidity
                Return "High Humidity"
            Case InvoiceSpecialProcedureKind.CopperSulfate
                Return "Copper Sulfate"
            Case Else
                Return ""
        End Select
    End Function

    Public Shared Function ParsePieceCount(value As String) As Decimal
        If String.IsNullOrWhiteSpace(value) Then Return 0D

        Dim normalized As String = value.Trim().Trim(""""c)
        Dim number As New StringBuilder()
        For Each character As Char In normalized
            If Char.IsDigit(character) OrElse
               ((character = "+"c OrElse character = "-"c) AndAlso number.Length = 0) OrElse
               (character = "."c AndAlso Not number.ToString().Contains("."c)) Then
                number.Append(character)
            ElseIf number.Length > 0 Then
                Exit For
            End If
        Next

        Dim result As Decimal
        If Decimal.TryParse(number.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, result) Then Return result
        Return 0D
    End Function

    Public Shared Function Calculate(entry As InvoicePriceListEntry, pieceCount As Decimal) As InvoicePriceCalculation
        If entry Is Nothing Then Throw New ArgumentNullException(NameOf(entry))
        If pieceCount < 0D Then Throw New ArgumentOutOfRangeException(NameOf(pieceCount))

        Dim amount As Decimal = entry.Price * pieceCount
        Dim usedMinimum As Boolean = entry.MinimumCharge > 0D AndAlso amount <= entry.MinimumCharge
        If usedMinimum Then amount = entry.MinimumCharge

        Return New InvoicePriceCalculation With {
            .BasisQuantity = pieceCount,
            .Amount = amount,
            .BillingUnit = If(usedMinimum, "M/C", "/EA"),
            .UsedMinimumCharge = usedMinimum
        }
    End Function

    Public Shared Function BuildSummary(kind As InvoiceSpecialProcedureKind,
                                        pieceCount As Decimal,
                                        quantityAccepted As Decimal,
                                        quantityRejected As Decimal) As String
        Dim summary As String = DisplayName(kind) & DosNumber(pieceCount) & " pcs  Acc:" &
                                DosNumber(quantityAccepted) & "  Rej:" & DosNumber(quantityRejected)
        Return If(summary.Length < 43, summary.PadRight(43), summary)
    End Function

    Public Shared Function BuildSpecificationSuffix(kind As InvoiceSpecialProcedureKind,
                                                    pieceCount As Decimal,
                                                    quantityAccepted As Decimal,
                                                    quantityRejected As Decimal) As String
        Dim specificationName As String = If(kind = InvoiceSpecialProcedureKind.SaltSpray,
                                             "SALT SPRAY",
                                             DisplayName(kind))
        Return "/" & specificationName & DosNumber(pieceCount) & DosNumber(quantityAccepted) &
               "A" & DosNumber(quantityRejected) & "R"
    End Function

    Private Shared Function DosNumber(value As Decimal) As String
        Dim text As String = value.ToString("0.############################", CultureInfo.InvariantCulture)
        Return If(value >= 0D, " " & text, text)
    End Function
End Class

Public NotInheritable Class InvoicePricingCalculator
    Private Sub New()
    End Sub

    Public Shared Function Calculate(entry As InvoicePriceListEntry,
                                     quantityReceived As Decimal,
                                     weight As Decimal) As InvoicePriceCalculation
        Return Calculate(entry, quantityReceived, quantityReceived, weight)
    End Function

    Public Shared Function Calculate(entry As InvoicePriceListEntry,
                                     quantityReceived As Decimal,
                                     quantityAccepted As Decimal,
                                     weight As Decimal) As InvoicePriceCalculation
        If entry Is Nothing Then Throw New ArgumentNullException(NameOf(entry))
        If quantityReceived < 0D Then Throw New ArgumentOutOfRangeException(NameOf(quantityReceived))
        If quantityAccepted < 0D Then Throw New ArgumentOutOfRangeException(NameOf(quantityAccepted))
        If weight < 0D Then Throw New ArgumentOutOfRangeException(NameOf(weight))

        Dim priceType As String = entry.PriceType.Trim().ToUpperInvariant()
        Dim basis As Decimal
        Select Case priceType
            Case "/EA"
                If entry.ProcedureName.IndexOf("CHEM FILM", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                   entry.ProcedureName.IndexOf("ANODIZE", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    basis = quantityReceived
                Else
                    basis = If(quantityAccepted < 1D, quantityReceived, quantityAccepted)
                End If
            Case "/#"
                basis = weight
            Case Else
                Throw New InvalidDataException("Unsupported Invoice price type: " & entry.PriceType)
        End Select

        Dim amount As Decimal = entry.Price * basis
        Dim usedMinimum As Boolean = entry.MinimumCharge > 0D AndAlso amount <= entry.MinimumCharge
        If usedMinimum Then amount = entry.MinimumCharge

        Return New InvoicePriceCalculation With {
            .BasisQuantity = basis,
            .Amount = amount,
            .BillingUnit = If(usedMinimum, "M/C", priceType),
            .UsedMinimumCharge = usedMinimum
        }
    End Function
End Class
