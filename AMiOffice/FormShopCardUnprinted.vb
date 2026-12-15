Option Strict Off
Option Explicit On

Imports System
Imports System.IO
Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Windows.Forms
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks

''' <summary>
''' DOS-parity ShopCard "View Unprinted" screen.
''' Mirrors CARDSCAN.BAS two-phase flow:
'''   Phase 1: Scan + sort, then prompt [Enter] Print &amp; View / [V]iew only / [Q]uit
'''   Phase 2: Display the sorted list (V or Enter); Enter also sends to printer (NYI)
''' Archive bit SET = unprinted (not yet voided). Age filter = older than 1 day.
''' Enumerates bucket subdirectories one at a time to avoid a single blocking
''' GetFiles AllDirectories call over a slow network share.
''' </summary>
Public Class FormShopCardUnprinted
    Inherits Form

    ' -- UI -------------------------------------------------------------------
    Private _output As RichTextBox
    Private _topBar As Label
    Private _reportHeading As Label
    Private _bottomBar As Label
    Private _scanInput As TextBox
    Private _printDocument As PrintDocument
    Private _printRows As List(Of UnprintedCard)
    Private _printRowIndex As Integer
    Private _smallPrintMode As Boolean

    ' -- State ----------------------------------------------------------------
    Private _phase As ScanPhase = ScanPhase.Scanning
    Private _results As List(Of UnprintedCard)
    Private _cts As CancellationTokenSource

    Private Enum ScanPhase
        Scanning
        AwaitingChoice   ' "Scan complete. [Enter] Print & View  [V]iew only  [Q]uit"
        Viewing          ' list is displayed; Q/Enter/Esc exits
    End Enum

    ' -- Constructor ----------------------------------------------------------
    Public Sub New()
        InitializeUi()
    End Sub

    ' -- Layout ---------------------------------------------------------------
    Private Sub InitializeUi()
        Me.Text = "SHOPCARD GENERATOR"
        Me.ClientSize = New Size(1024, 680)
        Me.BackColor = Color.Black
        Me.ForeColor = Color.Yellow
        Me.FormBorderStyle = FormBorderStyle.FixedSingle
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.StartPosition = FormStartPosition.CenterParent
        Me.KeyPreview = True

        _output = New RichTextBox() With {
            .Dock = DockStyle.Fill,
            .BackColor = Color.Black,
            .ForeColor = Color.Yellow,
            .Font = New Font("Courier New", 10, FontStyle.Bold),
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Vertical,
            .BorderStyle = BorderStyle.None,
            .WordWrap = False
        }

        Dim dosCyan = Color.FromArgb(0, 170, 170)
        _topBar = New Label() With {.Dock = DockStyle.Top, .Height = 20, .BackColor = dosCyan, .ForeColor = Color.Blue, .Font = New Font("Courier New", 11, FontStyle.Bold), .TextAlign = ContentAlignment.MiddleCenter, .Visible = False}
        _reportHeading = New Label() With {.Dock = DockStyle.Top, .Height = 40, .BackColor = Color.DarkRed, .ForeColor = Color.Lime, .Font = New Font("Courier New", 10, FontStyle.Bold), .Padding = New Padding(3, 2, 0, 0), .Visible = False}
        _bottomBar = New Label() With {.Dock = DockStyle.Bottom, .Height = 20, .BackColor = dosCyan, .ForeColor = Color.Blue, .Font = New Font("Courier New", 10, FontStyle.Regular), .Text = "Command: F3=Search  Space=Mark  ALT-P=Print marked  ALT-E=Small print  ESC=exit", .Visible = False}
        _scanInput = New TextBox() With {.Visible = False, .BorderStyle = BorderStyle.None, .BackColor = dosCyan, .ForeColor = Color.Blue, .Font = New Font("Courier New", 10, FontStyle.Regular), .Location = New Point(58, Me.ClientSize.Height - 18), .Width = 260}
        AddHandler _scanInput.KeyDown, AddressOf ScanInputKeyDown

        _printDocument = New PrintDocument()
        AddHandler _printDocument.PrintPage, AddressOf PrintPage

        Me.Controls.Add(_output)
        Me.Controls.Add(_reportHeading)
        Me.Controls.Add(_topBar)
        Me.Controls.Add(_bottomBar)
        Me.Controls.Add(_scanInput)
    End Sub

    ' -- Shown ----------------------------------------------------------------
    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        RunScanAsync()
    End Sub

    ' -- FormClosed -----------------------------------------------------------
    Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
        If _cts IsNot Nothing Then _cts.Cancel()
        MyBase.OnFormClosed(e)
    End Sub

    ' -- Keyboard -------------------------------------------------------------
    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        If _scanInput IsNot Nothing AndAlso _scanInput.Visible Then
            MyBase.OnKeyDown(e)
            Return
        End If

        Select Case _phase
            Case ScanPhase.Scanning
                If e.KeyCode = Keys.Q OrElse e.KeyCode = Keys.Escape Then
                    If _cts IsNot Nothing Then _cts.Cancel()
                End If
                e.Handled = True

            Case ScanPhase.AwaitingChoice
                Select Case e.KeyCode
                    Case Keys.Q, Keys.Escape
                        Me.DialogResult = DialogResult.OK
                        Me.Close()
                    Case Keys.V
                        ShowList(printFirst:=False)
                    Case Keys.Enter
                        ' DOS: [Enter] = Print & View -- printing NYI, falls through to view
                        ShowList(printFirst:=True)
                End Select
                e.Handled = True

            Case ScanPhase.Viewing
                Select Case e.KeyCode
                    Case Keys.E
                        If e.Alt Then ToggleSmallPrint()
                    Case Keys.P
                        If e.Alt Then PrintMarkedReport()
                    Case Keys.F3
                        SearchReport()
                    Case Keys.Space
                        ToggleMarkedCard()
                    Case Keys.Up
                        MoveReportSelection(-1)
                    Case Keys.Down
                        MoveReportSelection(1)
                    Case Keys.Q, Keys.Escape
                        Me.DialogResult = DialogResult.OK
                        Me.Close()
                End Select
                e.Handled = True
        End Select
        MyBase.OnKeyDown(e)
    End Sub

    ' -- Phase 1: Scan (async so UI stays responsive) ------------------------
    Private Async Sub RunScanAsync()
        _phase = ScanPhase.Scanning
        Me.BackColor = Color.Black
        _output.BackColor = Color.Black
        _output.ForeColor = Color.Yellow
        _output.Font = New Font("Courier New", 10, FontStyle.Regular)
        _topBar.Visible = False
        _reportHeading.Visible = False
        _bottomBar.Visible = False
        _cts = New CancellationTokenSource()
        Dim token As CancellationToken = _cts.Token

        Dim shopcardRoot As String = Path.Combine(ShopCardSession.DataFolder, "SHOPCARD")
        Dim cutoff As DateTime = DateTime.Now.AddDays(-1)

        AppendLine("Scanning for shopcards that are older than 1 day,", Color.Yellow)
        AppendLine("and have not been printed as invoices.", Color.Yellow)
        AppendLine("Please get printer ready to print.", Color.Yellow)
        AppendLine("", Color.Yellow)
        AppendLine("Scanning & sorting shopcards, please wait...  [Q] to cancel", Color.Cyan)

        Dim found As List(Of UnprintedCard) = Await Task.Run(Function()
            Dim list As New List(Of UnprintedCard)
            If Not Directory.Exists(shopcardRoot) Then Return list

            ' Enumerate bucket subdirectories one at a time so we don't issue
            ' a single blocking GetFiles AllDirectories call over the network.
            Dim buckets As String()
            Try
                buckets = Directory.GetDirectories(shopcardRoot)
            Catch
                Return list
            End Try

            For Each bucket As String In buckets
                If token.IsCancellationRequested Then Exit For
                Try
                    For Each f As String In Directory.GetFiles(bucket, "*.CRD")
                        If token.IsCancellationRequested Then Exit For
                        Try
                            Dim attrs As FileAttributes = File.GetAttributes(f)
                            If (attrs And FileAttributes.Archive) = FileAttributes.Archive Then
                                Dim lastWrite As DateTime = File.GetLastWriteTime(f)
                                If lastWrite <= cutoff Then
                                    list.Add(ReadCardHeader(f, lastWrite))
                                End If
                            End If
                        Catch
                        End Try
                    Next
                Catch
                End Try

                ' Report bucket progress back to UI thread
                Dim bucketName As String = Path.GetFileName(bucket)
                Me.BeginInvoke(Sub() AppendLine("  Scanned bucket " & bucketName & " ...", Color.DarkCyan))
            Next

            If token.IsCancellationRequested Then Return list

            Return list.OrderBy(Function(c) c.EntryDate).ThenBy(Function(c) c.CardNumber).ToList()
        End Function)

        ' Back on UI thread
        If Me.IsDisposed OrElse Not Me.IsHandleCreated Then Return

        If token.IsCancellationRequested Then
            AppendLine("", Color.Yellow)
            AppendLine("  Scan cancelled.", Color.Red)
            AppendLine("  Press [Q] or [Esc] to return to menu.", Color.Yellow)
            _results = New List(Of UnprintedCard)
            _phase = ScanPhase.Viewing
            Return
        End If

        _results = found

        AppendLine("", Color.Yellow)
        AppendLine("  Number of Shopcards not printed: " & _results.Count.ToString(), Color.White)
        AppendLine("", Color.Yellow)

        If _results.Count = 0 Then
            AppendLine("  *** No unprinted shopcards found. ***", Color.Red)
            AppendLine("", Color.Yellow)
            AppendLine("  Press [Q] or [Esc] to return to menu.", Color.Yellow)
            _phase = ScanPhase.Viewing
        Else
            AppendLine("  " & _results.Count.ToString() & " Shopcards found, please choose one of the following:", Color.Cyan)
            AppendLine("  Scan complete.    [Enter] Print & View    [V]iew only    [Q]uit", Color.Yellow)
            _phase = ScanPhase.AwaitingChoice
        End If
    End Sub

    ' -- Phase 2: Show list ---------------------------------------------------
    Private Sub ShowList(printFirst As Boolean)
        _phase = ScanPhase.Viewing
        _output.Clear()
        Me.BackColor = Color.DarkRed
        _output.BackColor = Color.DarkRed
        _output.ForeColor = Color.Lime
        _output.Font = New Font("Courier New", 10, FontStyle.Bold)
        _output.Visible = True
        AppendLine(New String("-"c, 104), Color.Lime)
        AppendLine(ReportHeaderLine(), Color.Lime)
        AppendLine(ReportSeparatorLine(), Color.Lime)
        For Each c In _results
            Dim line = FormatReportLine(If(c.Marked, "X", " "), Truncate(c.CustomerName, 10).TrimEnd(), c.EntryDate, Truncate(c.CardNumber, 4).TrimEnd(), Truncate(c.PONumber, 19).TrimEnd(), c.Process)
            AppendLine(line, Color.Lime)
        Next
        AppendLine(New String("-"c, 104), Color.Lime)
        _topBar.Text = DateTime.Now.ToString("MM-dd-yy HH:mm") & " * SHPCARD2.TMP"
        _reportHeading.Text = "Shopcards that are older than 1 day and have Not been printed as invoices." & vbCrLf &
                              "Printed: " & DateTime.Now.ToString("MM-dd-yyyy")
        _topBar.Visible = True
        _reportHeading.Visible = True
        _bottomBar.Visible = True
        _scanInput.Location = New Point(58, _bottomBar.Top + 2)
        _output.SelectionStart = 0
        _output.ScrollToCaret()
        Me.Focus()

        If printFirst Then PrintReport()
    End Sub

    Private Sub PrintReport()
        _printRows = New List(Of UnprintedCard)(_results)
        ShowPrintDialog()
    End Sub

    Private Sub ToggleSmallPrint()
        _smallPrintMode = Not _smallPrintMode
        _output.Font = New Font("Courier New", If(_smallPrintMode, 8.0F, 10.0F), FontStyle.Bold)
        _topBar.Font = New Font("Courier New", If(_smallPrintMode, 9.0F, 11.0F), FontStyle.Bold)
        _reportHeading.Font = New Font("Courier New", If(_smallPrintMode, 8.0F, 10.0F), FontStyle.Bold)
        _bottomBar.Text = If(_smallPrintMode,
                             "Command: F3=Search  Space=Mark  ALT-P=Print marked  ALT-E=Large print  ESC=exit",
                             "Command: F3=Search  Space=Mark  ALT-P=Print marked  ALT-E=Small print  ESC=exit")
    End Sub

    Private Sub PrintMarkedReport()
        _printRows = _results.Where(Function(card) card.Marked).ToList()
        If _printRows.Count = 0 Then
            System.Media.SystemSounds.Beep.Play()
            Return
        End If
        ShowPrintDialog()
    End Sub

    Private Sub ShowPrintDialog()
        _printRowIndex = 0
        Using dialog As New PrintDialog() With {.Document = _printDocument, .UseEXDialog = True}
            If dialog.ShowDialog(Me) = DialogResult.OK Then _printDocument.Print()
        End Using
    End Sub

    Private Sub ToggleMarkedCard()
        Dim cardIndex = GetSelectedCardIndex()
        If cardIndex < 0 Then Return
        _results(cardIndex).Marked = Not _results(cardIndex).Marked
        RenderReport()
        SelectReportCard(cardIndex)
    End Sub

    Private Sub MoveReportSelection(direction As Integer)
        Dim current = GetSelectedCardIndex()
        If current < 0 Then current = If(direction > 0, -1, _results.Count)
        Dim target = Math.Max(0, Math.Min(_results.Count - 1, current + direction))
        SelectReportCard(target)
    End Sub

    Private Function GetSelectedCardIndex() As Integer
        Dim line = _output.GetLineFromCharIndex(_output.SelectionStart)
        Dim cardIndex = line - 3
        If cardIndex < 0 OrElse cardIndex >= _results.Count Then Return -1
        Return cardIndex
    End Function

    Private Sub SelectReportCard(cardIndex As Integer)
        If cardIndex < 0 OrElse cardIndex >= _results.Count Then Return
        Dim position = _output.GetFirstCharIndexFromLine(cardIndex + 3)
        If position < 0 Then Return
        _output.Select(position, _output.Lines(cardIndex + 3).Length)
        _output.ScrollToCaret()
    End Sub

    Private Sub RenderReport()
        Dim position = _output.SelectionStart
        _output.Clear()
        AppendLine(New String("-"c, 104), Color.Lime)
        AppendLine(ReportHeaderLine(), Color.Lime)
        AppendLine(ReportSeparatorLine(), Color.Lime)
        For Each c In _results
            AppendLine(FormatReportLine(If(c.Marked, "X", " "), Truncate(c.CustomerName, 10).TrimEnd(), c.EntryDate, Truncate(c.CardNumber, 4).TrimEnd(), Truncate(c.PONumber, 19).TrimEnd(), c.Process), Color.Lime)
        Next
        AppendLine(New String("-"c, 104), Color.Lime)
    End Sub

    Private Function ReportHeaderLine() As String
        Return FormatReportLine(" ", "Customer", "Date", "Crd#", "P.O. #", "PROCESS")
    End Function

    Private Function FormatReportLine(mark As String, customer As String, entryDate As String, cardNumber As String, poNumber As String, process As String) As String
        Return String.Format("{0} |{1,-10}| {2,-10} | {3,-10} | {4,-19} | {5}", mark, customer, entryDate, cardNumber, poNumber, process)
    End Function

    Private Function ReportSeparatorLine() As String
        Return String.Format("{0}+{1}+{2}+{3}+{4}+{5}", "--", New String("-"c, 10), New String("-"c, 12), New String("-"c, 12), New String("-"c, 21), New String("-"c, 45))
    End Function

    Private Sub SearchReport()
        _bottomBar.Text = "Scan  >"
        _scanInput.Text = ""
        _scanInput.Visible = True
        _scanInput.BringToFront()
        _scanInput.Focus()
    End Sub

    Private Sub ScanInputKeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then
            HideScanInput()
            e.Handled = True
            Return
        End If
        If e.KeyCode <> Keys.Enter Then Return

        Dim text = _scanInput.Text.Trim()
        HideScanInput()
        If text = "" Then Return
        For i As Integer = 0 To _results.Count - 1
            Dim card = _results(i)
            If (card.CustomerName & " " & card.EntryDate & " " & card.CardNumber & " " & card.PONumber & " " & card.Process).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 Then
                Dim position = _output.Find(card.CardNumber, RichTextBoxFinds.None)
                If position >= 0 Then
                    SelectReportCard(i)
                End If
                Return
            End If
        Next
        MessageBox.Show("Text not found.", "Shopcards", MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

    Private Sub HideScanInput()
        _scanInput.Visible = False
        _bottomBar.Text = If(_smallPrintMode,
                             "Command: F3=Search  Space=Mark  ALT-P=Print marked  ALT-E=Large print  ESC=exit",
                             "Command: F3=Search  Space=Mark  ALT-P=Print marked  ALT-E=Small print  ESC=exit")
        Me.Focus()
    End Sub

    Private Sub PrintPage(sender As Object, e As PrintPageEventArgs)
        Dim font As New Font("Courier New", 10, FontStyle.Regular)
        Dim boldFont As New Font("Courier New", 10, FontStyle.Bold)
        Dim y As Single = e.MarginBounds.Top
        Dim lineHeight As Single = font.GetHeight(e.Graphics) + 3
        e.Graphics.DrawString("Shopcards that are older than 1 day and have not been printed as invoices.", boldFont, Brushes.Black, e.MarginBounds.Left, y)
        y += lineHeight * 2
        e.Graphics.DrawString(String.Format("{0,-10} {1,-9} {2,-5} {3,-17} {4}", "Customer", "Date", "Crd#", "P.O. #", "PROCESS"), boldFont, Brushes.Black, e.MarginBounds.Left, y)
        y += lineHeight

        While _printRowIndex < _printRows.Count AndAlso y + lineHeight <= e.MarginBounds.Bottom
            Dim c = _printRows(_printRowIndex)
            e.Graphics.DrawString(String.Format("{0,-10} {1,-9} {2,-5} {3,-17} {4}", Truncate(c.CustomerName, 10).TrimEnd(), c.EntryDate, c.CardNumber, Truncate(c.PONumber, 17).TrimEnd(), c.Process), font, Brushes.Black, e.MarginBounds.Left, y)
            y += lineHeight
            _printRowIndex += 1
        End While
        e.HasMorePages = _printRowIndex < _printRows.Count
    End Sub

    ' -- Read first few lines of a .CRD file ----------------------------------
    ' DOS CRD format (S.ASC lines 4470-4480):
    '   Line 0: CustomerName (N2$)
    '   Line 1: PartNumberAndName (PNN$)
    '   Line 2: PONumber (PO$)
    '   Line 3: HeatTreat (HT$)
    '   Line 4: Material (MT$)
    '   Line 5: NumberOfPans (PAN$)
    '   Line 6: NumberOfBoxes (BX$)
    '   Line 7: Weight (WT$)
    '   Line 8: QR$ (mag/pene qty)
    '   Line 9: QuantityReceived (QTYREC$)
    '   Line 10: 0
    '   Line 11: 0
    '   Line 12: JobRouteNumber (JN$)
    '   Then sparse triplets for sections, then -1/-1/SER$ if present.
    '   EntryDate is NOT stored in the file -- DOS uses file LastWriteTime.
    Private Function ReadCardHeader(filePath As String, fileDate As DateTime) As UnprintedCard
        Dim card As New UnprintedCard()
        card.CardNumber = Path.GetFileNameWithoutExtension(filePath)
        card.EntryDate = fileDate.ToString("MM-dd-yyyy")
        Try
            Dim lines = File.ReadAllLines(filePath)
            If lines.Length > 0 Then card.CustomerName = lines(0).Trim(""""c)
            If lines.Length > 1 Then card.PartNumberAndName = lines(1).Trim(""""c)
            If lines.Length > 2 Then card.PONumber = lines(2).Trim(""""c)
            card.Process = ReadProcess(lines)
        Catch
        End Try
        Return card
    End Function

    Private Function ReadProcess(lines As String()) As String
        Dim processes As New List(Of String)()
        Dim index As Integer = 13
        While index + 2 < lines.Length
            Dim section As Integer
            Dim field As Integer
            If Not Integer.TryParse(lines(index).Trim(), section) OrElse Not Integer.TryParse(lines(index + 1).Trim(), field) Then Exit While
            If section = -1 Then Exit While
            Dim value = lines(index + 2).Trim().Trim(""""c)
            Dim label = ProcessLabel(section, field, value)
            If label <> "" AndAlso Not processes.Contains(label) Then processes.Add(label)
            index += 3
        End While
        Return String.Join("/", processes)
    End Function

    Private Function ProcessLabel(section As Integer, field As Integer, value As String) As String
        Select Case section
            Case 1
                Return If(value = "YES", New String() {"ETCH", "ALKALINE", "DESCALE", "GLASS BEAD", "POWDER BLAST", "ALUMINUM OXIDE", "STRIP COPPER", "DEGREASE", "CETYL"}.ElementAtOrDefault(field - 1), "")
            Case 2
                Select Case field
                    Case 4 : Return "PASS"
                    Case 14 : Return "SALT SPRAY"
                    Case 19 : Return "HIGH HUMIDITY"
                    Case Else : Return ""
                End Select
            Case 3
                Return If(value = "YES", New String() {"CHEM FILM", "CLEAR", "GOLD", "", "", "ANODIZE"}.ElementAtOrDefault(field - 1), "")
            Case 4
                Return If(value = "YES", "MAG", "")
            Case 5
                Return If(value = "YES", "PENE", "")
            Case 6
                Return If(value = "YES", "DYE/STAMP", "")
            Case 7
                Return If(value = "YES", "CAD PLATE", "")
            Case Else : Return ""
        End Select
    End Function

    ' -- Helpers --------------------------------------------------------------
    Private Sub AppendLine(text As String, color As Color)
        _output.SelectionStart = _output.TextLength
        _output.SelectionLength = 0
        _output.SelectionColor = color
        _output.AppendText(text & vbCrLf)
        _output.SelectionColor = _output.ForeColor
        _output.ScrollToCaret()
    End Sub

    Private Function Truncate(s As String, maxLen As Integer) As String
        If s Is Nothing Then Return "".PadRight(maxLen)
        If s.Length > maxLen Then Return s.Substring(0, maxLen)
        Return s.PadRight(maxLen)
    End Function

    ' -- Data class -----------------------------------------------------------
    Private Class UnprintedCard
        Public Property CardNumber As String = ""
        Public Property CustomerName As String = ""
        Public Property EntryDate As String = ""
        Public Property PONumber As String = ""
        Public Property PartNumberAndName As String = ""
        Public Property Process As String = ""
        Public Property Marked As Boolean
    End Class

End Class
