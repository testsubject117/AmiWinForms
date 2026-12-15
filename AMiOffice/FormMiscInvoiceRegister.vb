Option Strict Off
Option Explicit On

Imports System
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Windows.Forms

' Matt Sprague Request #1 — Invoice Register
' View modes: Detail | By Customer | By Year
Public Class FormMiscInvoiceRegister
    Inherits Form

    Private WithEvents btnLoad As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnClose As New Button()
    Private _printRowIndex As Integer
    Private WithEvents dtpFrom As New DateTimePicker()
    Private WithEvents dtpTo As New DateTimePicker()
    Private WithEvents grid As New DataGridView()
    Private WithEvents rbDetail As New RadioButton()
    Private WithEvents rbCustomer As New RadioButton()
    Private WithEvents rbCustDetail As New RadioButton()
    Private WithEvents rbYear As New RadioButton()
    Private lblStatus As New Label()

    Private _filtered As List(Of JournalEntryEx)
    Private _customerNames As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private _missingCustomerCodes As String() = {}

    Private Class JournalEntryEx
        Public Property Entry As JournalEntry
        Public Property ParsedDate As DateTime
    End Class

    Public Sub New()
        Me.Text = "Invoice Register"
        Me.Size = New Size(1100, 720)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = Color.Black
        Me.ForeColor = Color.Yellow
        Me.Font = New Font("Segoe UI", 10, FontStyle.Regular)
        Me.MinimizeBox = False
        Me.MaximizeBox = False
        Me.KeyPreview = True
        BuildUI()
    End Sub

    Private Sub BuildUI()
        Dim lblTitle As New Label() With {
            .Text = "INVOICE REGISTER",
            .Font = New Font("Segoe UI", 14, FontStyle.Bold),
            .ForeColor = Color.Yellow, .BackColor = Color.Black,
            .AutoSize = True, .Location = New Point(12, 10)
        }
        Dim lblFrom As New Label() With {.Text = "From:", .ForeColor = Color.White, .BackColor = Color.Black, .AutoSize = True, .Location = New Point(12, 52)}
        dtpFrom.Location = New Point(60, 48) : dtpFrom.Width = 130 : dtpFrom.Format = DateTimePickerFormat.Short : dtpFrom.Value = New DateTime(2021, 1, 1)
        Dim lblTo As New Label() With {.Text = "To:", .ForeColor = Color.White, .BackColor = Color.Black, .AutoSize = True, .Location = New Point(205, 52)}
        dtpTo.Location = New Point(230, 48) : dtpTo.Width = 130 : dtpTo.Format = DateTimePickerFormat.Short : dtpTo.Value = DateTime.Today

        btnLoad.Text = "Load" : btnLoad.Location = New Point(375, 46) : btnLoad.Size = New Size(80, 30)
        StyleBtn(btnLoad)

        btnExport.Text = "Export CSV" : btnExport.Location = New Point(465, 46) : btnExport.Size = New Size(105, 30)
        StyleBtn(btnExport)
        btnExport.Enabled = False
        btnPrint.Enabled = False

        btnPrint.Text = "Print" : btnPrint.Location = New Point(580, 46) : btnPrint.Size = New Size(80, 30)
        StyleBtn(btnPrint)
        btnPrint.Enabled = False

        btnClose.Text = "Close" : btnClose.Location = New Point(670, 46) : btnClose.Size = New Size(80, 30)
        StyleBtn(btnClose)

        Dim lblView As New Label() With {.Text = "View:", .ForeColor = Color.White, .BackColor = Color.Black, .AutoSize = True, .Location = New Point(12, 82)}
        StyleRadio(rbDetail, "Detail", New Point(60, 78), True)
        StyleRadio(rbCustomer, "By Customer", New Point(140, 78), False)
        StyleRadio(rbCustDetail, "Customer Detail", New Point(260, 78), False)
        StyleRadio(rbYear, "By Year", New Point(400, 78), False)

        lblStatus.Text = "Select date range and click Load."
        lblStatus.ForeColor = Color.Cyan : lblStatus.BackColor = Color.Black
        lblStatus.AutoSize = False : lblStatus.Location = New Point(12, 104)
        lblStatus.Size = New Size(Me.ClientSize.Width - 24, 68)
        lblStatus.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right

        ConfigureGrid()
        grid.Location = New Point(12, 178)
        grid.Size = New Size(Me.ClientSize.Width - 24, Me.ClientSize.Height - 190)
        grid.Anchor = AnchorStyles.Top Or AnchorStyles.Bottom Or AnchorStyles.Left Or AnchorStyles.Right
        SetDetailColumns()

        Me.Controls.AddRange({lblTitle, lblFrom, dtpFrom, lblTo, dtpTo,
                               btnLoad, btnExport, btnPrint, btnClose,
                               lblView, rbDetail, rbCustomer, rbCustDetail, rbYear,
                               lblStatus, grid})
    End Sub

    Private Shared Sub StyleBtn(btn As Button)
        btn.UseVisualStyleBackColor = False
        btn.BackColor = Color.LightGray
        btn.ForeColor = Color.Black
        btn.FlatStyle = FlatStyle.Flat
        btn.Font = New Font("Consolas", 10, FontStyle.Bold)
        btn.TextAlign = ContentAlignment.MiddleCenter
    End Sub

    Private Sub StyleRadio(rb As RadioButton, txt As String, loc As Point, checked As Boolean)
        rb.Text = txt : rb.Location = loc : rb.AutoSize = True
        rb.ForeColor = Color.White : rb.BackColor = Color.Black : rb.Checked = checked
    End Sub

    Private Sub ConfigureGrid()
        grid.BackgroundColor = Color.Black : grid.ForeColor = Color.White : grid.GridColor = Color.DimGray
        grid.DefaultCellStyle.BackColor = Color.Black : grid.DefaultCellStyle.ForeColor = Color.White
        grid.DefaultCellStyle.SelectionBackColor = Color.DarkSlateGray : grid.DefaultCellStyle.SelectionForeColor = Color.White
        grid.DefaultCellStyle.Font = New Font("Courier New", 9)
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(40, 40, 40)
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.Yellow
        grid.ColumnHeadersDefaultCellStyle.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        grid.EnableHeadersVisualStyles = False
        grid.ReadOnly = True : grid.AllowUserToAddRows = False : grid.AllowUserToDeleteRows = False
        grid.AllowUserToResizeRows = False : grid.RowHeadersVisible = False
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
        grid.ScrollBars = ScrollBars.Both
        AddHandler grid.CellPainting, AddressOf Grid_CellPainting
    End Sub

    Private Sub Grid_CellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs)
        If e.RowIndex < 0 Then Return
        Dim row = grid.Rows(e.RowIndex)
        If row.Tag IsNot Nothing AndAlso row.Tag.ToString() = "yearband" Then
            e.Paint(e.CellBounds, DataGridViewPaintParts.All)
            Using pen As New Pen(Color.FromArgb(0, 180, 0), 2)
                Dim r = e.CellBounds
                ' top border on first painted cell, bottom always, left on first col, right on last col
                If e.ColumnIndex = 0 Then
                    e.Graphics.DrawLine(pen, r.Left, r.Top, r.Left, r.Bottom - 1)
                End If
                If e.ColumnIndex = grid.Columns.Count - 1 Then
                    e.Graphics.DrawLine(pen, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1)
                End If
                e.Graphics.DrawLine(pen, r.Left, r.Top, r.Right, r.Top)
                e.Graphics.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1)
            End Using
            e.Handled = True
        End If
    End Sub

    Private Sub SetDetailColumns()
        grid.Columns.Clear()
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colInvNum", .HeaderText = "Invoice #", .Width = 85})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colDate", .HeaderText = "Date", .Width = 100})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colCustomer", .HeaderText = "Customer Code", .Width = 120})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colCustomerName", .HeaderText = "Customer Name", .Width = 210})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colPO", .HeaderText = "PO #", .Width = 110})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colDesc", .HeaderText = "Description", .Width = 190})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colAmount", .HeaderText = "Amount", .Width = 110,
            .DefaultCellStyle = New DataGridViewCellStyle() With {.Alignment = DataGridViewContentAlignment.MiddleRight}})
    End Sub

    Private Sub SetGroupColumns(groupHeader As String, Optional includeCustomerName As Boolean = False)
        grid.Columns.Clear()
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colGroup", .HeaderText = groupHeader, .Width = If(includeCustomerName, 150, 420)})
        If includeCustomerName Then
            grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colCustomerName", .HeaderText = "Customer Name", .Width = 350})
        End If
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colCount", .HeaderText = "# Journal Rows", .Width = 130,
            .DefaultCellStyle = New DataGridViewCellStyle() With {.Alignment = DataGridViewContentAlignment.MiddleRight}})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "colTotal", .HeaderText = "Total Amount", .Width = 150,
            .DefaultCellStyle = New DataGridViewCellStyle() With {.Alignment = DataGridViewContentAlignment.MiddleRight}})
    End Sub

    Private Sub btnLoad_Click(sender As Object, e As EventArgs) Handles btnLoad.Click
        ClearReport()
        Cursor = Cursors.WaitCursor
        Try
            If dtpFrom.Value.Date > dtpTo.Value.Date Then Throw New ArgumentException("From must not be later than To.")
            lblStatus.Text = "Loading JOURNAL.CUR ..." : Application.DoEvents()
            If Not File.Exists(LegacyDataPaths.JournalCur) Then Throw New FileNotFoundException("The journal is unavailable. Check the VM share.", LegacyDataPaths.JournalCur)
            Dim namePath = Path.Combine(LegacyDataPaths.BaseDataDir, "REALNAME.DAT")
            If Not File.Exists(namePath) Then Throw New FileNotFoundException("The customer-name lookup is unavailable.", namePath)
            Dim allRecords = JournalCurReader.ReadAllRecords(LegacyDataPaths.JournalCur)
            Dim names = New ActualCustomerNamesService(namePath).LoadEntries()
            SetReportData(allRecords, names)
        Catch ex As Exception
            ClearReport()
            lblStatus.Text = "Load failed. No report is available for export."
            MessageBox.Show("Error loading: " & ex.Message, "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub ClearReport()
        _filtered = Nothing
        _customerNames.Clear()
        _missingCustomerCodes = {}
        grid.Rows.Clear()
        btnExport.Enabled = False
        btnPrint.Enabled = False
    End Sub

    Private Sub DateRangeChanged(sender As Object, e As EventArgs) Handles dtpFrom.ValueChanged, dtpTo.ValueChanged
        ClearReport()
        lblStatus.Text = "Select date range and click Load."
    End Sub

    Private Sub SetReportData(records As IEnumerable(Of JournalEntry), names As IEnumerable(Of ActualCustomerNamesService.ActualCustomerNameEntry))
        ClearReport()
        Dim fromDate = dtpFrom.Value.Date : Dim toDate = dtpTo.Value.Date
        If fromDate > toDate Then Throw New ArgumentException("From must not be later than To.")
        For Each g In names.Where(Function(n) Not String.IsNullOrWhiteSpace(n.CompanyCode)).
            GroupBy(Function(n) Path.GetFileNameWithoutExtension(n.CompanyCode.Trim()), StringComparer.OrdinalIgnoreCase)
            Dim actualNames = g.Select(Function(n) n.ActualName.Trim()).Where(Function(n) n <> "").Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            If actualNames.Length = 1 Then _customerNames(g.Key) = actualNames(0)
        Next
        _filtered = records.
            Select(Function(r) New JournalEntryEx With {.Entry = r, .ParsedDate = JournalCurReader.ParseDosDate(r.DateString)}).
            Where(Function(x) x.ParsedDate >= fromDate AndAlso x.ParsedDate <= toDate).
            OrderBy(Function(x) x.ParsedDate).ThenBy(Function(x) x.Entry.InvoiceNumber).ToList()
        _missingCustomerCodes = _filtered.Select(Function(x) x.Entry.CustomerName.Trim()).
            Where(Function(code) Not _customerNames.ContainsKey(code)).Distinct(StringComparer.OrdinalIgnoreCase).
            OrderBy(Function(code) code, StringComparer.OrdinalIgnoreCase).ToArray()
        RefreshView()
        btnExport.Enabled = _filtered.Count > 0
        btnPrint.Enabled = _filtered.Count > 0
    End Sub

    Private Function GetCustomerName(code As String) As String
        Dim name As String = ""
        _customerNames.TryGetValue(code.Trim(), name)
        Return If(name, "")
    End Function

    Private Shared Function RoundedLineAmount(amount As Decimal) As Decimal
        Return Decimal.Round(amount, 2, MidpointRounding.AwayFromZero)
    End Function

    Private Function ReportSummary() As String
        If _filtered Is Nothing OrElse _filtered.Count = 0 Then Return "No journal rows in the selected date range."
        Dim sourceTotal = _filtered.Sum(Function(x) x.Entry.Amount)
        Dim roundedTotal = _filtered.Sum(Function(x) RoundedLineAmount(x.Entry.Amount))
        Dim invoiceCount = _filtered.Select(Function(x) x.Entry.InvoiceNumber).Distinct().Count()
        Dim missing = If(_missingCustomerCodes.Length = 0, "All customer codes mapped.",
            $"Unmapped/conflicting customer codes ({_missingCustomerCodes.Length}): " & String.Join(", ", _missingCustomerCodes.Take(3)) & If(_missingCustomerCodes.Length > 3, " ...", ""))
        Return $"{_filtered.Count:N0} journal rows | {invoiceCount:N0} distinct invoice numbers | Data: {_filtered.Min(Function(x) x.ParsedDate):MM/dd/yyyy} - {_filtered.Max(Function(x) x.ParsedDate):MM/dd/yyyy}" & vbCrLf &
            $"Source total: {sourceTotal:C2} | Rounded detail sum: {roundedTotal:C2} | Rounding difference: {roundedTotal - RoundedLineAmount(sourceTotal):C2}" & vbCrLf & missing
    End Function

    Private Sub RefreshView()
        If _filtered Is Nothing Then Return
        If rbCustomer.Checked Then
            ShowByCustomer()
        ElseIf rbCustDetail.Checked Then
            ShowCustomerDetail()
        ElseIf rbYear.Checked Then
            ShowByYear()
        Else
            ShowDetail()
        End If
        lblStatus.Text = ReportSummary()
    End Sub

    Private Sub ShowDetail()
        SetDetailColumns() : grid.Rows.Clear()
        Dim total As Decimal = 0D
        For Each x In _filtered
            Dim r = x.Entry
            grid.Rows.Add(r.InvoiceNumber.ToString(), r.DateString, r.CustomerName, GetCustomerName(r.CustomerName), r.PoNumber, r.ProcedureName, RoundedLineAmount(r.Amount).ToString("N2"))
            total += r.Amount
        Next
        AddTotalRow(7, "GRAND TOTAL", "", "", "", _filtered.Count & " journal rows", total)
    End Sub

    Private Sub ShowByCustomer()
        SetGroupColumns("Customer Code", True)
        grid.Rows.Clear()
        Dim groups = _filtered.GroupBy(Function(x) x.Entry.CustomerName.Trim()).OrderBy(Function(g) g.Key).ToList()
        Dim grandTotal As Decimal = 0D
        Dim grandCount As Integer = 0
        For Each g In groups
            Dim amt = g.Sum(Function(x) x.Entry.Amount)
            Dim cnt = g.Count()
            grid.Rows.Add(g.Key, GetCustomerName(g.Key), cnt.ToString("N0"), amt.ToString("N2"))
            grandTotal += amt
            grandCount += cnt
        Next
        AddTotalRow(4, "GRAND TOTAL", grandCount.ToString("N0"), grandTotal)
    End Sub

    Private Sub ShowCustomerDetail()
        SetDetailColumns()
        grid.Rows.Clear()
        Dim custGroups = _filtered.GroupBy(Function(x) x.Entry.CustomerName.Trim()).OrderBy(Function(g) g.Key).ToList()
        Dim grandTotal As Decimal = 0D
        Dim grandCount As Integer = 0

        For Each cg In custGroups
            ' ── Customer header ──────────────────────────────────────
            AddBandRow(cg.Key, 0, Color.FromArgb(20, 60, 20), Color.LightGreen)

            Dim custTotal As Decimal = 0D
            Dim custCount As Integer = 0

            ' ── Year groups within this customer ─────────────────────
            Dim yearGroups = cg.GroupBy(Function(x) x.ParsedDate.Year).OrderBy(Function(g) g.Key).ToList()
            For Each yg In yearGroups
                ' Year sub-header: grey background, year in PO column, bigger font
                Dim yhIdx = grid.Rows.Add()
                Dim yhRow = grid.Rows(yhIdx)
                yhRow.Tag = "yearband"
                yhRow.Cells("colPO").Value = yg.Key.ToString()
                For Each c As DataGridViewCell In yhRow.Cells
                    c.Style.BackColor = Color.FromArgb(175, 175, 175)
                    c.Style.ForeColor = Color.FromArgb(0, 100, 0)
                    c.Style.Font = New Font("Segoe UI", 11, FontStyle.Bold)
                Next

                Dim yearTotal As Decimal = 0D
                For Each x In yg.OrderBy(Function(e) e.ParsedDate)
                    Dim r = x.Entry
                    grid.Rows.Add(r.InvoiceNumber.ToString(), r.DateString, r.CustomerName, GetCustomerName(r.CustomerName), r.PoNumber, r.ProcedureName, RoundedLineAmount(r.Amount).ToString("N2"))
                    yearTotal += r.Amount
                    custTotal += r.Amount
                    grandTotal += r.Amount
                    custCount += 1
                    grandCount += 1
                Next
                ' Year subtotal
                AddSubtotalRow("    " & yg.Key.ToString() & " Subtotal", yg.Count() & " journal rows", yearTotal, Color.FromArgb(15, 45, 45), Color.Cyan)
            Next

            ' ── Customer total ────────────────────────────────────────
            AddSubtotalRow(cg.Key & "  —  Total", custCount & " journal rows", custTotal, Color.FromArgb(40, 40, 40), Color.Yellow)
        Next

        AddTotalRow(7, "GRAND TOTAL", "", "", "", grandCount & " journal rows", grandTotal)
    End Sub

    Private Sub AddBandRow(label As String, colIdx As Integer, bg As Color, fg As Color)
        Dim idx = grid.Rows.Add()
        Dim row = grid.Rows(idx)
        row.Tag = "band"
        row.Cells(colIdx).Value = label
        For Each c As DataGridViewCell In row.Cells
            c.Style.BackColor = bg
            c.Style.ForeColor = fg
            c.Style.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        Next
    End Sub

    Private Sub AddSubtotalRow(label As String, countTxt As String, total As Decimal, bg As Color, fg As Color)
        Dim idx = grid.Rows.Add()
        Dim row = grid.Rows(idx)
        row.Tag = "subtotal"
        row.Cells(0).Value = label
        row.Cells("colDesc").Value = countTxt
        row.Cells("colAmount").Value = total.ToString("N2")
        row.Cells("colAmount").Style.Alignment = DataGridViewContentAlignment.MiddleRight
        For Each c As DataGridViewCell In row.Cells
            c.Style.BackColor = bg
            c.Style.ForeColor = fg
            c.Style.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        Next
    End Sub

    Private Sub ShowByYear()
        SetGroupColumns("Year") : grid.Rows.Clear()
        Dim groups = _filtered.GroupBy(Function(x) x.ParsedDate.Year).OrderBy(Function(g) g.Key).ToList()
        Dim grandTotal As Decimal = 0D : Dim grandCount As Integer = 0
        For Each g In groups
            Dim amt = g.Sum(Function(x) x.Entry.Amount) : Dim cnt = g.Count()
            grid.Rows.Add(g.Key.ToString(), cnt.ToString("N0"), amt.ToString("N2"))
            grandTotal += amt : grandCount += cnt
        Next
        AddTotalRow(3, "GRAND TOTAL", grandCount.ToString("N0"), grandTotal)
    End Sub

    ' Overloads for detail and grouped views.
    Private Sub AddTotalRow(colCount As Integer, label As String, col1 As String, col2 As String, col3 As String, col4 As String, total As Decimal)
        Dim idx = grid.Rows.Add()
        Dim row = grid.Rows(idx)
        row.Cells(0).Value = label
        row.Cells("colDesc").Value = col4
        row.Cells("colAmount").Value = total.ToString("N2")
        row.Cells("colAmount").Style.Alignment = DataGridViewContentAlignment.MiddleRight
        StyleTotalRow(row)
    End Sub

    Private Sub AddTotalRow(colCount As Integer, label As String, countText As String, total As Decimal)
        Dim idx = grid.Rows.Add()
        Dim row = grid.Rows(idx)
        row.Cells(0).Value = label
        row.Cells("colCount").Value = countText
        row.Cells("colTotal").Value = total.ToString("N2")
        row.Cells("colTotal").Style.Alignment = DataGridViewContentAlignment.MiddleRight
        StyleTotalRow(row)
    End Sub

    Private Sub StyleTotalRow(row As DataGridViewRow)
        row.Tag = "total"
        For Each c As DataGridViewCell In row.Cells
            c.Style.BackColor = Color.FromArgb(40, 40, 40)
            c.Style.ForeColor = Color.Yellow
            c.Style.Font = New Font("Segoe UI", 9, FontStyle.Bold)
        Next
    End Sub

    Private Sub rbDetail_CheckedChanged(s As Object, e As EventArgs) Handles rbDetail.CheckedChanged
        If rbDetail.Checked Then RefreshView()
    End Sub
    Private Sub rbCustomer_CheckedChanged(s As Object, e As EventArgs) Handles rbCustomer.CheckedChanged
        If rbCustomer.Checked Then RefreshView()
    End Sub
    Private Sub rbCustDetail_CheckedChanged(s As Object, e As EventArgs) Handles rbCustDetail.CheckedChanged
        If rbCustDetail.Checked Then RefreshView()
    End Sub
    Private Sub rbYear_CheckedChanged(s As Object, e As EventArgs) Handles rbYear.CheckedChanged
        If rbYear.Checked Then RefreshView()
    End Sub

    Private Sub btnExport_Click(sender As Object, e As EventArgs) Handles btnExport.Click
        If _filtered Is Nothing OrElse _filtered.Count = 0 Then Return
        Dim viewName As String = If(rbCustomer.Checked, "ByCustomer", If(rbCustDetail.Checked, "CustomerDetail", If(rbYear.Checked, "ByYear", "Detail")))
        Using sfd As New SaveFileDialog()
            sfd.Title = "Export Invoice Register"
            sfd.Filter = "CSV Files (*.csv)|*.csv"
            sfd.FileName = $"InvoiceRegister_{viewName}_{dtpFrom.Value:yyyyMMdd}_{_filtered.Max(Function(x) x.ParsedDate):yyyyMMdd}.csv"
            If sfd.ShowDialog() <> DialogResult.OK Then Return
            Dim summaryPath = Path.ChangeExtension(sfd.FileName, ".validation.txt")
            If File.Exists(summaryPath) AndAlso MessageBox.Show(Me, "Replace the existing validation summary?" & vbCrLf & summaryPath,
                "Confirm Summary Replacement", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return
            Try
                Using sw As New StreamWriter(sfd.FileName, False, System.Text.Encoding.UTF8)
                    WriteCsv(sw)
                End Using
                File.WriteAllText(summaryPath, ExportNotes(viewName), System.Text.Encoding.UTF8)
                MessageBox.Show(Me, "Export complete. Send the validation summary with the CSV." & vbCrLf & sfd.FileName & vbCrLf & summaryPath,
                    "Export", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Export incomplete; one or both output files may be incomplete. Do not send them." & vbCrLf & ex.Message,
                    "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub WriteCsv(writer As TextWriter)
        If _filtered Is Nothing OrElse _filtered.Count = 0 Then Throw New InvalidOperationException("Load a nonempty report before exporting.")
        writer.WriteLine(String.Join(",", grid.Columns.Cast(Of DataGridViewColumn)().Select(Function(c) CsvQuote(c.HeaderText))))
        For Each row As DataGridViewRow In grid.Rows
            If row.IsNewRow OrElse row.Tag IsNot Nothing Then Continue For
            Dim values As New List(Of String)()
            For Each cell As DataGridViewCell In row.Cells
                Dim value = If(cell.Value?.ToString(), "")
                Select Case cell.OwningColumn.Name
                    Case "colAmount", "colTotal"
                        value = Decimal.Parse(value, NumberStyles.Number, CultureInfo.CurrentCulture).ToString("F2", CultureInfo.InvariantCulture)
                    Case "colCount"
                        value = Integer.Parse(value, NumberStyles.Number, CultureInfo.CurrentCulture).ToString(CultureInfo.InvariantCulture)
                End Select
                values.Add(CsvQuote(value))
            Next
            writer.WriteLine(String.Join(",", values))
        Next
    End Sub

    Private Function ExportNotes(viewName As String) As String
        Return "INVOICE REGISTER - EXPORT VALIDATION SUMMARY" & vbCrLf &
            "View: " & viewName & vbCrLf &
            $"Requested dates: {dtpFrom.Value:MM/dd/yyyy} - {dtpTo.Value:MM/dd/yyyy}" & vbCrLf &
            ReportSummary() & vbCrLf &
            "Unrounded source total: " & _filtered.Sum(Function(x) x.Entry.Amount).ToString("G29", CultureInfo.InvariantCulture) & vbCrLf &
            "Journal source: " & LegacyDataPaths.JournalCur & vbCrLf &
            "Customer-name source: " & Path.Combine(LegacyDataPaths.BaseDataDir, "REALNAME.DAT") & vbCrLf &
            "Customer names are snapshot lookup values, not verified historical invoice-time names." & vbCrLf &
            "All unmapped/conflicting customer codes: " & If(_missingCustomerCodes.Length = 0, "None", String.Join(", ", _missingCustomerCodes)) & vbCrLf &
            "Blank customer names indicate missing or conflicting mappings; the original customer code is retained." & vbCrLf &
            "Description is the journal procedure name. Detail amounts are rounded to two decimals, midpoint away from zero." & vbCrLf &
            "Source totals sum unrounded journal amounts; therefore the rounded detail sum can differ. No balancing adjustment is inserted." & vbCrLf &
            "Detail/Customer Detail CSVs preserve every journal row, including repeated and zero-dollar rows." & vbCrLf &
            "By Customer/By Year CSVs contain grouped summaries; amounts sum source values before formatting. Counts are journal rows, not distinct invoices." & vbCrLf &
            "Display grand totals, subtotals and heading rows are excluded from every CSV. Do not combine detail and summary exports when summing transactions." & vbCrLf &
            "Actual date coverage reflects the loaded snapshot, not live production or transactions through the selected To date." & vbCrLf
    End Function

    Private Sub btnPrint_Click(sender As Object, e As EventArgs) Handles btnPrint.Click
        Dim doc As New PrintDocument()
        doc.DocumentName = "Invoice Register"
        _printRowIndex = 0
        AddHandler doc.PrintPage, AddressOf PrintDoc_PrintPage
        Using ppd As New PrintPreviewDialog()
            ppd.Document = doc
            ppd.WindowState = FormWindowState.Maximized
            ppd.ShowDialog(Me)
        End Using
    End Sub

    Private Sub PrintDoc_PrintPage(sender As Object, e As PrintPageEventArgs)
        Dim g = e.Graphics
        Dim pageWidth = e.MarginBounds.Width
        Dim gridWidth = grid.Columns.Cast(Of DataGridViewColumn)().Sum(Function(c) c.Width)
        Dim colWidths = grid.Columns.Cast(Of DataGridViewColumn)().Select(Function(c) CSng(c.Width) / gridWidth * pageWidth).ToArray()
        Dim x0 = e.MarginBounds.Left
        Dim y = e.MarginBounds.Top
        Dim lineH = 16
        Dim titleFont As New Font("Segoe UI", 12, FontStyle.Bold)
        Dim hdrFont As New Font("Segoe UI", 8, FontStyle.Bold)
        Dim rowFont As New Font("Courier New", 8)
        Dim bandFont As New Font("Segoe UI", 9, FontStyle.Bold)

        If _printRowIndex = 0 Then
            g.DrawString("INVOICE REGISTER", titleFont, Brushes.Black, x0, y)
            y += 22
            g.DrawString(ReportSummary(), hdrFont, Brushes.Black, New RectangleF(x0, y, pageWidth, 66))
            y += 70
            Dim x = x0
            For i = 0 To grid.Columns.Count - 1
                g.DrawString(grid.Columns(i).HeaderText, hdrFont, Brushes.Black, x, y)
                x += colWidths(i)
            Next
            y += lineH
            g.DrawLine(Pens.Black, x0, y, x0 + colWidths.Sum(), y)
            y += 2
        End If

        Do While _printRowIndex < grid.Rows.Count
            If y + lineH > e.MarginBounds.Bottom Then
                e.HasMorePages = True
                Exit Do
            End If
            Dim row = grid.Rows(_printRowIndex)
            Dim isband = row.Tag IsNot Nothing AndAlso row.Tag.ToString() = "yearband"
            Dim isSub = row.Cells(0).Style.ForeColor = Color.Cyan OrElse row.DefaultCellStyle.ForeColor = Color.Cyan
            Dim fnt = If(isband, bandFont, rowFont)
            Dim brush As Brush = Brushes.Black
            If isband Then
                g.FillRectangle(Brushes.LightGray, x0, y, colWidths.Sum(), lineH)
                brush = New SolidBrush(Color.FromArgb(0, 100, 0))
            End If
            Dim cx = x0
            For i = 0 To grid.Columns.Count - 1
                Dim val = If(row.Cells(i).Value?.ToString(), "")
                g.DrawString(val, fnt, brush, cx, y)
                cx += colWidths(i)
            Next
            y += lineH
            _printRowIndex += 1
        Loop
    End Sub

    Private Sub btnClose_Click(sender As Object, e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub

    Private Shared Function CsvQuote(s As String) As String
        If s.Contains(",") OrElse s.Contains("""") OrElse s.Contains(vbLf) OrElse s.Contains(vbCr) Then Return """" & s.Replace("""", """""") & """"
        Return s
    End Function

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then Me.Close()
        MyBase.OnKeyDown(e)
    End Sub
End Class
