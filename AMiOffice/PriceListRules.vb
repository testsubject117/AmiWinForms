Option Strict On
Option Explicit On

Imports System.IO
Imports System.Text

''' <summary>
''' DOS Price List (PLIST.ASC) business rules: customer names, procedure names, the standard
''' procedure list (PROCDURE.DAT), REALNAME.DAT registration and DOS-safe appends.
''' No UI, so the rules can be regression tested.
''' </summary>
Public NotInheritable Class PriceListRules
    Private Const DosEofMarker As Byte = &H1A

    Private Sub New()
    End Sub

    ' PLIST.ASC 200-250: first character letter/digit, no spaces or periods.
    ' Existing PRC files also use "&" (58 files) and "-" (2 files) after the first character.
    Public Shared Function ValidateCustomerName(name As String) As String
        If String.IsNullOrEmpty(name) Then Return "Customer name is required."
        If Not IsAsciiLetterOrDigit(name(0)) Then Return "FIRST CHARACTER MUST BE A LETTER OR A NUMBER"
        If name.Contains(" "c) Then Return "PLEASE DON'T USE SPACES"
        If name.Contains("."c) Then Return "PLEASE DON'T USE PERIODS"
        For Each ch As Char In name
            If Not (IsAsciiLetterOrDigit(ch) OrElse ch = "&"c OrElse ch = "-"c) Then
                Return "Customer name may only contain letters, numbers, & and -."
            End If
        Next
        Return Nothing
    End Function

    ' PLIST.ASC 1950-1980: letters, digits and "&" from the real name, first 8 characters.
    Public Shared Function DeriveFileName(realName As String) As String
        Dim sb As New StringBuilder()
        For Each ch As Char In If(realName, "").ToUpperInvariant()
            If IsAsciiLetterOrDigit(ch) OrElse ch = "&"c Then sb.Append(ch)
        Next
        Dim result As String = sb.ToString()
        Return If(result.Length > 8, result.Substring(0, 8), result)
    End Function

    ' PLIST.ASC 690-760. Returns the final procedure name, or Nothing with errorMessage set.
    Public Shared Function ResolveProcedureName(input As String, previousProcedure As String, ByRef errorMessage As String) As String
        errorMessage = Nothing
        Dim pn As String = If(input, "").Trim().ToUpperInvariant()
        Dim previous As String = If(previousProcedure, "")

        If pn.Length = 0 Then
            errorMessage = "Enter a procedure name."
            Return Nothing
        End If
        If pn.Contains(""""c) Then
            errorMessage = "Please Dont Use Quotes!"
            Return Nothing
        End If
        If pn.Contains("--") Then
            errorMessage = "Please don't use double dashes in the procedure name."
            Return Nothing
        End If
        If pn(0) = "-"c Then
            If previous.Length = 0 Then
                errorMessage = "There is no previous procedure to continue."
                Return Nothing
            End If
            Dim dash As Integer = previous.IndexOf("-"c)
            pn = If(dash >= 0, previous.Substring(0, dash), previous) & pn
        End If
        If pn.Length > 27 Then
            errorMessage = "Procedure name cannot exceed 27 characters."
            Return Nothing
        End If
        If pn(0) <> "%"c Then
            If String.CompareOrdinal(pn, "[") > 0 OrElse String.CompareOrdinal(pn, "A") < 0 Then
                errorMessage = "Procedure name must start with a letter or %."
                Return Nothing
            End If
        End If
        Return pn
    End Function

    ' PLIST.ASC 901-930: with a dash the part before it must match a standard name exactly;
    ' otherwise the name must contain a standard name.
    Public Shared Function IsStandardProcedure(procedureName As String, standards As IEnumerable(Of String)) As Boolean
        If String.IsNullOrEmpty(procedureName) OrElse standards Is Nothing Then Return False
        Dim dash As Integer = procedureName.IndexOf("-"c)
        If dash >= 0 Then
            Dim core As String = procedureName.Substring(0, dash)
            For Each std As String In standards
                If String.Equals(std, core, StringComparison.Ordinal) Then Return True
            Next
            Return False
        End If
        For Each std As String In standards
            If std.Length > 0 AndAlso procedureName.Contains(std) Then Return True
        Next
        Return False
    End Function

    ' DOS adds only the name before the first dash to the standard list (PLIST.ASC 920, 940, 1020).
    Public Shared Function StandardCoreName(procedureName As String) As String
        Dim dash As Integer = procedureName.IndexOf("-"c)
        Return If(dash >= 0, procedureName.Substring(0, dash), procedureName)
    End Function

    Public Shared Function LoadStandardProcedures(dataDir As String) As List(Of String)
        Dim result As New List(Of String)()
        Dim path As String = System.IO.Path.Combine(dataDir, "PROCDURE.DAT")
        If Not File.Exists(path) Then Return result
        For Each line As String In File.ReadAllLines(path, Encoding.Latin1)
            Dim name As String = line.Replace(ChrW(&H1A), "").Trim().Trim(""""c).ToUpperInvariant()
            If name.Length > 0 Then result.Add(name)
        Next
        Return result
    End Function

    Public Shared Sub AppendStandardProcedure(dataDir As String, procedureName As String)
        AppendDosLines(System.IO.Path.Combine(dataDir, "PROCDURE.DAT"), {StandardCoreName(procedureName)})
    End Sub

    ' DOS sequential files end with a Ctrl-Z marker. Appending after it would hide the new lines
    ' from DOS, so remove the marker, append, and restore it.
    Public Shared Sub AppendDosLines(path As String, lines As IEnumerable(Of String))
        Dim existing As Byte() = If(File.Exists(path), File.ReadAllBytes(path), New Byte() {})
        Dim hadMarker As Boolean = existing.Length > 0 AndAlso existing(existing.Length - 1) = DosEofMarker
        Dim keep As Integer = If(hadMarker, existing.Length - 1, existing.Length)

        Using fs As New FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None)
            fs.Write(existing, 0, keep)
            If keep > 0 AndAlso existing(keep - 1) <> 10 Then
                fs.Write(New Byte() {13, 10}, 0, 2)
            End If
            For Each line As String In lines
                Dim bytes As Byte() = Encoding.Latin1.GetBytes(line & vbCrLf)
                fs.Write(bytes, 0, bytes.Length)
            Next
            If hadMarker Then fs.WriteByte(DosEofMarker)
        End Using
    End Sub

    ' PLIST.ASC 2040-2060: REALNAME.DAT gets the filename and real name, CUSTOMER.PLS the current customer.
    Public Shared Sub RegisterNewCustomer(dataDir As String, customerName As String, realName As String)
        AppendDosLines(System.IO.Path.Combine(dataDir, "REALNAME.DAT"),
                       {Quote(customerName & ".PRC"), Quote(realName)})
        SaveLastCustomer(dataDir, customerName)
    End Sub

    ' CUSTOMER.PLS is "NAME", CRLF, Ctrl-Z. String.Trim does not remove Ctrl-Z, so strip it explicitly.
    Public Shared Function ReadLastCustomer(dataDir As String) As String
        Dim path As String = System.IO.Path.Combine(dataDir, "CUSTOMER.PLS")
        If Not File.Exists(path) Then Return ""
        Dim text As String = Encoding.Latin1.GetString(File.ReadAllBytes(path))
        Dim firstLine As String = text.Split({vbCr, vbLf, ChrW(&H1A)}, StringSplitOptions.None)(0)
        Return firstLine.Trim().Trim(""""c).Trim()
    End Function

    Public Shared Sub SaveLastCustomer(dataDir As String, customerName As String)
        File.WriteAllText(System.IO.Path.Combine(dataDir, "CUSTOMER.PLS"), Quote(customerName) & vbCrLf & ChrW(&H1A), Encoding.Latin1)
    End Sub

    Public Shared Function FormatPriceListRecord(procedureName As String, effectiveDate As String,
                                                 minCharge As Decimal, price As Decimal, priceType As String) As String
        Return Quote(procedureName) & "," & Quote(effectiveDate) & "," &
               FormatDosNumber(minCharge) & "," & FormatDosNumber(price) & "," & Quote(priceType)
    End Function

    ' PLIST.ASC 3060-3080 (option K): price = price + price * percent / 100, minimum charge unchanged,
    ' effective date set to today. Returns the record count, or -1 (file untouched) if any line is unreadable.
    Public Shared Function IncreasePrices(prcPath As String, percent As Decimal, dateText As String) As Integer
        Return RewriteRecords(prcPath, True,
            Function(rec)
                rec.DateText = dateText
                rec.Price = rec.Price + rec.Price * (percent / 100D)
                Return True
            End Function)
    End Function

    ' PLIST.ASC 4990-5010 (option T): every record whose name contains the procedure text and whose
    ' minimum charge is above 0 gets the new minimum charge and today's date. Returns the number of
    ' records changed (file only rewritten when at least one changed), or -1 if unreadable.
    Public Shared Function ChangeMinCharge(prcPath As String, procedureText As String, newMinCharge As Decimal, dateText As String) As Integer
        Return RewriteRecords(prcPath, False,
            Function(rec)
                If rec.MinCharge > 0 AndAlso rec.Name.IndexOf(procedureText, StringComparison.OrdinalIgnoreCase) >= 0 Then
                    rec.MinCharge = newMinCharge
                    rec.DateText = dateText
                    Return True
                End If
                Return False
            End Function)
    End Function

    Private NotInheritable Class PrcRecord
        Public Name As String
        Public DateText As String
        Public MinCharge As Decimal
        Public Price As Decimal
        Public PriceType As String
    End Class

    ' Reads every record (culture independent), applies edit, and writes the file back in DOS format with
    ' its Ctrl-Z marker. The file is not touched if any line is unreadable or (when writeWhenUnchanged is
    ' False) nothing changed. Returns the number of records edited, or -1 when refused.
    Private Shared Function RewriteRecords(prcPath As String, writeWhenUnchanged As Boolean, edit As Func(Of PrcRecord, Boolean)) As Integer
        If Not File.Exists(prcPath) Then Return -1
        Dim existing As Byte() = File.ReadAllBytes(prcPath)
        Dim hadMarker As Boolean = existing.Length > 0 AndAlso existing(existing.Length - 1) = DosEofMarker
        Dim text As String = Encoding.Latin1.GetString(existing, 0, If(hadMarker, existing.Length - 1, existing.Length))

        Dim output As New StringBuilder()
        Dim edited As Integer = 0
        For Each line As String In text.Split({vbCrLf, vbLf}, StringSplitOptions.None)
            If String.IsNullOrWhiteSpace(line) Then Continue For
            Dim fields As List(Of String) = SplitWriteLine(line)
            Dim rec As New PrcRecord()
            If fields.Count < 5 OrElse
               Not Decimal.TryParse(fields(2), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, rec.MinCharge) OrElse
               Not Decimal.TryParse(fields(3), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, rec.Price) Then
                Return -1
            End If
            rec.Name = fields(0)
            rec.DateText = fields(1)
            rec.PriceType = fields(4)
            If edit(rec) Then edited += 1
            output.Append(FormatPriceListRecord(rec.Name, rec.DateText, rec.MinCharge, rec.Price, rec.PriceType)).Append(vbCrLf)
        Next

        If edited = 0 AndAlso Not writeWhenUnchanged Then Return 0

        Dim bytes As New List(Of Byte)(Encoding.Latin1.GetBytes(output.ToString()))
        If hadMarker Then bytes.Add(DosEofMarker)
        Dim tempPath As String = prcPath & ".TMP"
        File.WriteAllBytes(tempPath, bytes.ToArray())
        File.Move(tempPath, prcPath, True)
        Return edited
    End Function

    Private Shared Function SplitWriteLine(line As String) As List(Of String)
        Dim fields As New List(Of String)()
        Dim current As New StringBuilder()
        Dim inQuotes As Boolean = False
        For Each c As Char In line
            If c = """"c Then
                inQuotes = Not inQuotes
            ElseIf c = ","c AndAlso Not inQuotes Then
                fields.Add(current.ToString().Trim())
                current.Clear()
            Else
                current.Append(c)
            End If
        Next
        fields.Add(current.ToString().Trim())
        Return fields
    End Function

    ' GW-BASIC WRITE# style: no trailing zeros and no leading zero (.25, 55, 0).
    Public Shared Function FormatDosNumber(value As Decimal) As String
        Dim s As String = value.ToString("0.######", Globalization.CultureInfo.InvariantCulture)
        If s.StartsWith("0.", StringComparison.Ordinal) Then s = s.Substring(1)
        Return s
    End Function

    Private Shared Function Quote(value As String) As String
        Return """" & value & """"
    End Function

    Private Shared Function IsAsciiLetterOrDigit(ch As Char) As Boolean
        Return (ch >= "0"c AndAlso ch <= "9"c) OrElse (ch >= "A"c AndAlso ch <= "Z"c) OrElse (ch >= "a"c AndAlso ch <= "z"c)
    End Function
End Class
