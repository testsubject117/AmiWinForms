Option Strict On
Option Explicit On

Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.ExceptionServices
Imports System.Windows.Forms
Imports Microsoft.VisualBasic.FileIO

Module Program
    Private checks As Integer
    Private Const PrivateInstance As BindingFlags = BindingFlags.NonPublic Or BindingFlags.Instance

    <STAThread>
    Public Sub Main(args As String())
        Dim originalCulture = CultureInfo.CurrentCulture
        Try
            For Each culture In {"en-US", "fr-FR"}
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture)
                RunFixtures()
            Next
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US")
            If args.Length = 3 Then
                RunSnapshot(args(0), args(1), args(2))
            ElseIf args.Length <> 0 Then
                Throw New ArgumentException("Supply either no arguments, or journal path, REALNAME.DAT path, and original detail CSV path.")
            End If
            Console.WriteLine($"PASS: {checks} regression checks. No source data, exports, or production files were written.")
        Finally
            CultureInfo.CurrentCulture = originalCulture
        End Try
    End Sub

    Private Sub Check(condition As Boolean, message As String)
        If Not condition Then Throw New InvalidOperationException("FAILED: " & message)
        checks += 1
    End Sub

    Private Function Field(Of T As Class)(form As FormMiscInvoiceRegister, name As String) As T
        Dim fieldInfo = GetType(FormMiscInvoiceRegister).GetField(name, PrivateInstance)
        If fieldInfo IsNot Nothing Then Return DirectCast(fieldInfo.GetValue(form), T)
        Dim propertyInfo = GetType(FormMiscInvoiceRegister).GetProperty(name, PrivateInstance)
        If propertyInfo Is Nothing Then Throw New MissingMemberException(GetType(FormMiscInvoiceRegister).FullName, name)
        Return DirectCast(propertyInfo.GetValue(form), T)
    End Function

    Private Function Invoke(form As FormMiscInvoiceRegister, name As String, ParamArray args As Object()) As Object
        Try
            Return GetType(FormMiscInvoiceRegister).GetMethod(name, PrivateInstance).Invoke(form, args)
        Catch ex As TargetInvocationException When ex.InnerException IsNot Nothing
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw()
            Throw
        End Try
    End Function

    Private Sub SetRange(form As FormMiscInvoiceRegister)
        Field(Of DateTimePicker)(form, "dtpFrom").Value = New Date(2021, 1, 1)
        Field(Of DateTimePicker)(form, "dtpTo").Value = New Date(2026, 9, 16)
    End Sub

    Private Function Entry(number As Long, dateText As String, customer As String, description As String, amount As Decimal) As JournalEntry
        Return New JournalEntry With {
            .InvoiceNumber = number, .DateString = dateText, .CustomerName = customer,
            .PoNumber = "000123", .ProcedureName = description, .amount = amount
        }
    End Function

    Private Function ReadCsv(reader As TextReader) As List(Of String())
        Dim rows As New List(Of String())()
        Using parser As New TextFieldParser(reader)
            parser.SetDelimiters(",")
            parser.HasFieldsEnclosedInQuotes = True
            parser.TrimWhiteSpace = False
            While Not parser.EndOfData
                rows.Add(parser.ReadFields())
            End While
        End Using
        Return rows
    End Function

    Private Function ExportRows(form As FormMiscInvoiceRegister) As List(Of String())
        Using writer As New StringWriter(CultureInfo.InvariantCulture)
            Invoke(form, "WriteCsv", writer)
            Return ReadCsv(New StringReader(writer.ToString()))
        End Using
    End Function

    Private Sub RunFixtures()
        Dim entries As New List(Of JournalEntry) From {
            Entry(1000, "01-04-2021", "CODEA", "CLEAN", 101.405D),
            Entry(1000, "01-04-2021", "CODEA", "Wash,""clean""" & vbCr & "next", 113.3392D),
            Entry(1000, "01-04-2021", "CODEA", "MAG", 0D),
            Entry(1000, "01-04-2021", "CODEA", "MAG", 0D),
            Entry(1001, "08-31-2026", "SPENCERA", "PENE", 5D),
            Entry(999, "12-31-2020", "CODEA", "BEFORE", 900D),
            Entry(1002, "09-17-2026", "CODEA", "AFTER", 900D)
        }
        Dim names As New List(Of ActualCustomerNamesService.ActualCustomerNameEntry) From {
            New ActualCustomerNamesService.ActualCustomerNameEntry With {.CompanyCode = "codea.PRC", .ActualName = "Acme, ""Test"""},
            New ActualCustomerNamesService.ActualCustomerNameEntry With {.CompanyCode = "CODEA.PRC", .ActualName = "Acme, ""Test"""}
        }
        Using form As New FormMiscInvoiceRegister()
            SetRange(form)
            Invoke(form, "SetReportData", entries, names)
            Check(Field(Of Button)(form, "btnExport").Enabled, "Nonempty data enables export.")
            Dim rows = ExportRows(form)
            Check(rows.Count = 6, "Exactly five transactions plus one header, without a total row.")
            Check(rows(0).SequenceEqual({"Invoice #", "Date", "Customer Code", "Customer Name", "PO #", "Description", "Amount"}), "Seven correctly named detail fields.")
            Check(rows.Skip(1).All(Function(r) r.Length = 7), "All detail rows retain the correct number of fields.")
            Check(rows(1)(3) = "Acme, ""Test""", "Case-insensitive PRC lookup and CSV quote/comma escaping.")
            Check(rows(2)(5) = "Wash,""clean""" & vbCr & "next", "Embedded carriage return and quotes round-trip in CSV.")
            Check(rows(1)(4) = "000123", "Source PO text and leading zeros are preserved in the CSV.")
            Check(rows(1)(6) = "101.41" AndAlso rows(2)(6) = "113.34", "Explicit original midpoint rounding and invariant decimal point.")
            Check(rows.Skip(1).Count(Function(r) r(6) = "0.00") = 2, "Both repeated zero-dollar occurrences are preserved.")
            Check(rows(5)(2) = "SPENCERA" AndAlso rows(5)(3) = "", "Unmapped name is blank without altering its original code.")
            Check(entries(0).Amount = 101.405D AndAlso entries(1).Amount = 113.3392D, "Source precision is never changed.")
            Check(rows.Skip(1).Sum(Function(r) Decimal.Parse(r(6), CultureInfo.InvariantCulture)) = 219.75D, "Rounded exported detail sum is correct.")
            Dim summary = CStr(Invoke(form, "ReportSummary"))
            Check(summary.Contains("5 journal rows") AndAlso summary.Contains("2 distinct invoice numbers"), "Row and unique-invoice counts are distinct.")
            Check(summary.Contains("01/04/2021 - 08/31/2026"), "Summary reports actual transaction coverage, not the requested upper bound.")
            Check(summary.Contains(219.7442D.ToString("C2")) AndAlso summary.Contains(219.75D.ToString("C2")) AndAlso summary.Contains(0.01D.ToString("C2")), "Both totals and one-cent difference are disclosed.")
            Check(summary.Contains("SPENCERA"), "Unmapped customer is explicitly flagged.")
            Dim notes = CStr(Invoke(form, "ExportNotes", "Detail"))
            Check(notes.Contains("219.7442") AndAlso notes.Contains("No balancing adjustment is inserted."), "Validation notes preserve source precision and explain rounding.")
            Check(notes.Contains("Description is the journal procedure name") AndAlso notes.Contains("not verified historical invoice-time names"), "Field semantics and snapshot-name limitation are disclosed.")
            Field(Of RadioButton)(form, "rbCustDetail").Checked = True
            rows = ExportRows(form)
            Check(rows.Count = 6 AndAlso rows.Skip(1).All(Function(r) r(0) = "1000" OrElse r(0) = "1001"), "Customer Detail excludes bands, subtotals, and grand total.")
            Field(Of RadioButton)(form, "rbCustomer").Checked = True
            rows = ExportRows(form)
            Check(rows.Count = 3 AndAlso rows(0).Length = 4, "By Customer retains one summary per customer and full names, without grand total.")
            Check(rows(0)(2) = "# Journal Rows" AndAlso rows.Skip(1).Sum(Function(r) Integer.Parse(r(2), CultureInfo.InvariantCulture)) = 5, "Grouped counts accurately identify journal rows.")
            Field(Of RadioButton)(form, "rbYear").Checked = True
            rows = ExportRows(form)
            Check(rows.Count = 3 AndAlso rows(0).Length = 3 AndAlso rows(0)(1) = "# Journal Rows", "By Year retains summaries without a grand-total transaction.")
            Field(Of DateTimePicker)(form, "dtpFrom").Value = New Date(2022, 1, 1)
            Check(Not Field(Of Button)(form, "btnExport").Enabled AndAlso Not Field(Of Button)(form, "btnPrint").Enabled, "Changing dates invalidates both export and printing.")
            Check(Field(Of DataGridView)(form, "grid").Rows.Count = 0, "Date changes clear stale grid rows.")
            Dim rejected As Boolean = False
            Try
                ExportRows(form)
            Catch ex As InvalidOperationException
                rejected = True
            End Try
            Check(rejected, "Stale data cannot be exported through the writer either.")
            SetRange(form)
            Field(Of RadioButton)(form, "rbDetail").Checked = True
            Invoke(form, "SetReportData", New List(Of JournalEntry)(), names)
            Check(Not Field(Of Button)(form, "btnExport").Enabled AndAlso CStr(Invoke(form, "ReportSummary")).StartsWith("No journal rows"), "Empty filtered results do not enable export.")
            names.Add(New ActualCustomerNamesService.ActualCustomerNameEntry With {.CompanyCode = "CODEA.PRC", .ActualName = "Conflicting Company"})
            Invoke(form, "SetReportData", entries, names)
            rows = ExportRows(form)
            Check(rows.Skip(1).All(Function(r) r(3) = ""), "Conflicting name mappings are not guessed.")
            Check(CStr(Invoke(form, "ReportSummary")).Contains("Unmapped/conflicting customer codes (2): CODEA, SPENCERA"), "All ambiguous and missing names are flagged.")
        End Using
        Console.WriteLine("Fixture checks passed for " & CultureInfo.CurrentCulture.Name)
    End Sub

    Private Sub RunSnapshot(journalPath As String, namesPath As String, baselineCsvPath As String)
        Dim records = JournalCurReader.ReadAllRecords(journalPath)
        Dim names = New ActualCustomerNamesService(namesPath).LoadEntries()
        Dim baseline As List(Of String())
        Using reader As New StreamReader(baselineCsvPath)
            baseline = ReadCsv(reader)
        End Using
        Dim sourceRows = baseline.Skip(1).Where(Function(r) r(0) <> "GRAND TOTAL").ToList()
        Using form As New FormMiscInvoiceRegister()
            SetRange(form)
            Invoke(form, "SetReportData", records, names)
            Dim rows = ExportRows(form)
            Check(rows.Count = 145276 AndAlso sourceRows.Count = 145275, "Accepted snapshot exports all 145,275 detail rows with one header and no grand total.")
            Dim fieldMismatch As Boolean = False
            For i = 0 To sourceRows.Count - 1
                Dim oldRow = sourceRows(i)
                Dim newRow = rows(i + 1)
                If newRow.Length <> 7 OrElse newRow(0) <> oldRow(0) OrElse newRow(1) <> oldRow(1) OrElse newRow(2) <> oldRow(2) OrElse
                    newRow(4) <> oldRow(3) OrElse newRow(5) <> oldRow(4) OrElse
                    Decimal.Parse(newRow(6), CultureInfo.InvariantCulture) <> Decimal.Parse(oldRow(5), CultureInfo.InvariantCulture) Then
                    fieldMismatch = True
                    Exit For
                End If
            Next
            Check(Not fieldMismatch, "Every original exported transaction field, amount, and duplicate occurrence is preserved.")
            Check(rows.Skip(1).Select(Function(r) r(0)).Distinct().Count() = 56219, "56,219 distinct invoice numbers.")
            Check(rows.Skip(1).Count(Function(r) Decimal.Parse(r(6), CultureInfo.InvariantCulture) = 0D) = 27663, "All 27,663 zero-dollar rows remain.")
            Check(rows.Skip(1).Sum(Function(r) Decimal.Parse(r(6), CultureInfo.InvariantCulture)) = 24707178.71D, "Exported detail still sums to 24,707,178.71.")
            Check(rows.Skip(1).Where(Function(r) r(2) <> "SPENCERA").All(Function(r) r(3) <> ""), "All other customer codes have names.")
            Check(rows.Skip(1).Where(Function(r) r(2) = "SPENCERA").Any() AndAlso rows.Skip(1).Where(Function(r) r(2) = "SPENCERA").All(Function(r) r(3) = ""), "SPENCERA remains the explicitly unmapped customer.")
            Dim summary = CStr(Invoke(form, "ReportSummary"))
            Check(summary.Contains("01/04/2021 - 08/31/2026") AndAlso summary.Contains("$24,707,178.70") AndAlso summary.Contains("$24,707,178.71") AndAlso summary.Contains("$0.01"), "Accepted-snapshot cutoff and rounding reconciliation are accurate.")
            Console.WriteLine(summary)
        End Using
    End Sub
End Module
