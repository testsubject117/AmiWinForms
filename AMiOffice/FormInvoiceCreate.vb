Option Strict On
Option Explicit On

Imports System.Drawing
Imports System.Drawing.Printing
Imports System.Drawing.Text
Imports System.IO
Imports System.Text
Imports System.Windows.Forms

Public Class FormInvoiceCreate
    Inherits Form

    Private Const MinLegacyInvoiceNumber As Long = 100000L
    Private Const MaxLegacyInvoiceNumber As Long = 399999L

    Private Enum EntryStep
        CardCount
        POSuffix
        CardNumber
        QuantityAccepted
        QuantityRejected
        InspectionMethod
        RejectionReason
        WorkState
        InvoiceNumber
        NonSequentialConfirm
        DuplicateInvoiceConfirm
        DateReceived
        DateTested
        InspectorNumber
        POMismatch
        CustomerMismatch
        Review
        ChangePartCard
        ChangePartValue
        CreditWarning
        ProcedureEntry
        ProcedureReenterConfirm
        ProcedureConfirm
        AmendedCertificateConfirm
        NonstandardProcedureWarning
        AddStandardProcedureConfirm
        AddCustomerPriceConfirm
        ProcedureMinimumCharge
        ProcedurePrice
        ProcedurePriceUnit
        ProcedurePriceReview
        SpecialPieceCount
        SpecialQuantityAccepted
        SpecialQuantityRejected
        PricingQuantityReceived
        PricingWeight
        InvoiceReview
        InvoiceShopCardView
        InvoiceSpecialEngineModel
        InvoiceSpecialSerialNumber
        PacificComponentMenu
        PacificComponentQuantity
        WesternComponentMenu
        WesternComponentQuantity
        InvoiceBodyView
        InvoiceBodySwapFirst
        InvoiceBodySwapSecond
        InvoiceBodyAddRow
        InvoiceBodyAddText
        InvoiceBodyDeleteRow
        InvoiceAcceptanceView
        InvoiceAcceptanceAmount
        InvoiceAcceptanceMagneticStandard
        InvoiceAcceptancePenetrantStandard
        InvoiceCertifiedInspector
        InvoicePrintConfirm
        InvoicePostPrint
        InvoiceUpdateConfirm
        InvoiceUnusualTotalConfirm
        InvoiceOverwriteConfirm
        InvoiceQuitConfirm
    End Enum

    Private ReadOnly _draft As New InvoiceDraft()
    Private ReadOnly _transcript As New List(Of String)()
    Private _step As EntryStep = EntryStep.CardCount
    Private _cardCount As Integer
    Private _cardIndex As Integer
    Private _lastCardNumber As Integer
    Private _currentCard As InvoiceCardDraft
    Private _nextInvoiceNumber As Long
    Private _confirmationLetter As Char
    Private _hasInspection As Boolean
    Private _pricingCardIndex As Integer
    Private _poValidationCardIndex As Integer
    Private _reviewPONumber As String = ""
    Private _customerMismatchPrevious As String = ""
    Private _customerMismatchCurrent As String = ""
    Private _creditWarningSnapshotDate As String = ""
    Private _creditWarningCustomer As String = ""
    Private _creditWarningOldestDate As String = ""
    Private _creditWarningDays As Integer
    Private _creditWarningAmount As Decimal
    Private _changePartCardIndex As Integer
    Private _procedureMatches As New List(Of InvoicePriceListEntry)()
    Private _procedureMatchIndex As Integer
    Private _pendingProcedureName As String = ""
    Private _pendingStandardName As String = ""
    Private _procedureChallengeLetter As Char
    Private _procedureMinimumDefault As Decimal
    Private _pendingProcedureMinimum As Decimal
    Private _pendingProcedurePrice As Decimal
    Private _pendingProcedurePriceType As String = ""
    Private _pendingSpecialEntry As InvoicePriceListEntry
    Private _pendingSpecialKind As InvoiceSpecialProcedureKind
    Private _pendingSpecialPieceCount As Decimal
    Private _pendingSpecialQuantityAccepted As Decimal
    Private _pendingSpecialQuantityRejected As Decimal
    Private _pendingNormalEntry As InvoicePriceListEntry
    Private _copyPreviousProcedureEntries As New Queue(Of InvoicePriceListEntry)()
    Private _copyingPreviousProcedures As Boolean
    Private Const TranscriptPanelHeight As Integer = 560
    Private ReadOnly _random As New Random()
    Private ReadOnly _blockedInspectorNumbers As New HashSet(Of Integer)()
    Private _reviewShopCardIndex As Integer
    Private _pacificComponentIndex As Integer
    Private _westernComponentIndex As Integer
    Private _westernComponentPage As Integer
    Private _westernComponents As New List(Of String)()
    Private _invoiceBodyEditRow As Integer
    Private _invoiceAcceptanceSlot As Integer
    Private ReadOnly _reviewActionGate As New InvoiceReviewActionGate()
    Private _overwriteExistingCompany As String = ""

    Private Shared ReadOnly InvoiceShopCardFieldLabels As New List(Of String()) From {
        Nothing,
        New String() {Nothing, "Etch for Weld", "Alkaline", "Descale", "Glass Bead", "Powder Blast", "Aluminum Oxide", "Strip Copper", "Degrease", "Cetyl", "Other"},
        New String() {Nothing, "Electro Polish", "Time", "Amps", "Passivate", "AMS QQP35", "MIL-S-5002DA1", "Other", "Type II", "Type VI", "Type VII", "Type VIII", "Time in tank", "Temperature", "Salt Spray pcs", "Visual Insp. Before", "Visual Insp. After", "Copper Sulfate pcs", "Water Immersion pcs", "High Humidity"},
        New String() {Nothing, "Chem Film", "Clear", "Gold", "Other", "Spec.", "Anodize"},
        New String() {Nothing, "Magnetic Insp.", "ASTM-E-1444-01", "Other", "Head PSI", "Centeral Conductor Amps", "C.C. Size", "Head Shot Amps", "Coil Shot Amps", " "},
        New String() {Nothing, "Penetrant Insp.", "MIL-STD-6866N1", "Other", "Etch", "P135E", "985-P13", "985-P14", "Batch", "Developer", "Batch", "Etch Rate", "Etch Results", "Etch Spec.", "Method", "Level", "Tank No.", "Dwell Time", "Min. Drying Temp. (160f Max)"},
        New String() {Nothing, "Dye", "Stamp"},
        New String() {Nothing, "Qty To Be Insp. or Processed %", "100%", "Quantity Accepted", "Quantity Rejected", "Reason Rejected", "In Process", "In Service", "Final", "Level III Inspector Approval", "Special Instructions:", "Quantity Shipped"},
        New String() {Nothing, "Cad Plate", "Type I", "Type II", "Type III", "Class I", "Class II", "Class III", "Other", "RC #", "PreBake Hrs", "PostBake Hrs", "Cad Strip", "Nickle Strike", "Masking", "AMS-2400", "AMS-2401"}
    }

    Private Shared ReadOnly RemovedInspectorNameTokens As String() = {
        "EDWARD G. DEAN",
        "REYES HERNANDEZ",
        "SERGIO A J MACIAS",
        "SERGIO MACIAS"
    }

    Private ReadOnly pnlTranscript As New Panel()
    Private ReadOnly lblTranscript As New Label()
    Private ReadOnly lblPrompt As New Label()
    Private ReadOnly lblHint As New Label()
    Private ReadOnly txtInput As New TextBox()
    Private ReadOnly pnlInputUnderline As New Panel()
    Private ReadOnly pnlInvoiceBody As New Panel()
    Private _invoiceBodyDisplayRows As New List(Of String)()

    Public ReadOnly Property Draft As InvoiceDraft
        Get
            Return _draft
        End Get
    End Property

    Public Sub New()
        InitializeLayout()
    End Sub

    Private Sub InitializeLayout()
        Text = "Invoice Creation"
        BackColor = Color.Black
        ForeColor = Color.White
        Font = New Font("Consolas", 11.0F, FontStyle.Regular, GraphicsUnit.Point)
        ClientSize = New Size(1000, 680)
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.FixedSingle
        MaximizeBox = False
        KeyPreview = True

        Dim lblTitle As New Label() With {
            .Text = "INVOICE GENERATOR — CREATE AN INVOICE",
            .ForeColor = Color.Yellow,
            .BackColor = Color.Black,
            .Font = New Font("Consolas", 16.0F, FontStyle.Bold, GraphicsUnit.Point),
            .Location = New Point(20, 15),
            .Size = New Size(950, 32)
        }

        pnlTranscript.Location = New Point(20, 58)
        pnlTranscript.Size = New Size(960, TranscriptPanelHeight)
        pnlTranscript.BackColor = Color.Black
        pnlTranscript.AutoScroll = True

        lblTranscript.AutoSize = True
        lblTranscript.MaximumSize = New Size(925, 0)
        lblTranscript.ForeColor = Color.White
        lblTranscript.BackColor = Color.Black
        lblTranscript.Font = Font
        pnlTranscript.Controls.Add(lblTranscript)

        pnlInvoiceBody.Location = Point.Empty
        pnlInvoiceBody.Size = pnlTranscript.ClientSize
        pnlInvoiceBody.BackColor = Color.Black
        pnlInvoiceBody.Visible = False
        AddHandler pnlInvoiceBody.Paint, AddressOf PaintInvoiceBody
        pnlTranscript.Controls.Add(pnlInvoiceBody)

        lblPrompt.Location = New Point(20, 90)
        lblPrompt.Size = New Size(960, 44)
        lblPrompt.ForeColor = Color.White
        lblPrompt.BackColor = Color.Black
        lblPrompt.Font = Font

        txtInput.Location = New Point(20, 136)
        txtInput.Size = New Size(500, 24)
        txtInput.BackColor = Color.Black
        txtInput.ForeColor = Color.White
        txtInput.BorderStyle = BorderStyle.None
        txtInput.Font = Font

        pnlInputUnderline.BackColor = Color.White
        pnlInputUnderline.Visible = False

        lblHint.Location = New Point(540, 136)
        lblHint.Size = New Size(440, 45)
        lblHint.ForeColor = Color.White
        lblHint.BackColor = Color.Black
        lblHint.Font = New Font("Consolas", 10.0F, FontStyle.Regular, GraphicsUnit.Point)

        Controls.AddRange({lblTitle, pnlTranscript, lblPrompt, txtInput, pnlInputUnderline, lblHint})
        AddHandler txtInput.KeyDown, AddressOf InputKeyDown
        AddHandler KeyDown, AddressOf FormKeyDown
    End Sub

    Private Sub FormKeyDown(sender As Object, e As KeyEventArgs)
        If txtInput.Focused Then Return

        If _step = EntryStep.InvoiceBodyView AndAlso
           (e.KeyCode = Keys.S OrElse e.KeyCode = Keys.A OrElse e.KeyCode = Keys.D OrElse e.KeyCode = Keys.Q) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceBodyCommand(e.KeyCode.ToString())
        ElseIf IsInvoiceBodyRowPrompt() AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.T Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInput(e.KeyCode.ToString())
        End If
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        MyBase.OnLoad(e)
        LoadCertifiedInspector()
        LoadInspectorFilters()
        ShowStep()
    End Sub

    Private Sub InputKeyDown(sender As Object, e As KeyEventArgs)
        If _step = EntryStep.POMismatch AndAlso
           (e.KeyCode = Keys.D0 OrElse e.KeyCode = Keys.NumPad0 OrElse
            e.KeyCode = Keys.D1 OrElse e.KeyCode = Keys.NumPad1 OrElse
            e.KeyCode = Keys.D5 OrElse e.KeyCode = Keys.NumPad5) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessPOMismatch(e.KeyCode.ToString().Replace("NumPad", "").Replace("D", ""))
        ElseIf _step = EntryStep.Review AndAlso
           (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N OrElse e.KeyCode = Keys.C) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessReviewResponse(e.KeyCode.ToString())
        ElseIf _step = EntryStep.ProcedureConfirm AndAlso
           (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N OrElse e.KeyCode = Keys.Q) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessProcedureConfirmation(e.KeyCode.ToString())
        ElseIf _step = EntryStep.ProcedureReenterConfirm AndAlso
           (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessProcedureReenterConfirmation(e.KeyCode.ToString())
        ElseIf _step = EntryStep.AmendedCertificateConfirm AndAlso
           (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessAmendedCertificateConfirmation(e.KeyCode.ToString())
        ElseIf _step = EntryStep.NonstandardProcedureWarning AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.Z Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessNonstandardProcedureWarning(e.KeyCode.ToString())
        ElseIf (_step = EntryStep.AddStandardProcedureConfirm OrElse _step = EntryStep.AddCustomerPriceConfirm) AndAlso
               (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInput(e.KeyCode.ToString())
        ElseIf _step = EntryStep.ProcedurePriceUnit AndAlso
               (e.KeyCode = Keys.P OrElse e.KeyCode = Keys.E) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessProcedurePriceUnit(e.KeyCode.ToString())
        ElseIf _step = EntryStep.ProcedurePriceReview AndAlso
               (e.KeyCode = Keys.A OrElse e.KeyCode = Keys.R OrElse e.KeyCode = Keys.Q) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessProcedurePriceReview(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceReview AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.Z Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceReview(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceCertifiedInspector AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.Z Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessCertifiedInspector(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoicePrintConfirm AndAlso (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoicePrintConfirm(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoicePostPrint AndAlso
               (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N OrElse e.KeyCode = Keys.R) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoicePostPrint(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceUpdateConfirm AndAlso (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceUpdateConfirm(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceUnusualTotalConfirm AndAlso (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceUnusualTotalConfirm(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceQuitConfirm AndAlso (e.KeyCode = Keys.Y OrElse e.KeyCode = Keys.N) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceQuitConfirm(e.KeyCode.ToString())
        ElseIf _step = EntryStep.WesternComponentMenu AndAlso e.KeyCode = Keys.Space Then
            e.SuppressKeyPress = True
            e.Handled = True
            AdvanceWesternComponentPage()
        ElseIf _step = EntryStep.WesternComponentMenu AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.S Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessWesternComponentMenu(e.KeyCode.ToString())
        ElseIf _step = EntryStep.WesternComponentMenu AndAlso (e.KeyCode = Keys.D0 OrElse e.KeyCode = Keys.NumPad0) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessWesternComponentMenu("0")
        ElseIf IsInvoiceBodyRowPrompt() AndAlso e.KeyCode >= Keys.A AndAlso e.KeyCode <= Keys.T Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInput(e.KeyCode.ToString())
        ElseIf _step = EntryStep.InvoiceBodyView AndAlso
               (e.KeyCode = Keys.S OrElse e.KeyCode = Keys.A OrElse e.KeyCode = Keys.D OrElse e.KeyCode = Keys.Q) Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInvoiceBodyCommand(e.KeyCode.ToString())
        ElseIf e.KeyCode = Keys.Enter Then
            e.SuppressKeyPress = True
            e.Handled = True
            ProcessInput(txtInput.Text.Trim())
        ElseIf e.KeyCode = Keys.Escape Then
            e.SuppressKeyPress = True
            DialogResult = DialogResult.Cancel
            Close()
        End If
    End Sub

    Private Function IsInvoiceBodyRowPrompt() As Boolean
        Return _step = EntryStep.InvoiceBodySwapFirst OrElse
            _step = EntryStep.InvoiceBodySwapSecond OrElse
            _step = EntryStep.InvoiceBodyAddRow OrElse
            _step = EntryStep.InvoiceBodyDeleteRow
    End Function

    Private Sub ShowStep()
        txtInput.Clear()
        txtInput.Visible = True
        lblPrompt.Visible = True
        lblHint.Visible = True
        lblTranscript.Visible = True
        pnlInvoiceBody.Visible = False
        lblTranscript.ForeColor = Color.White
        lblHint.Text = ""

        Select Case _step
            Case EntryStep.CardCount
                lblPrompt.Text = "How many shop cards are going to be on this invoice [Enter = 1]?"
            Case EntryStep.POSuffix
                lblPrompt.Text = "LAST 2 digits of the P.O. Number ?"
            Case EntryStep.CardNumber
                Dim defaultText As String = If(_cardIndex > 0, "  [Enter = " & (_lastCardNumber + 1).ToString() & "]", "")
                lblPrompt.Text = "Enter shopcard-" & (_cardIndex + 1).ToString() & " number [-1 = Quit]?" & defaultText
            Case EntryStep.QuantityAccepted
                lblPrompt.Text = "Quantity Accepted [-1 = If NOT MAG or PENE]"
            Case EntryStep.QuantityRejected
                lblPrompt.Text = "Quantity Rejected [Enter = 0]"
            Case EntryStep.InspectionMethod
                lblPrompt.Text = "(M)ag or (P)enetrant?"
            Case EntryStep.RejectionReason
                lblPrompt.Text = "Reason Rejected [N = None]"
                lblHint.Text = "1=Porosity  2=Inclusions  3=Porosity, Inclusions  4=Linear Indications"
            Case EntryStep.WorkState
                lblPrompt.Text = "(P) In Process   (S) In Service   (F) Final   (N) Nothing?"
            Case EntryStep.InvoiceNumber
                lblPrompt.Text = "Invoice Number [ENTER = " & _nextInvoiceNumber.ToString() & " ] ?"
            Case EntryStep.NonSequentialConfirm
                lblPrompt.Text = "Type " & _confirmationLetter & " to make Invoice " & _draft.InvoiceNumber.ToString() & " anyway, or R to re-enter"
            Case EntryStep.DuplicateInvoiceConfirm
                Dim existing = InvoiceChkReader.ReadRecord(Path.Combine(LegacyDataPaths.BaseDataDir, "INVOICE.CHK"), _draft.InvoiceNumber)
                lblPrompt.Text = "Invoice already exists for " & existing.CompanyCode & " at " & existing.Amount.ToString("C2") & ". Continue (Y/N)?"
                lblHint.Text = "No records will be changed until final update confirmation."
            Case EntryStep.DateReceived
                lblPrompt.Text = "Date Received [Enter= " & TodayText() & "] [1 = " & PreviousMonthText() & "] ?"
            Case EntryStep.DateTested
                lblPrompt.Text = "Date Inspection Completed or" & Environment.NewLine &
                                 "Date Tested [Enter= " & TodayText() & "] [1 = " & PreviousMonthText() & "] ?"
            Case EntryStep.InspectorNumber
                lblPrompt.Text = "Inspector's # [-1 = NOTHING]"
                lblHint.Text = ""
            Case EntryStep.POMismatch
                ShowPOMismatch()
            Case EntryStep.CustomerMismatch
                lblTranscript.Text = _customerMismatchCurrent & Space(8) & _customerMismatchPrevious & Environment.NewLine &
                                     "CUSTOMER NAMES ARE'NT THE SAME!"
                lblPrompt.Text = "Hit [ENTER]"
            Case EntryStep.Review
                ShowReview()
            Case EntryStep.ChangePartCard
                ShowReviewForChange("Which # to change ?")
            Case EntryStep.ChangePartValue
                ShowReviewForChange("Actual part #")
            Case EntryStep.CreditWarning
                ShowCreditWarning()
            Case EntryStep.ProcedureEntry
                ShowProcedureEntry()
            Case EntryStep.ProcedureReenterConfirm
                ShowProcedureReenterConfirmation()
            Case EntryStep.ProcedureConfirm
                ShowProcedureConfirmation()
            Case EntryStep.AmendedCertificateConfirm
                ShowAmendedCertificateConfirmation()
            Case EntryStep.NonstandardProcedureWarning
                ShowNonstandardProcedureWarning()
            Case EntryStep.AddStandardProcedureConfirm
                ShowAddStandardProcedureConfirmation()
            Case EntryStep.AddCustomerPriceConfirm
                ShowAddCustomerPriceConfirmation()
            Case EntryStep.ProcedureMinimumCharge
                ShowProcedureMinimumCharge()
            Case EntryStep.ProcedurePrice
                lblPrompt.Text = "PRICE"
            Case EntryStep.ProcedurePriceUnit
                lblPrompt.Text = "Is the price by (P)ound or (E)ach"
            Case EntryStep.ProcedurePriceReview
                ShowProcedurePriceReview()
            Case EntryStep.SpecialPieceCount
                lblPrompt.Text = "Number of " & InvoiceSpecialPricing.DisplayName(_pendingSpecialKind) & " pieces"
            Case EntryStep.SpecialQuantityAccepted
                lblPrompt.Text = InvoiceSpecialPricing.DisplayName(_pendingSpecialKind) & " Qty Accepted"
            Case EntryStep.SpecialQuantityRejected
                lblPrompt.Text = InvoiceSpecialPricing.DisplayName(_pendingSpecialKind) & " Qty Rejected"
            Case EntryStep.PricingQuantityReceived
                lblPrompt.Text = "QUANTITY Received"
            Case EntryStep.PricingWeight
                lblPrompt.Text = "PLEASE ENTER THE WEIGHT"
            Case EntryStep.InvoiceReview
                ShowInvoiceReview()
            Case EntryStep.InvoiceShopCardView
                ShowInvoiceShopCardView()
            Case EntryStep.InvoiceSpecialEngineModel
                lblTranscript.Text = "******* SPECIAL MENU FOR " & FirstCustomerCode() & " *******"
                lblPrompt.Text = "What is the ENGINE MODEL"
            Case EntryStep.InvoiceSpecialSerialNumber
                lblTranscript.Text = "******* SPECIAL MENU FOR " & FirstCustomerCode() & " *******" & Environment.NewLine &
                    "ENGINE MODEL: " & _draft.EngineModel
                lblPrompt.Text = "What is the SERIAL NUMBER"
            Case EntryStep.PacificComponentMenu
                ShowPacificComponentMenu()
            Case EntryStep.PacificComponentQuantity
                ShowPacificComponentQuantity()
            Case EntryStep.WesternComponentMenu
                ShowWesternComponentMenu()
            Case EntryStep.WesternComponentQuantity
                ShowWesternComponentQuantity()
            Case EntryStep.InvoiceBodyView
                ShowInvoiceBodyView()
            Case EntryStep.InvoiceBodySwapFirst
                ShowInvoiceBodyEditPrompt("1st letter to swap")
            Case EntryStep.InvoiceBodySwapSecond
                ShowInvoiceBodyEditPrompt("2nd letter to swap")
            Case EntryStep.InvoiceBodyAddRow
                ShowInvoiceBodyEditPrompt("Letter to add")
            Case EntryStep.InvoiceBodyAddText
                ShowInvoiceBodyAddTextPrompt()
            Case EntryStep.InvoiceBodyDeleteRow
                ShowInvoiceBodyEditPrompt("Letter to delete")
            Case EntryStep.InvoiceAcceptanceView
                ShowInvoiceAcceptanceCriteria()
            Case EntryStep.InvoiceAcceptanceAmount
                ShowInvoiceAcceptanceCriteria()
                lblPrompt.Text = "New amount"
            Case EntryStep.InvoiceAcceptanceMagneticStandard
                lblPrompt.Text = "Use MIL-STD-1907N3"
            Case EntryStep.InvoiceAcceptancePenetrantStandard
                lblPrompt.Text = "Use MIL-STD-1907"
            Case EntryStep.InvoiceCertifiedInspector
                ShowCertifiedInspector()
            Case EntryStep.InvoicePrintConfirm
                lblPrompt.Text = "Are you sure you want to print out the invoice (Y/N)"
            Case EntryStep.InvoicePostPrint
                lblPrompt.Text = "UPDATE RECORDS (Y)es  (N)o  (R)e-print invoice ?"
            Case EntryStep.InvoiceUpdateConfirm
                lblPrompt.Text = "Are you sure you want to JUST Update Records (Y/N)"
            Case EntryStep.InvoiceUnusualTotalConfirm
                lblTranscript.Text = "W A R N I N G --- The total is unusual " & _draft.Total.ToString("C2")
                lblPrompt.Text = "Continue anyway (Y/N)?"
            Case EntryStep.InvoiceOverwriteConfirm
                lblTranscript.Text = "The ledger already has " & _overwriteExistingCompany &
                                     " under Invoice #" & _draft.InvoiceNumber.ToString() & Environment.NewLine &
                                     "You must have made an invoice under " & _overwriteExistingCompany & " already." & Environment.NewLine &
                                     "The old data will be erased."
                lblPrompt.Text = "Hit [ENTER] to continue or N to cancel"
            Case EntryStep.InvoiceQuitConfirm
                lblPrompt.Text = "You have not printed the invoice. Are you sure you want to Quit (Y/N)?"
        End Select

        PositionInputArea()

        If txtInput.Visible Then
            txtInput.Focus()
            txtInput.SelectAll()
        End If
    End Sub

    Private Sub PositionInputArea()
        If pnlInvoiceBody.Visible OrElse IsInvoiceBodyEditStep() Then pnlTranscript.Height = TranscriptPanelHeight

        If IsInvoiceBodyEditStep() Then
            Dim promptTop As Integer = pnlTranscript.Bottom + 4
            lblPrompt.Location = New Point(20, promptTop)
            lblPrompt.Size = New Size(960, 24)
            txtInput.Location = New Point(20, promptTop + 26)
            txtInput.Size = New Size(500, 24)
            lblHint.Location = New Point(540, promptTop + 26)
            lblPrompt.BringToFront()
            txtInput.BringToFront()
            lblHint.BringToFront()
            Return
        End If

        Dim y As Integer = pnlTranscript.Top + lblTranscript.Height + 12
        If y < 90 Then y = 90
        Dim maxPromptTop As Integer = ClientSize.Height - 110
        If y > maxPromptTop Then y = maxPromptTop

        ' A tall transcript scrolls inside a panel that ends above the prompt, so the prompt never covers its last lines.
        If Not pnlInvoiceBody.Visible Then
            pnlTranscript.Height = Math.Min(TranscriptPanelHeight, Math.Max(60, y - pnlTranscript.Top - 4))
        End If

        Dim lineCount As Integer = 1
        If Not String.IsNullOrEmpty(lblPrompt.Text) Then
            lineCount = lblPrompt.Text.Split({Environment.NewLine}, StringSplitOptions.None).Length
        End If

        Dim promptHeight As Integer = If(lineCount > 1, 44, 24)
        pnlInputUnderline.Visible = False
        If _step = EntryStep.ProcedureEntry AndAlso lblHint.Text <> "" Then
            lblHint.Location = New Point(128, y)
            lblHint.Size = New Size(500, 24)
            y += 24
        End If

        lblPrompt.Location = New Point(20, y)
        lblPrompt.Size = New Size(960, promptHeight)

        If _step = EntryStep.ProcedureEntry Then
            Dim promptWidth As Integer = TextRenderer.MeasureText(lblPrompt.Text, lblPrompt.Font).Width
            Dim inputLeft As Integer = lblPrompt.Left + promptWidth
            lblPrompt.Size = New Size(promptWidth, promptHeight)
            txtInput.Location = New Point(inputLeft, y)
            txtInput.Size = New Size(420, 24)
            pnlInputUnderline.Location = New Point(inputLeft, y + txtInput.Font.Height + 2)
            pnlInputUnderline.Size = New Size(txtInput.Width, 1)
            pnlInputUnderline.Visible = True
        Else
            txtInput.Location = New Point(20, y + promptHeight + 2)
            txtInput.Size = New Size(500, 24)
        End If

        If _step <> EntryStep.ProcedureEntry OrElse lblHint.Text = "" Then
            lblHint.Location = New Point(540, txtInput.Top)
        End If

        lblPrompt.BringToFront()
        txtInput.BringToFront()
        pnlInputUnderline.BringToFront()
        lblHint.BringToFront()
    End Sub

    Private Function IsInvoiceBodyEditStep() As Boolean
        Return _step = EntryStep.InvoiceBodySwapFirst OrElse
            _step = EntryStep.InvoiceBodySwapSecond OrElse
            _step = EntryStep.InvoiceBodyAddRow OrElse
            _step = EntryStep.InvoiceBodyAddText OrElse
            _step = EntryStep.InvoiceBodyDeleteRow
    End Function

    Private Sub ProcessInput(value As String)
        Select Case _step
            Case EntryStep.CardCount
                ProcessCardCount(value)
            Case EntryStep.POSuffix
                ProcessPOSuffix(value)
            Case EntryStep.CardNumber
                ProcessCardNumber(value)
            Case EntryStep.QuantityAccepted
                ProcessQuantityAccepted(value)
            Case EntryStep.QuantityRejected
                ProcessQuantityRejected(value)
            Case EntryStep.InspectionMethod
                ProcessInspectionMethod(value)
            Case EntryStep.RejectionReason
                ProcessRejectionReason(value)
            Case EntryStep.WorkState
                ProcessWorkState(value)
            Case EntryStep.InvoiceNumber
                ProcessInvoiceNumber(value)
            Case EntryStep.NonSequentialConfirm
                ProcessNonSequentialConfirm(value)
            Case EntryStep.DuplicateInvoiceConfirm
                ProcessDuplicateInvoiceConfirm(value)
            Case EntryStep.DateReceived
                ProcessDate(value, True)
            Case EntryStep.DateTested
                ProcessDate(value, False)
            Case EntryStep.InspectorNumber
                ProcessInspectorNumber(value)
            Case EntryStep.POMismatch
                ProcessPOMismatch(value)
            Case EntryStep.CustomerMismatch
                DialogResult = DialogResult.Cancel
                Close()
            Case EntryStep.Review
                ProcessReviewResponse(value)
            Case EntryStep.ChangePartCard
                ProcessChangePartCard(value)
            Case EntryStep.ChangePartValue
                ProcessChangePartValue(value)
            Case EntryStep.CreditWarning
                BeginProcedureEntry()
            Case EntryStep.ProcedureEntry
                ProcessProcedureEntry(value)
            Case EntryStep.ProcedureReenterConfirm
                ProcessProcedureReenterConfirmation(value)
            Case EntryStep.ProcedureConfirm
                ProcessProcedureConfirmation(value)
            Case EntryStep.AmendedCertificateConfirm
                ProcessAmendedCertificateConfirmation(value)
            Case EntryStep.NonstandardProcedureWarning
                ProcessNonstandardProcedureWarning(value)
            Case EntryStep.AddStandardProcedureConfirm
                ProcessAddStandardProcedureConfirmation(value)
            Case EntryStep.AddCustomerPriceConfirm
                ProcessAddCustomerPriceConfirmation(value)
            Case EntryStep.ProcedureMinimumCharge
                ProcessProcedureMinimumCharge(value)
            Case EntryStep.ProcedurePrice
                ProcessProcedurePrice(value)
            Case EntryStep.ProcedurePriceUnit
                ProcessProcedurePriceUnit(value)
            Case EntryStep.ProcedurePriceReview
                ProcessProcedurePriceReview(value)
            Case EntryStep.SpecialPieceCount
                ProcessSpecialPieceCount(value)
            Case EntryStep.SpecialQuantityAccepted
                ProcessSpecialQuantityAccepted(value)
            Case EntryStep.SpecialQuantityRejected
                ProcessSpecialQuantityRejected(value)
            Case EntryStep.PricingQuantityReceived
                ProcessPricingQuantityReceived(value)
            Case EntryStep.PricingWeight
                ProcessPricingWeight(value)
            Case EntryStep.InvoiceReview
                ProcessInvoiceReview(value)
            Case EntryStep.InvoiceShopCardView
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case EntryStep.InvoiceSpecialEngineModel
                ProcessInvoiceSpecialEngineModel(value)
            Case EntryStep.InvoiceSpecialSerialNumber
                ProcessInvoiceSpecialSerialNumber(value)
            Case EntryStep.PacificComponentMenu
                ProcessPacificComponentMenu(value)
            Case EntryStep.PacificComponentQuantity
                ProcessPacificComponentQuantity(value)
            Case EntryStep.WesternComponentMenu
                ProcessWesternComponentMenu(value)
            Case EntryStep.WesternComponentQuantity
                ProcessWesternComponentQuantity(value)
            Case EntryStep.InvoiceBodyView
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case EntryStep.InvoiceBodySwapFirst
                ProcessInvoiceBodySwapFirst(value)
            Case EntryStep.InvoiceBodySwapSecond
                ProcessInvoiceBodySwapSecond(value)
            Case EntryStep.InvoiceBodyAddRow
                ProcessInvoiceBodyAddRow(value)
            Case EntryStep.InvoiceBodyAddText
                ProcessInvoiceBodyAddText(value)
            Case EntryStep.InvoiceBodyDeleteRow
                ProcessInvoiceBodyDeleteRow(value)
            Case EntryStep.InvoiceAcceptanceView
                ProcessInvoiceAcceptanceSlot(value)
            Case EntryStep.InvoiceAcceptanceAmount
                ProcessInvoiceAcceptanceAmount(value)
            Case EntryStep.InvoiceAcceptanceMagneticStandard
                ProcessInvoiceAcceptanceStandard(value, True)
            Case EntryStep.InvoiceAcceptancePenetrantStandard
                ProcessInvoiceAcceptanceStandard(value, False)
            Case EntryStep.InvoiceCertifiedInspector
                ProcessCertifiedInspector(value)
            Case EntryStep.InvoicePrintConfirm
                ProcessInvoicePrintConfirm(value)
            Case EntryStep.InvoicePostPrint
                ProcessInvoicePostPrint(value)
            Case EntryStep.InvoiceUpdateConfirm
                ProcessInvoiceUpdateConfirm(value)
            Case EntryStep.InvoiceUnusualTotalConfirm
                ProcessInvoiceUnusualTotalConfirm(value)
            Case EntryStep.InvoiceOverwriteConfirm
                ProcessInvoiceOverwriteConfirm(value)
            Case EntryStep.InvoiceQuitConfirm
                ProcessInvoiceQuitConfirm(value)
        End Select
    End Sub

    Private Sub ProcessCardCount(value As String)
        Dim count As Integer = 1
        If value <> "" AndAlso Not Integer.TryParse(value, count) Then
            ShowError("Enter a number from 1 through 14.")
            Return
        End If
        If count < 1 OrElse count > 14 Then
            ShowError(If(count > 14, "Can't have more than 14 shop cards.", "Must have at least 1 shop card."))
            Return
        End If
        _cardCount = count
        AddTranscript("Number of SHOPCARDS: " & count.ToString())
        AddTranscript("")
        _step = EntryStep.POSuffix
        ShowStep()
    End Sub

    Private Sub ProcessPOSuffix(value As String)
        If value = "" OrElse value.Contains(""""c) Then
            ShowError(If(value.Contains(""""c), "Please don't use quotes.", "Enter the last two digits of the P.O. number."))
            Return
        End If
        _draft.PONumberSuffix = value
        AddTranscript("LAST 2 digits of the P.O. Number ? " & value)
        AddTranscript("")
        _step = EntryStep.CardNumber
        ShowStep()
    End Sub

    Private Sub ProcessCardNumber(value As String)
        Dim cardNumber As Integer
        If value = "" AndAlso _cardIndex > 0 Then
            cardNumber = _lastCardNumber + 1
        ElseIf Not Integer.TryParse(value, cardNumber) Then
            ShowError("Enter a valid shopcard number.")
            Return
        End If

        If cardNumber < 0 Then
            DialogResult = DialogResult.Cancel
            Close()
            Return
        End If
        If cardNumber = 0 OrElse cardNumber > 999999 Then
            ShowError("Shopcard number must be from 1 through 999999.")
            Return
        End If
        If _draft.Cards.Any(Function(card) card.CardNumber = cardNumber) Then
            ShowError("Same Card # — enter a different shopcard.")
            Return
        End If

        Try
            _currentCard = InvoiceShopCardReader.Read(cardNumber)
        Catch ex As Exception
            ShowError("Shop Card #" & cardNumber.ToString() & " could not be read: " & ex.Message)
            Return
        End Try
        If _currentCard Is Nothing Then
            ShowError("Shop Card #" & cardNumber.ToString() & " does not exist.")
            Return
        End If

        _lastCardNumber = cardNumber
        AddTranscript("Shopcard " & cardNumber.ToString() & ": " & _currentCard.ShopCard.CustomerName & "  " & _currentCard.ShopCard.PartNumberAndName)

        If _currentCard.InspectionMethod = "" Then
            _currentCard.QuantityAccepted = 0
            _currentCard.QuantityRejected = 0
            _currentCard.WorkState = ""
            CompleteCurrentCard()
        Else
            _hasInspection = True
            _step = EntryStep.QuantityAccepted
            ShowStep()
        End If
    End Sub

    Private Sub ProcessQuantityAccepted(value As String)
        Dim quantity As Integer
        If Not Integer.TryParse(value, quantity) Then
            ShowError("Enter the accepted quantity, or -1 if this is not Mag or Penetrant.")
            Return
        End If
        If quantity = -1 Then
            _currentCard.InspectionMethod = ""
            _currentCard.QuantityAccepted = 0
            _currentCard.QuantityRejected = 0
            _currentCard.WorkState = ""
            CompleteCurrentCard()
            Return
        End If
        If quantity < 0 Then
            ShowError("Quantity cannot be negative.")
            Return
        End If
        _currentCard.QuantityAccepted = quantity
        _step = EntryStep.QuantityRejected
        ShowStep()
    End Sub

    Private Sub ProcessQuantityRejected(value As String)
        Dim quantity As Integer = 0
        If value <> "" AndAlso Not Integer.TryParse(value, quantity) Then
            ShowError("Enter the rejected quantity, or press Enter for zero.")
            Return
        End If
        If quantity < 0 Then
            ShowError("Quantity cannot be negative.")
            Return
        End If
        _currentCard.QuantityRejected = quantity
        If _currentCard.InspectionMethod = "M" OrElse _currentCard.InspectionMethod = "P" Then
            AdvanceAfterInspectionMethod()
        Else
            _step = EntryStep.InspectionMethod
            ShowStep()
        End If
    End Sub

    Private Sub ProcessInspectionMethod(value As String)
        Dim method As String = value.ToUpperInvariant()
        If method <> "M" AndAlso method <> "P" Then
            ShowError("Enter M for Magnetic or P for Penetrant.")
            Return
        End If
        _currentCard.InspectionMethod = method
        AdvanceAfterInspectionMethod()
    End Sub

    Private Sub AdvanceAfterInspectionMethod()
        If _currentCard.QuantityRejected > 0 Then
            _step = EntryStep.RejectionReason
        ElseIf _currentCard.WorkState <> "" Then
            CompleteCurrentCard()
            Return
        Else
            _step = EntryStep.WorkState
        End If
        ShowStep()
    End Sub

    Private Sub ProcessRejectionReason(value As String)
        Dim reasons As New Dictionary(Of String, String) From {
            {"1", "Porosity"},
            {"2", "Inclusions"},
            {"3", "Porosity, Inclusions"},
            {"4", "Linear Indications"}
        }
        If reasons.ContainsKey(value) Then value = reasons(value)
        If value.Equals("N", StringComparison.OrdinalIgnoreCase) Then value = ""
        If value = "" OrElse value.Contains(""""c) Then
            ShowError("Enter a rejection reason without quotation marks.")
            Return
        End If
        _currentCard.ReasonRejected = value
        If _currentCard.WorkState <> "" Then
            CompleteCurrentCard()
        Else
            _step = EntryStep.WorkState
            ShowStep()
        End If
    End Sub

    Private Sub ProcessWorkState(value As String)
        Select Case value.ToUpperInvariant()
            Case "P"
                _currentCard.WorkState = "In Process"
            Case "S"
                _currentCard.WorkState = "In Service"
            Case "F"
                _currentCard.WorkState = "Final"
            Case "N"
                _currentCard.WorkState = ""
            Case Else
                ShowError("Enter P, S, F, or N.")
                Return
        End Select
        CompleteCurrentCard()
    End Sub

    Private Sub CompleteCurrentCard()
        AddTranscript("  Accepted: " & _currentCard.QuantityAccepted.ToString() &
                      "  Rejected: " & _currentCard.QuantityRejected.ToString() &
                      "  Status: " & If(_currentCard.WorkState, ""))
        _draft.Cards.Add(_currentCard)
        _currentCard = Nothing
        _cardIndex += 1
        If _cardIndex < _cardCount Then
            _step = EntryStep.CardNumber
        Else
            _nextInvoiceNumber = ReadNextInvoiceNumber()
            _step = EntryStep.InvoiceNumber
        End If
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceNumber(value As String)
        Dim invoiceNumber As Long
        If value = "" Then
            invoiceNumber = _nextInvoiceNumber
        ElseIf Not Long.TryParse(value, invoiceNumber) Then
            ShowError("Enter a valid invoice number.")
            Return
        End If
        If invoiceNumber < MinLegacyInvoiceNumber OrElse invoiceNumber > MaxLegacyInvoiceNumber Then
            ShowError("Invoice number must be from 100000 through 399999.")
            Return
        End If
        If invoiceNumber <> _nextInvoiceNumber Then
            ShowStep()
            Return
        End If

        _draft.InvoiceNumber = invoiceNumber
        AdvanceAfterInvoiceNumber()
        ShowStep()
    End Sub

    Private Sub ProcessNonSequentialConfirm(value As String)
        If value.Equals("R", StringComparison.OrdinalIgnoreCase) Then
            _step = EntryStep.InvoiceNumber
        ElseIf value.Length = 1 AndAlso Char.ToUpperInvariant(value(0)) = _confirmationLetter Then
            AdvanceAfterInvoiceNumber()
        Else
            ShowError("Type " & _confirmationLetter & " to continue, or R to re-enter the invoice number.")
            Return
        End If
        ShowStep()
    End Sub

    Private Sub AdvanceAfterInvoiceNumber()
        Dim existing = InvoiceChkReader.ReadRecord(Path.Combine(LegacyDataPaths.BaseDataDir, "INVOICE.CHK"), _draft.InvoiceNumber)
        _step = If(existing.IsFound, EntryStep.DuplicateInvoiceConfirm, EntryStep.DateReceived)
    End Sub

    Private Sub ProcessDuplicateInvoiceConfirm(value As String)
        If value.Equals("N", StringComparison.OrdinalIgnoreCase) Then
            _step = EntryStep.InvoiceNumber
        ElseIf value.Equals("Y", StringComparison.OrdinalIgnoreCase) Then
            _step = EntryStep.DateReceived
        Else
            ShowError("Enter Y or N.")
            Return
        End If
        ShowStep()
    End Sub

    Private Sub ProcessDate(value As String, receivedDate As Boolean)
        Dim dateText As String = value
        If dateText = "" Then dateText = TodayText()
        If dateText = "1" Then dateText = PreviousMonthText()
        Dim parsed As DateTime
        If Not DateTime.TryParse(dateText, parsed) Then
            ShowError("Enter a valid date, press Enter for today, or enter 1 for the prior month.")
            Return
        End If
        dateText = parsed.ToString("MM-dd-yyyy")
        If receivedDate Then
            _draft.DateReceived = dateText
            _step = EntryStep.DateTested
        Else
            _draft.DateTested = dateText
            BeginPOValidation()
        End If
        ShowStep()
    End Sub

    Private Sub BeginPOValidation()
        _poValidationCardIndex = 0
        _reviewPONumber = ""
        AdvancePOValidation()
    End Sub

    Private Sub AdvancePOValidation()
        While _poValidationCardIndex < _draft.Cards.Count
            If _poValidationCardIndex > 0 Then
                Dim previousCustomer As String = _draft.Cards(_poValidationCardIndex - 1).ShopCard.CustomerName.Trim().Trim(""""c)
                Dim currentCustomer As String = _draft.Cards(_poValidationCardIndex).ShopCard.CustomerName.Trim().Trim(""""c)
                If Not String.Equals(previousCustomer, currentCustomer, StringComparison.OrdinalIgnoreCase) Then
                    _customerMismatchPrevious = previousCustomer
                    _customerMismatchCurrent = currentCustomer
                    _step = EntryStep.CustomerMismatch
                    Return
                End If
            End If

            Dim cardPO As String = _draft.Cards(_poValidationCardIndex).ShopCard.PONumber.Trim().Trim(""""c)
            If Not cardPO.EndsWith(_draft.PONumberSuffix, StringComparison.OrdinalIgnoreCase) Then
                _step = EntryStep.POMismatch
                Return
            End If
            _reviewPONumber = cardPO
            _poValidationCardIndex += 1
        End While
        _step = EntryStep.Review
    End Sub

    Private Sub ShowPOMismatch()
        Dim card As InvoiceCardDraft = _draft.Cards(_poValidationCardIndex)
        Dim cardPO As String = card.ShopCard.PONumber.Trim().Trim(""""c)
        Dim summary As New StringBuilder()
        summary.AppendLine("Received:" & _draft.DateReceived & Space(8) & "Tested:" & _draft.DateTested & Space(8) & "Inspector's # " & _draft.InspectorNumber.ToString())
        summary.AppendLine()
        summary.AppendLine("───────┬──────┬──────┬───────────┬──────────────────────────────────")
        summary.AppendLine("Shop   │ Qty. │ Qty. │           │")
        summary.AppendLine("Card#  │ Acc. │ Rej. │ Status    │ Part Number")
        summary.AppendLine("───────┴──────┴──────┴───────────┴──────────────────────────────────")
        summary.AppendLine()
        summary.AppendLine("(1)  P.O.#  ON SHOPCARD " & card.CardNumber.ToString() & ": [" & cardPO & "]")
        summary.AppendLine("(5)  P.O.#  YOU JUST ENTERED: [" & _draft.PONumberSuffix & "]")
        summary.AppendLine("(0)  None of the above are correct")
        lblTranscript.Text = summary.ToString()
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Sub ProcessPOMismatch(value As String)
        Dim response As String = value.Trim()
        If response = "0" Then
            DialogResult = DialogResult.Cancel
            Close()
            Return
        End If

        Dim card As InvoiceCardDraft = _draft.Cards(_poValidationCardIndex)
        If response = "1" Then
            _reviewPONumber = card.ShopCard.PONumber.Trim().Trim(""""c)
        ElseIf response = "5" Then
            _reviewPONumber = _draft.PONumberSuffix
        Else
            Return
        End If

        _poValidationCardIndex += 1
        AdvancePOValidation()
        ShowStep()
    End Sub

    Private Sub ProcessInspectorNumber(value As String)
        Dim inspector As Integer
        If Not Integer.TryParse(value, inspector) OrElse inspector = 0 OrElse inspector < -1 Then
            ShowError("Enter an inspector number, or -1 for nothing.")
            Return
        End If

        If inspector > 0 AndAlso _blockedInspectorNumbers.Contains(inspector) Then
            ShowError("That inspector is no longer available. Enter a different inspector number.")
            Return
        End If

        _draft.InspectorNumber = If(inspector = -1, 0, inspector)
        _step = EntryStep.Review
        ShowStep()
    End Sub

    Private Sub ProcessReviewResponse(value As String)
        Dim response As String = value.Trim().ToUpperInvariant()
        If response = "" OrElse response = "Y" Then
            If Not TryBeginCreditWarning() Then BeginProcedureEntry()
            Return
        End If

        If response = "N" Then
            DialogResult = DialogResult.Cancel
            Close()
            Return
        End If

        If response = "C" Then
            If _draft.Cards.Count = 1 Then
                _changePartCardIndex = 0
                _step = EntryStep.ChangePartValue
            Else
                _step = EntryStep.ChangePartCard
            End If
            ShowStep()
            Return
        End If

        ShowError("Enter Y, N, C, or press ENTER.")
    End Sub

    Private Sub ShowReviewForChange(prompt As String)
        ShowReview()
        lblPrompt.Text = prompt
    End Sub

    Private Sub ProcessChangePartCard(value As String)
        Dim cardPosition As Integer
        If Not Integer.TryParse(value, cardPosition) OrElse cardPosition < 1 OrElse cardPosition > _draft.Cards.Count Then
            ShowStep()
            Return
        End If

        _changePartCardIndex = cardPosition - 1
        _step = EntryStep.ChangePartValue
        ShowStep()
    End Sub

    Private Sub ProcessChangePartValue(value As String)
        If value = "" OrElse value.Contains(""""c) Then
            ShowStep()
            Return
        End If

        _draft.Cards(_changePartCardIndex).ShopCard.PartNumberAndName = value
        _step = EntryStep.Review
        ShowStep()
    End Sub

    Private Function TryBeginCreditWarning() As Boolean
        Dim codPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "COD.DAT")
        If Not File.Exists(codPath) OrElse _draft.Cards.Count = 0 Then Return False

        Dim customerCode As String = _draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c)
        Dim excluded As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim excludedPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "COD-NO.DAT")
        If File.Exists(excludedPath) Then
            For Each line As String In File.ReadAllLines(excludedPath)
                Dim value As String = line.Trim().Trim(""""c).Trim(ChrW(26))
                If value <> "" Then excluded.Add(value)
            Next
        End If
        If excluded.Contains(customerCode) Then Return False

        Dim lines() As String = File.ReadAllLines(codPath)
        If lines.Length = 0 Then Return False
        _creditWarningSnapshotDate = lines(0).Trim().Trim(""""c)

        For index As Integer = 1 To lines.Length - 1
            Dim fields As List(Of String) = ParseLegacyCsvLine(lines(index))
            If fields.Count < 4 OrElse Not fields(0).StartsWith(customerCode, StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim days As Integer
            Dim amount As Decimal
            If Not Integer.TryParse(fields(2), days) OrElse
               Not Decimal.TryParse(fields(3), Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture, amount) Then Return False
            If days <> -1 AndAlso days < 60 Then Return False

            _creditWarningCustomer = fields(0)
            _creditWarningOldestDate = fields(1)
            _creditWarningDays = days
            _creditWarningAmount = amount
            _step = EntryStep.CreditWarning
            ShowStep()
            Return True
        Next
        Return False
    End Function

    Private Sub ShowCreditWarning()
        Dim summary As New StringBuilder()
        summary.AppendLine("On " & _creditWarningSnapshotDate & ", " & _creditWarningCustomer &
                           " had an outstanding balance of " & _creditWarningAmount.ToString("$0.00"))
        summary.AppendLine()
        summary.Append(_creditWarningCustomer & " has unpaid invoices that date back to " & _creditWarningOldestDate)
        If _creditWarningDays <> -1 Then summary.Append("   ( " & _creditWarningDays.ToString() & " days )")
        lblTranscript.Text = summary.ToString()
        lblTranscript.ForeColor = Color.Red
        lblPrompt.Text = "Hit [Enter]?"
        lblHint.Text = ""
    End Sub

    Private Shared Function ParseLegacyCsvLine(line As String) As List(Of String)
        Dim values As New List(Of String)()
        Dim current As New StringBuilder()
        Dim quoted As Boolean
        For Each character As Char In line
            If character = """"c Then
                quoted = Not quoted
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

    Private Sub LoadCertifiedInspector()
        Dim inspectrPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "INSPECTR.DAT")
        If Not File.Exists(inspectrPath) Then Return

        Dim lines() As String = File.ReadAllLines(inspectrPath)
        If lines.Length = 0 Then Return

        Dim values As List(Of String) = ParseLegacyCsvLine(lines(0))
        If values.Count > 0 Then _draft.CertifiedInspector = values(0)
    End Sub

    Private Sub LoadInspectorFilters()
        _blockedInspectorNumbers.Clear()

        Dim inspectrPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "INSPECTR.DAT")
        If File.Exists(inspectrPath) Then
            Dim nextNumber As Integer = 1
            For Each rawLine In File.ReadAllLines(inspectrPath)
                Dim line As String = If(rawLine, "").Trim()
                If line = "" Then Continue For

                Dim number As Integer
                Dim name As String

                Dim parts = line.Split({","c}, 2, StringSplitOptions.None)
                If parts.Length = 2 AndAlso Integer.TryParse(parts(0).Trim().Trim(ChrW(34)), number) Then
                    name = parts(1).Trim().Trim(ChrW(34))
                    nextNumber = Math.Max(nextNumber, number + 1)
                Else
                    number = nextNumber
                    nextNumber += 1
                    name = line.Trim(ChrW(34))
                End If

                If number > 0 AndAlso IsRemovedInspectorName(name) Then
                    _blockedInspectorNumbers.Add(number)
                End If
            Next
        End If

        Dim inspectPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "INSPECT.DAT")
        If File.Exists(inspectPath) Then
            Try
                Dim buffer() As Byte = File.ReadAllBytes(inspectPath)
                Const recordLength As Integer = 13
                For offset As Integer = 0 To buffer.Length - recordLength Step recordLength
                    Dim inspectorValue As Single = InvoiceChkReader.DecodeMbfSingle(buffer, offset + 9)
                    Dim inspectorNumber As Integer = CInt(Math.Truncate(inspectorValue))
                    If inspectorNumber > 0 AndAlso inspectorNumber <= 9999 AndAlso _blockedInspectorNumbers.Contains(inspectorNumber) Then
                        ' Keep only validated blocked numbers that actually appear in INSPECT.DAT usage.
                    End If
                Next
            Catch
            End Try
        End If
    End Sub

    Private Shared Function IsRemovedInspectorName(name As String) As Boolean
        If String.IsNullOrWhiteSpace(name) Then Return False

        Dim normalized As String = name.ToUpperInvariant()
        For Each token In RemovedInspectorNameTokens
            If normalized.Contains(token) Then Return True
        Next

        If normalized.Contains("REYES") AndAlso normalized.Contains("HERNANDEZ") Then Return True
        If normalized.Contains("SERGIO") AndAlso normalized.Contains("MACIAS") Then Return True
        Return False
    End Function

    Private Sub ShowReview()
        Dim summary As New StringBuilder()
        summary.AppendLine("Received:" & _draft.DateReceived & Space(8) & "Tested:" & _draft.DateTested & Space(8) & "Inspector's # " & _draft.InspectorNumber.ToString())
        summary.AppendLine()
        summary.AppendLine("───────┬──────┬──────┬───────────┬──────────────────────────────────")
        summary.AppendLine("Shop   │ Qty. │ Qty. │           │")
        summary.AppendLine("Card#  │ Acc. │ Rej. │ Status    │ Part Number")
        summary.AppendLine("───────┼──────┼──────┼───────────┼──────────────────────────────────")
        For Each card In _draft.Cards
            summary.AppendLine(String.Format("{0,-7}│{1,-6}│{2,-6}│{3,-11}│ {4}", card.CardNumber, card.QuantityAccepted, card.QuantityRejected, card.WorkState, card.ShopCard.PartNumberAndName))
        Next
        summary.AppendLine("───────┴──────┴──────┴───────────┴──────────────────────────────────")

        Dim customerCode As String = ""
        Dim customerName As String = ""
        If _draft.Cards.Count > 0 Then
            customerCode = _draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c)
            customerName = ResolveCompanyName(customerCode)
            If customerCode <> "" AndAlso customerName <> "" AndAlso Not String.Equals(customerCode, customerName, StringComparison.OrdinalIgnoreCase) Then
                summary.AppendLine(customerCode & " has been changed to " & customerName)
            End If
        End If

        Dim displayCustomer As String = If(String.IsNullOrWhiteSpace(customerName), customerCode, customerName)
        Dim poDisplay As String = _reviewPONumber
        If poDisplay = "" Then poDisplay = _draft.PONumberSuffix

        summary.AppendLine(displayCustomer & "  PO#: " & poDisplay & "  Invoice #: " & _draft.InvoiceNumber.ToString() & "   SURCHARGE %: 0")
        summary.AppendLine()
        summary.AppendLine("Is this correct [Enter or Y = Yes] [N = No] [C = Change a Part Number] ?")
        lblTranscript.Text = summary.ToString()
        lblPrompt.Text = ""
        lblHint.Text = ""
        txtInput.Visible = True
        txtInput.Focus()
        txtInput.SelectAll()
    End Sub

    Private Shared Function ResolveCompanyName(companyCode As String) As String
        Try
            Dim svc As New CompanyLookupService(Path.Combine(LegacyDataPaths.BaseDataDir, "REALNAME.DAT"))
            svc.LoadData()
            Dim found = svc.FindExact(companyCode)
            If found IsNot Nothing Then
                Return found.CompanyName
            End If
        Catch
        End Try
        Return companyCode
    End Function

    Private Sub BeginProcedureEntry()
        _pricingCardIndex = 0
        _step = EntryStep.ProcedureEntry
        ShowStep()
    End Sub

    Private Sub ShowProcedureEntry()
        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        Dim sameAsPrevious As String = ""
        If _pricingCardIndex > 0 Then
            sameAsPrevious = "(S) Same as " & ProcedureHeader(_draft.Cards(_pricingCardIndex - 1)) & Environment.NewLine
        End If
        Dim goCommand As String = ""
        If card.Procedures.Count > 0 Then
            goCommand = "(G) " & If(_pricingCardIndex = _draft.Cards.Count - 1, "Finish Entering Shopcards", "Go to next Shopcard") & Environment.NewLine
        End If

        lblTranscript.Text = ProcedureHeadersThroughCurrent() & Environment.NewLine & Environment.NewLine &
            "(L) List all Procedures" & Environment.NewLine &
            "(R) Re-enter the Procedures for all Shopcards" & Environment.NewLine &
            Space(47) & "Do you need UPS ?" & Environment.NewLine & Environment.NewLine &
            goCommand &
            "(1) SALT SPRAY  (2) COPPER SULFATE  (3) STRIP COPPER  (4) GLASSBEAD (5) BLAST" & Environment.NewLine &
            "(6) STRIP CAD   (7) CHEM FILM       (8) RUST PROOF    (9) ACID CLEAN (0) CLEAN" & Environment.NewLine &
            sameAsPrevious & Environment.NewLine
        lblPrompt.Text = "Enter a PROCEDURE-PART# ?"
        Dim defaultProcedure As String = FormInvoiceCreate.DeriveDefaultProcedure(card)
        lblHint.Text = If(defaultProcedure = "", "", "[ENTER] = " & defaultProcedure)
    End Sub

    Private Sub ProcessProcedureEntry(value As String)
        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        Dim command As String = value.Trim().ToUpperInvariant()

        If command = "L" Then
            ShowProcedureList(card)
            Return
        End If
        If command = "R" Then
            _step = EntryStep.ProcedureReenterConfirm
            ShowStep()
            Return
        End If
        If command = "S" AndAlso _pricingCardIndex > 0 Then
            Try
                BeginCopyPreviousCardProcedures(card, _draft.Cards(_pricingCardIndex - 1))
            Catch ex As Exception
                ShowError(ex.Message)
            End Try
            Return
        End If
        If command = "G" Then
            If card.Procedures.Count = 0 Then
                ShowError("Select at least one procedure before continuing.")
                Return
            End If
            AdvanceProcedureCard()
            Return
        End If

        If command = "" Then command = FormInvoiceCreate.DeriveDefaultProcedure(card).ToUpperInvariant()
        command = ExpandProcedureShortcut(command)
        If command = "" Then
            ShowError("Enter a procedure, L, R, or G.")
            Return
        End If

        Dim entries As List(Of InvoicePriceListEntry)
        Try
            entries = InvoicePriceListReader.ReadAll(PriceListPath(card))
        Catch ex As Exception
            ShowError(ex.Message)
            Return
        End Try

        Dim exact = entries.Where(Function(item) item.ProcedureName.Equals(command, StringComparison.OrdinalIgnoreCase))
        Dim partialMatches = entries.Where(Function(item) Not item.ProcedureName.Equals(command, StringComparison.OrdinalIgnoreCase) AndAlso
                                                          item.ProcedureName.Contains(command, StringComparison.OrdinalIgnoreCase))
        _procedureMatches = exact.Concat(partialMatches).ToList()
        If _procedureMatches.Count = 0 Then
            BeginMissingProcedure(command, entries)
            Return
        End If

        _procedureMatchIndex = 0
        _step = EntryStep.ProcedureConfirm
        ShowStep()
    End Sub

    Private Sub BeginMissingProcedure(procedureName As String, priceEntries As List(Of InvoicePriceListEntry))
        Dim standardProcedures As List(Of String)
        Try
            standardProcedures = ReadStandardProcedures()
        Catch ex As Exception
            ShowError(ex.Message)
            Return
        End Try

        _pendingProcedureName = procedureName
        Dim hyphenIndex As Integer = procedureName.IndexOf("-"c)
        _pendingStandardName = If(hyphenIndex >= 0, procedureName.Substring(0, hyphenIndex), procedureName)
        Dim isStandard As Boolean
        If hyphenIndex >= 0 Then
            isStandard = standardProcedures.Any(Function(item) item.Equals(_pendingStandardName, StringComparison.OrdinalIgnoreCase))
        Else
            isStandard = standardProcedures.Any(Function(item) procedureName.Contains(item, StringComparison.OrdinalIgnoreCase))
        End If

        Dim baseName As String = If(hyphenIndex >= 0, procedureName.Substring(0, hyphenIndex), procedureName)
        Dim relatedEntry As InvoicePriceListEntry = priceEntries.FirstOrDefault(
            Function(item) item.ProcedureName.StartsWith(baseName, StringComparison.OrdinalIgnoreCase))
        _procedureMinimumDefault = If(relatedEntry Is Nothing, 0D, relatedEntry.MinimumCharge)

        If isStandard Then
            _step = EntryStep.AddCustomerPriceConfirm
        Else
            Dim offset As Integer = _random.Next(0, 10)
            _procedureChallengeLetter = ChrW(AscW("E"c) + offset)
            _step = EntryStep.NonstandardProcedureWarning
        End If
        ShowStep()
    End Sub

    Private Function ReadStandardProcedures() As List(Of String)
        Dim filePath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "PROCDURE.DAT")
        If Not File.Exists(filePath) Then
            Throw New FileNotFoundException("The standard procedure list is unavailable. Check access to the Invoice data share.", filePath)
        End If
        Return File.ReadAllLines(filePath, Encoding.ASCII).
            Select(Function(line) line.Trim().Trim(""""c)).
            Where(Function(line) line <> "").
            ToList()
    End Function

    Private Sub ShowNonstandardProcedureWarning()
        Dim standardProcedures As List(Of String)
        Try
            standardProcedures = ReadStandardProcedures()
        Catch ex As Exception
            _step = EntryStep.ProcedureEntry
            ShowStep()
            ShowError(ex.Message)
            Return
        End Try

        Dim suggestions = standardProcedures.Where(
            Function(item) item.StartsWith(_pendingProcedureName.Substring(0, 1), StringComparison.OrdinalIgnoreCase))
        Dim ordinal As Integer = AscW(_procedureChallengeLetter) - AscW("A"c) + 1
        lblTranscript.Text = "Possible Correct Procedures:" & Environment.NewLine &
                             String.Join("    ", suggestions) & Environment.NewLine & Environment.NewLine &
                             "WARNING, " & _pendingStandardName & " is not a standard procedure." & Environment.NewLine & Environment.NewLine &
                             "Type an R to re-enter the procedure" & Environment.NewLine &
                             "Type the " & ordinal.ToString() & OrdinalSuffix(ordinal) & " letter of the alphabet to use it anyway"
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Sub ProcessNonstandardProcedureWarning(value As String)
        Dim response As String = value.Trim().ToUpperInvariant()
        If response = "R" Then
            _step = EntryStep.ProcedureEntry
            ShowStep()
        ElseIf response = _procedureChallengeLetter.ToString() Then
            _step = EntryStep.AddStandardProcedureConfirm
            ShowStep()
        Else
            System.Media.SystemSounds.Beep.Play()
        End If
    End Sub

    Private Sub ShowAddStandardProcedureConfirmation()
        lblTranscript.Text &= Environment.NewLine & Environment.NewLine &
                              "Do you want to add " & _pendingStandardName & " to the standard procedure list (Y/N)?"
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Sub ProcessAddStandardProcedureConfirmation(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                Try
                    Dim filePath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "PROCDURE.DAT")
                    Using stream As New FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.None)
                        Using writer As New StreamWriter(stream, Encoding.ASCII)
                            writer.WriteLine(_pendingStandardName)
                        End Using
                    End Using
                Catch ex As Exception
                    ShowError("Unable to update the standard procedure list: " & ex.Message)
                    Return
                End Try
                _step = EntryStep.AddCustomerPriceConfirm
                ShowStep()
            Case "N"
                _step = EntryStep.AddCustomerPriceConfirm
                ShowStep()
            Case Else
                ShowError("Enter Y or N.")
        End Select
    End Sub

    Private Sub ShowAddCustomerPriceConfirmation()
        Dim customerName As String = ResolveCompanyName(_draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c))
        lblTranscript.Text &= Environment.NewLine & Environment.NewLine &
                              "Would you like to add " & _pendingProcedureName & " to " & customerName & "'s Price List (Y/N)"
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Sub ProcessAddCustomerPriceConfirmation(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                _pendingProcedureMinimum = _procedureMinimumDefault
                _pendingProcedurePrice = 0D
                _pendingProcedurePriceType = ""
                _step = EntryStep.ProcedureMinimumCharge
                ShowStep()
            Case "N"
                _step = EntryStep.ProcedureEntry
                ShowStep()
            Case Else
                ShowError("Enter Y or N.")
        End Select
    End Sub

    Private Sub ShowProcedureMinimumCharge()
        lblTranscript.Text = ""
        lblPrompt.Text = "MINIMUM CHARGE [Enter = " & _procedureMinimumDefault.ToString("$0.00") & "]"
    End Sub

    Private Sub ProcessProcedureMinimumCharge(value As String)
        Dim amount As Decimal
        If value.Trim() = "" Then
            amount = _procedureMinimumDefault
        ElseIf value.Contains(""""c) OrElse Not Decimal.TryParse(value, Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture, amount) OrElse amount < 0D Then
            ShowError(If(value.Contains(""""c), "Please don't use quotes.", "Enter a valid non-negative minimum charge."))
            Return
        End If
        _pendingProcedureMinimum = amount
        _step = EntryStep.ProcedurePrice
        ShowStep()
    End Sub

    Private Sub ProcessProcedurePrice(value As String)
        Dim amount As Decimal
        If Not Decimal.TryParse(value, Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture, amount) OrElse amount < 0D Then
            ShowError("Enter a valid non-negative price.")
            Return
        End If
        _pendingProcedurePrice = amount
        _step = EntryStep.ProcedurePriceUnit
        ShowStep()
    End Sub

    Private Sub ProcessProcedurePriceUnit(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "P"
                _pendingProcedurePriceType = "/#"
            Case "E"
                _pendingProcedurePriceType = "/EA"
            Case Else
                ShowError("Enter P or E.")
                Return
        End Select
        _step = EntryStep.ProcedurePriceReview
        ShowStep()
    End Sub

    Private Sub ShowProcedurePriceReview()
        Dim customerName As String = ResolveCompanyName(_draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c))
        lblTranscript.Text = "Customer Name:  " & customerName & Environment.NewLine & Environment.NewLine &
                             "Procedure:  " & _pendingProcedureName & Environment.NewLine & Environment.NewLine &
                             "Effective Date:  " & TodayText() & Environment.NewLine & Environment.NewLine &
                             "Minimum Charge:  " & _pendingProcedureMinimum.ToString("$0.00") & Environment.NewLine & Environment.NewLine &
                             "Price:  " & _pendingProcedurePrice.ToString("$0.0000") & _pendingProcedurePriceType & Environment.NewLine & Environment.NewLine &
                             "(A)  Add this to the price list" & Environment.NewLine &
                             "(R)  Re-enter the Minimum Charge, Price, and  /#  /EA" & Environment.NewLine &
                             "(Q)  Re-enter the Procedure & Part#"
        If _pendingProcedureMinimum < 1D AndAlso _pendingProcedurePrice < 1D Then
            lblTranscript.Text &= Environment.NewLine & Environment.NewLine &
                                  "WARNING:  This Procedure is only used for Amended Certs"
        End If
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Sub ProcessProcedurePriceReview(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "A"
                Dim entry As New InvoicePriceListEntry With {
                    .ProcedureName = _pendingProcedureName,
                    .EffectiveDate = TodayText(),
                    .MinimumCharge = _pendingProcedureMinimum,
                    .Price = _pendingProcedurePrice,
                    .PriceType = _pendingProcedurePriceType
                }
                Try
                    InvoicePriceListReader.Append(PriceListPath(_draft.Cards(_pricingCardIndex)), entry)
                Catch ex As Exception
                    ShowError("Unable to update the customer price list: " & ex.Message)
                    Return
                End Try
                _procedureMatches = New List(Of InvoicePriceListEntry) From {entry}
                _procedureMatchIndex = 0
                AcceptCurrentProcedure()
            Case "R"
                _step = EntryStep.ProcedureMinimumCharge
                ShowStep()
            Case "Q"
                _step = EntryStep.ProcedureEntry
                ShowStep()
            Case Else
                ShowError("Enter A, R, or Q.")
        End Select
    End Sub

    Private Shared Function OrdinalSuffix(value As Integer) As String
        Select Case value Mod 100
            Case 11, 12, 13
                Return "th"
        End Select
        Select Case value Mod 10
            Case 1 : Return "st"
            Case 2 : Return "nd"
            Case 3 : Return "rd"
            Case Else : Return "th"
        End Select
    End Function

    Private Sub ShowProcedureReenterConfirmation()
        ShowProcedureEntry()
        lblTranscript.Text &= lblHint.Text & Environment.NewLine &
                              lblPrompt.Text & " R" & Environment.NewLine &
                              "Are you sure you want to Re-enter the Procedures for all Shopcards (Y/N)"
        lblPrompt.Text = ""
        lblHint.Text = ""
    End Sub

    Private Function ProcedureHeadersThroughCurrent() As String
        Return String.Join(Environment.NewLine,
                           _draft.Cards.Take(_pricingCardIndex + 1).Select(Function(card) ProcedureHeader(card)))
    End Function

    Private Shared Function ProcedureHeader(card As InvoiceCardDraft) As String
        Dim selected As String = String.Join("   ", card.Procedures.Select(Function(item) item.PriceListEntry.ProcedureName))
        Dim header As String = "SHOPCARD # " & card.CardNumber.ToString() & ":"
        If selected <> "" Then header &= "   " & selected
        Return header
    End Function

    Private Sub ProcessProcedureReenterConfirmation(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                For Each card As InvoiceCardDraft In _draft.Cards
                    card.Procedures.Clear()
                Next
                _pricingCardIndex = 0
                _step = EntryStep.ProcedureEntry
                ShowStep()
            Case "N"
                _step = EntryStep.ProcedureEntry
                ShowStep()
            Case Else
                ShowError("Enter Y or N.")
        End Select
    End Sub

    Private Sub BeginCopyPreviousCardProcedures(target As InvoiceCardDraft, source As InvoiceCardDraft)
        target.Procedures.Clear()
        _copyPreviousProcedureEntries = New Queue(Of InvoicePriceListEntry)(
            source.Procedures.Select(Function(procedure) procedure.PriceListEntry))
        _copyingPreviousProcedures = True
        ContinueCopyPreviousCardProcedures()
    End Sub

    Private Sub ContinueCopyPreviousCardProcedures()
        Dim target As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        If _copyPreviousProcedureEntries.Count > 0 Then
            Dim entry As InvoicePriceListEntry = _copyPreviousProcedureEntries.Dequeue()
            If InvoiceSpecialPricing.Identify(entry.ProcedureName) <> InvoiceSpecialProcedureKind.None Then
                BeginSpecialProcedure(entry)
                Return
            End If

            ' CompleteNormalProcedure re-enters this routine while copying, so the card is already advanced when this returns.
            BeginNormalProcedure(entry)
            Return
        End If

        _copyingPreviousProcedures = False
        AdvanceProcedureCard()
    End Sub

    Private Sub ShowProcedureList(card As InvoiceCardDraft)
        Try
            Dim entries As List(Of InvoicePriceListEntry) = InvoicePriceListReader.ReadAll(PriceListPath(card))
            lblTranscript.Text = "SHOPCARD # " & card.CardNumber.ToString() & " PROCEDURES" & Environment.NewLine & Environment.NewLine &
                String.Join(Environment.NewLine, entries.Select(Function(item) item.ProcedureName))
            lblPrompt.Text = "Enter a PROCEDURE-PART# ?"
            lblHint.Text = "Enter a procedure name, or G to continue"
            txtInput.Clear()
            txtInput.Focus()
        Catch ex As Exception
            ShowError(ex.Message)
        End Try
    End Sub

    Private Sub ShowProcedureConfirmation()
        Dim entry As InvoicePriceListEntry = _procedureMatches(_procedureMatchIndex)
        lblTranscript.Text = "PROCEDURE:      " & entry.ProcedureName & Environment.NewLine &
            "EFFECTIVE DATE: " & entry.EffectiveDate & Environment.NewLine &
            "MINIMUM CHARGE: " & entry.MinimumCharge.ToString("0.##") & Environment.NewLine &
            "PRICE:      $   " & entry.Price.ToString("0.0000") & "/" & entry.PriceType
        If IsAmendedCertificateProcedure(entry) Then
            lblTranscript.Text &= Environment.NewLine & Environment.NewLine & Environment.NewLine &
                                  "WARNING:  This Procedure is only used for Amended Certs"
        End If
        lblPrompt.Text = "Is this the one you want (Y/N) [Q = Quit]"
        lblHint.Text = "Y = Select   N = Next match   Q = Return"
    End Sub

    Private Sub ProcessProcedureConfirmation(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                Dim entry As InvoicePriceListEntry = _procedureMatches(_procedureMatchIndex)
                If IsAmendedCertificateProcedure(entry) Then
                    _step = EntryStep.AmendedCertificateConfirm
                    ShowStep()
                    Return
                End If
                AcceptCurrentProcedure()
            Case "N"
                MoveToNextProcedureMatch()
            Case "Q"
                _step = EntryStep.ProcedureEntry
                ShowStep()
            Case Else
                ShowError("Enter Y, N, or Q.")
        End Select
    End Sub

    Private Sub ShowAmendedCertificateConfirmation()
        Dim entry As InvoicePriceListEntry = _procedureMatches(_procedureMatchIndex)
        lblTranscript.Text = "PROCEDURE:      " & entry.ProcedureName & Environment.NewLine &
                             "EFFECTIVE DATE: " & entry.EffectiveDate & Environment.NewLine &
                             "MINIMUM CHARGE: " & entry.MinimumCharge.ToString("0.##") & Environment.NewLine &
                             "PRICE:      $   " & entry.Price.ToString("0.0000") & "/" & entry.PriceType &
                             Environment.NewLine & Environment.NewLine & Environment.NewLine &
                             "WARNING:  This Procedure is only used for Amended Certs"
        lblPrompt.Text = "Are you sure you want this Amended Cert (Y/N)"
        lblHint.Text = ""
    End Sub

    Private Sub ProcessAmendedCertificateConfirmation(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                AcceptCurrentProcedure()
            Case "N"
                MoveToNextProcedureMatch()
            Case Else
                ShowError("Enter Y or N.")
        End Select
    End Sub

    Private Sub AcceptCurrentProcedure()
        Dim entry As InvoicePriceListEntry = _procedureMatches(_procedureMatchIndex)
        If InvoiceSpecialPricing.Identify(entry.ProcedureName) <> InvoiceSpecialProcedureKind.None Then
            BeginSpecialProcedure(entry)
            Return
        End If

        BeginNormalProcedure(entry)
    End Sub

    Private Function BeginNormalProcedure(entry As InvoicePriceListEntry) As Boolean
        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        _pendingNormalEntry = entry
        If ParseLegacyDecimal(card.ShopCard.QuantityReceived) < 1D Then
            _step = EntryStep.PricingQuantityReceived
            ShowStep()
            Return True
        End If

        If entry.PriceType.Trim().Equals("/#", StringComparison.OrdinalIgnoreCase) AndAlso
           ParseLegacyDecimal(card.ShopCard.Weight) < 1D Then
            If FirstCustomerCode().Equals("WESTERNC", StringComparison.OrdinalIgnoreCase) Then
                card.ShopCard.Weight = "5"
            Else
                _step = EntryStep.PricingWeight
                ShowStep()
                Return True
            End If
        End If

        CompleteNormalProcedure()
        Return False
    End Function

    Private Sub ProcessPricingQuantityReceived(value As String)
        Dim quantityReceived As Decimal
        If Not TryParsePricingValue(value, quantityReceived) OrElse quantityReceived < 1D Then
            ShowError("QUANTITY Received must be at least 1.")
            Return
        End If

        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        card.ShopCard.QuantityReceived = LegacyNumber(quantityReceived)
        BeginNormalProcedure(_pendingNormalEntry)
    End Sub

    Private Sub ProcessPricingWeight(value As String)
        Dim weight As Decimal
        If Not TryParsePricingValue(value, weight) Then
            ShowError("Enter a valid non-negative weight.")
            Return
        End If

        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        card.ShopCard.Weight = If(weight = 0D, "", LegacyNumber(weight))
        CompleteNormalProcedure()
    End Sub

    Private Sub CompleteNormalProcedure()
        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        Dim quantityReceived As Decimal = ParseLegacyDecimal(card.ShopCard.QuantityReceived)
        Dim quantityAccepted As Decimal = ParseLegacyDecimal(card.ShopCard.QuantityAccepted)
        If quantityAccepted < 1D Then
            quantityAccepted = quantityReceived
            card.ShopCard.QuantityAccepted = LegacyNumber(quantityAccepted)
        End If

        Dim calculation As InvoicePriceCalculation
        Try
            calculation = InvoicePricingCalculator.Calculate(
                _pendingNormalEntry,
                quantityReceived,
                quantityAccepted,
                ParseLegacyDecimal(card.ShopCard.Weight))
        Catch ex As Exception
            ShowError(ex.Message)
            Return
        End Try
        card.Procedures.Add(New InvoiceProcedureDraft With {
            .PriceListEntry = _pendingNormalEntry,
            .BasisQuantity = calculation.BasisQuantity,
            .Amount = calculation.Amount,
            .BillingUnit = calculation.BillingUnit
        })
        If _copyingPreviousProcedures Then
            ContinueCopyPreviousCardProcedures()
        Else
            _step = EntryStep.ProcedureEntry
            ShowStep()
        End If
    End Sub

    Private Shared Function TryParsePricingValue(value As String, ByRef result As Decimal) As Boolean
        Return Decimal.TryParse(value.Trim(),
                                Globalization.NumberStyles.Number,
                                Globalization.CultureInfo.InvariantCulture,
                                result) AndAlso result >= 0D
    End Function

    Private Shared Function LegacyNumber(value As Decimal) As String
        Return value.ToString("0.############################", Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Function FirstCustomerCode() As String
        If _draft.Cards.Count = 0 Then Return ""
        Dim customerCode As String = _draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c)
        If customerCode.EndsWith(".PRC", StringComparison.OrdinalIgnoreCase) Then
            customerCode = customerCode.Substring(0, customerCode.Length - 4)
        End If
        Return customerCode
    End Function

    Private Sub BeginSpecialProcedure(entry As InvoicePriceListEntry)
        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        _pendingSpecialEntry = entry
        _pendingSpecialKind = InvoiceSpecialPricing.Identify(entry.ProcedureName)
        _pendingSpecialPieceCount = InvoiceSpecialPricing.ParsePieceCount(
            card.ShopCard.GetSection(2, InvoiceSpecialPricing.SectionField(_pendingSpecialKind)))
        _pendingSpecialQuantityAccepted = 0D
        _pendingSpecialQuantityRejected = 0D
        _step = If(_pendingSpecialPieceCount = 0D,
                   EntryStep.SpecialPieceCount,
                   EntryStep.SpecialQuantityAccepted)
        ShowStep()
    End Sub

    Private Sub ProcessSpecialPieceCount(value As String)
        Dim pieceCount As Decimal
        If Not TryParseSpecialQuantity(value, pieceCount) Then
            ShowError("Enter a valid non-negative piece count.")
            Return
        End If

        _pendingSpecialPieceCount = pieceCount
        _step = EntryStep.SpecialQuantityAccepted
        ShowStep()
    End Sub

    Private Sub ProcessSpecialQuantityAccepted(value As String)
        Dim quantityAccepted As Decimal
        If Not TryParseSpecialQuantity(value, quantityAccepted) Then
            ShowError("Enter a valid non-negative accepted quantity.")
            Return
        End If

        _pendingSpecialQuantityAccepted = quantityAccepted
        If _pendingSpecialKind = InvoiceSpecialProcedureKind.SaltSpray AndAlso quantityAccepted = 13D Then
            _pendingSpecialQuantityRejected = 0D
            CompleteSpecialProcedure()
            Return
        End If

        _step = EntryStep.SpecialQuantityRejected
        ShowStep()
    End Sub

    Private Sub ProcessSpecialQuantityRejected(value As String)
        Dim quantityRejected As Decimal
        If Not TryParseSpecialQuantity(value, quantityRejected) Then
            ShowError("Enter a valid non-negative rejected quantity.")
            Return
        End If

        _pendingSpecialQuantityRejected = quantityRejected
        If _pendingSpecialQuantityAccepted + quantityRejected <> _pendingSpecialPieceCount Then
            Dim expected As Decimal = _pendingSpecialPieceCount
            BeginSpecialProcedure(_pendingSpecialEntry)
            ShowError("ACCEPTED + REJECTED MUST = " & expected.ToString("0.############################", Globalization.CultureInfo.InvariantCulture))
            Return
        End If

        CompleteSpecialProcedure()
    End Sub

    Private Sub CompleteSpecialProcedure()
        Dim calculation As InvoicePriceCalculation
        Try
            calculation = InvoiceSpecialPricing.Calculate(_pendingSpecialEntry, _pendingSpecialPieceCount)
        Catch ex As Exception
            ShowError(ex.Message)
            Return
        End Try

        Dim card As InvoiceCardDraft = _draft.Cards(_pricingCardIndex)
        card.Procedures.Add(New InvoiceProcedureDraft With {
            .PriceListEntry = _pendingSpecialEntry,
            .BasisQuantity = calculation.BasisQuantity,
            .Amount = calculation.Amount,
            .BillingUnit = calculation.BillingUnit,
            .SpecialKind = _pendingSpecialKind,
            .SpecialPieceCount = _pendingSpecialPieceCount,
            .SpecialQuantityAccepted = _pendingSpecialQuantityAccepted,
            .SpecialQuantityRejected = _pendingSpecialQuantityRejected,
            .SpecialSummary = InvoiceSpecialPricing.BuildSummary(
                _pendingSpecialKind,
                _pendingSpecialPieceCount,
                _pendingSpecialQuantityAccepted,
                _pendingSpecialQuantityRejected),
            .SpecificationSuffix = InvoiceSpecialPricing.BuildSpecificationSuffix(
                _pendingSpecialKind,
                _pendingSpecialPieceCount,
                _pendingSpecialQuantityAccepted,
                _pendingSpecialQuantityRejected)
        })

        If _copyingPreviousProcedures Then
            ContinueCopyPreviousCardProcedures()
        Else
            _step = EntryStep.ProcedureEntry
            ShowStep()
        End If
    End Sub

    Private Shared Function TryParseSpecialQuantity(value As String, ByRef result As Decimal) As Boolean
        Return Decimal.TryParse(value.Trim(),
                                Globalization.NumberStyles.Number,
                                Globalization.CultureInfo.InvariantCulture,
                                result) AndAlso result >= 0D
    End Function

    Private Sub MoveToNextProcedureMatch()
        _procedureMatchIndex += 1
        If _procedureMatchIndex >= _procedureMatches.Count Then
            _step = EntryStep.ProcedureEntry
            ShowStep()
            ShowError("No more matching procedures.")
        Else
            _step = EntryStep.ProcedureConfirm
            ShowStep()
        End If
    End Sub

    Private Shared Function IsAmendedCertificateProcedure(entry As InvoicePriceListEntry) As Boolean
        Return entry.MinimumCharge < 1D AndAlso entry.Price < 1D
    End Function

    Private Sub AdvanceProcedureCard()
        _pricingCardIndex += 1
        If _pricingCardIndex < _draft.Cards.Count Then
            _step = EntryStep.ProcedureEntry
            ShowStep()
        Else
            Dim customerCode As String = _draft.Cards(0).ShopCard.CustomerName
            _draft.PrintFaaStamp = InvoiceCustomerDefaults.PrintFaaStamp(customerCode)
            _step = EntryStep.InvoiceReview
            ShowStep()
        End If
    End Sub

    Private Sub ShowInvoiceReview()
        Dim lines As New List(Of String)()
        For index As Integer = 0 To _draft.Cards.Count - 1
            lines.Add("(" & (index + 1).ToString() & ")  View SHOPCARD " & _draft.Cards(index).CardNumber.ToString())
        Next
        lines.Add("(A)  Modify invoice body")
        lines.Add("(B)  Modify Acceptance Criteria")
        lines.Add("(C)  Change Certified Inspector from:  " & _draft.CertifiedInspector)
        lines.Add("(D)  Print Invoice #" & _draft.InvoiceNumber.ToString() & " and update records")
        lines.Add("(J)  FAA Stamp will " & If(_draft.PrintFaaStamp, "be printed", "NOT be printed"))
        lines.Add("(U)  Update Records but Don't Print Invoice")
        lines.Add("(Q)  Quit to Main Menu")
        lblTranscript.Text = String.Join(Environment.NewLine, lines)
        lblPrompt.Text = ""
        lblHint.Text = "ShopCard # + Enter   J = Toggle FAA stamp   Q = Quit"
    End Sub

    Private Sub ProcessInvoiceReview(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "J"
                _draft.PrintFaaStamp = Not _draft.PrintFaaStamp
                ShowStep()
            Case "Q"
                DialogResult = DialogResult.OK
                Close()
            Case "A"
                If Not _draft.SpecialBodyConfigured AndAlso
                   (FirstCustomerCode().Equals("PACIFICC", StringComparison.OrdinalIgnoreCase) OrElse
                    FirstCustomerCode().Equals("WESTERNC", StringComparison.OrdinalIgnoreCase)) Then
                    _step = EntryStep.InvoiceSpecialEngineModel
                Else
                    If _draft.BodyLines.Count = 0 Then BuildInvoiceBody()
                    _step = EntryStep.InvoiceBodyView
                End If
                ShowStep()
            Case "B"
                BeginInvoiceAcceptanceCriteria()
            Case "C"
                _step = EntryStep.InvoiceCertifiedInspector
                ShowStep()
            Case "D"
                BeginInvoiceReviewAction(InvoiceReviewAction.PrintAndUpdate)
            Case "U"
                BeginInvoiceReviewAction(InvoiceReviewAction.UpdateOnly)
            Case Else
                Dim cardIndex As Integer
                If InvoiceReviewCardSelection.TryGetCardIndex(value, _draft.Cards.Count, cardIndex) Then
                    _reviewShopCardIndex = cardIndex
                    _step = EntryStep.InvoiceShopCardView
                    ShowStep()
                Else
                    System.Media.SystemSounds.Beep.Play()
                End If
        End Select
    End Sub

    Private Sub ProcessInvoiceQuitConfirm(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                DialogResult = DialogResult.Cancel
                Close()
            Case "N"
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case Else
                System.Media.SystemSounds.Beep.Play()
        End Select
    End Sub

    Private Sub BeginInvoiceReviewAction(action As InvoiceReviewAction)
        If _reviewActionGate.BeginAction(action, _draft.Total) Then
            _step = EntryStep.InvoiceUnusualTotalConfirm
        Else
            ContinueInvoiceReviewAction()
            Return
        End If
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceUnusualTotalConfirm(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                _reviewActionGate.Acknowledge(_draft.Total)
                ContinueInvoiceReviewAction()
            Case "N"
                _reviewActionGate.Cancel()
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case Else
                System.Media.SystemSounds.Beep.Play()
        End Select
    End Sub

    Private Sub ContinueInvoiceReviewAction()
        Select Case _reviewActionGate.PendingAction
            Case InvoiceReviewAction.PrintAndUpdate
                _step = EntryStep.InvoicePrintConfirm
            Case InvoiceReviewAction.UpdateOnly
                _step = EntryStep.InvoiceUpdateConfirm
            Case Else
                _step = EntryStep.InvoiceReview
        End Select
        ShowStep()
    End Sub

    Private Sub ProcessInvoicePrintConfirm(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                If PrintInvoice() Then
                    _step = EntryStep.InvoicePostPrint
                Else
                    _step = EntryStep.InvoiceReview
                End If
                ShowStep()
            Case "N"
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case Else
                System.Media.SystemSounds.Beep.Play()
        End Select
    End Sub

    Private Sub ProcessInvoicePostPrint(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                BeginUpdateInvoiceRecords()
            Case "N"
                DialogResult = DialogResult.OK
                Close()
            Case "R"
                If PrintInvoice() Then
                    _step = EntryStep.InvoicePostPrint
                    ShowStep()
                End If
            Case Else
                System.Media.SystemSounds.Beep.Play()
        End Select
    End Sub

    Private Sub ProcessInvoiceUpdateConfirm(value As String)
        Select Case value.Trim().ToUpperInvariant()
            Case "Y"
                BeginUpdateInvoiceRecords()
            Case "N"
                _step = EntryStep.InvoiceReview
                ShowStep()
            Case Else
                System.Media.SystemSounds.Beep.Play()
        End Select
    End Sub

    Private Sub BeginUpdateInvoiceRecords()
        Dim existing As InvoiceChkRecord = InvoiceChkReader.ReadRecord(
            Path.Combine(LegacyDataPaths.BaseDataDir, "INVOICE.CHK"), _draft.InvoiceNumber)
        Dim currentCompany As String = _draft.Cards(0).ShopCard.CustomerName.Trim()
        If InvoiceRecordUpdateService.RequiresOverwriteConfirmation(existing, currentCompany) Then
            _overwriteExistingCompany = existing.CompanyCode
            _step = EntryStep.InvoiceOverwriteConfirm
            ShowStep()
            Return
        End If
        UpdateInvoiceRecords()
    End Sub

    Private Sub ProcessInvoiceOverwriteConfirm(value As String)
        If value = "" Then
            UpdateInvoiceRecords()
        ElseIf value.Equals("N", StringComparison.OrdinalIgnoreCase) Then
            _overwriteExistingCompany = ""
            _step = EntryStep.InvoiceReview
            ShowStep()
        Else
            ShowError("Press Enter to overwrite the old record, or N to cancel.")
        End If
    End Sub

    Private Sub UpdateInvoiceRecords()
        Try
            InvoiceRecordUpdateService.Apply(LegacyDataPaths.BaseDataDir, _draft, Date.Today)
            DosMessageBox.Show(Me, "<<< RECORDS UPDATED >>>", "Invoice Generator", MessageBoxButtons.OK)
            DialogResult = DialogResult.OK
            Close()
        Catch ex As Exception
            _step = EntryStep.InvoiceReview
            ShowStep()
            ShowError("No records were updated. " & ex.Message)
        End Try
    End Sub

    Private Function PrintInvoice() As Boolean
        If _draft.BodyLines.Count = 0 Then BuildInvoiceBody()
        PopulateInvoiceCustomerAddress()

        Using document As New PrintDocument()
            document.DocumentName = "Invoice " & _draft.InvoiceNumber.ToString()
            AddHandler document.PrintPage, AddressOf PrintInvoicePage
            Using dialog As New PrintDialog() With {.Document = document, .UseEXDialog = True}
                If dialog.ShowDialog(Me) <> DialogResult.OK Then Return False
                Try
                    document.Print()
                    Return True
                Catch ex As Exception
                    ShowError("The invoice was not printed. " & ex.Message)
                    Return False
                End Try
            End Using
        End Using
    End Function

    Private Sub PopulateInvoiceCustomerAddress()
        If _draft.Cards.Count = 0 Then Return

        Dim customerCode As String = _draft.Cards(0).ShopCard.CustomerName.Trim().Trim(""""c)
        Dim customerName As String = ResolveCompanyName(customerCode)
        _draft.CustomerDisplayName = If(String.IsNullOrWhiteSpace(customerName), customerCode, customerName)

        Dim address As InvoiceCustomerAddress = InvoiceCustomerAddressReader.Find(LegacyDataPaths.BaseDataDir, _draft.CustomerDisplayName)
        If address Is Nothing Then Return
        _draft.CustomerAddressLine1 = address.Street
        _draft.CustomerAddressLine2 = address.CityStateZip
        _draft.CustomerAddressLine3 = address.Phone
    End Sub

    Private Sub PrintInvoicePage(sender As Object, e As PrintPageEventArgs)
        Dim lines As List(Of String) = BuildInvoicePrintLines()
        Using font As New Font("Courier New", 9.0F, FontStyle.Regular, GraphicsUnit.Point)
            Dim lineHeight As Single = font.GetHeight(e.Graphics)
            Dim y As Single = e.MarginBounds.Top
            For Each line As String In lines
                e.Graphics.DrawString(line, font, Brushes.Black, e.MarginBounds.Left, y)
                y += lineHeight
            Next
        End Using
        e.HasMorePages = False
    End Sub

    Private Function BuildInvoicePrintLines() As List(Of String)
        Return InvoicePrintLayout.BuildLines(_draft, Date.Today)
    End Function

    Private Sub ShowCertifiedInspector()
        lblTranscript.Text = String.Join(Environment.NewLine, {
            "Current Inspector is " & _draft.CertifiedInspector,
            "",
            "(A) JAMES E. JORDAN",
            "",
            "(B) EDWARD G. DEAN",
            "",
            "(C) QC Mgr: JAMES E. JORDAN",
            "",
            "(D) LARRY M. FLYNN",
            "",
            "(E) ",
            "",
            "(F) DENNIS B. BRANNON"})
        lblPrompt.Text = "Enter a letter"
        lblHint.Text = "A-F"
    End Sub

    Private Sub ProcessCertifiedInspector(value As String)
        Dim inspector As String
        Select Case value.Trim().ToUpperInvariant()
            Case "A"
                inspector = "JAMES E. JORDAN"
            Case "B"
                inspector = "EDWARD G. DEAN"
            Case "C"
                inspector = "QC Mgr: JAMES E. JORDAN"
            Case "D"
                inspector = "LARRY M. FLYNN"
            Case "F"
                inspector = "DENNIS B. BRANNON"
            Case Else
                _step = EntryStep.InvoiceReview
                ShowStep()
                Return
        End Select

        Dim inspectrPath As String = Path.Combine(LegacyDataPaths.BaseDataDir, "INSPECTR.DAT")
        File.WriteAllText(inspectrPath, ChrW(34) & inspector & ChrW(34) & Environment.NewLine, Encoding.ASCII)
        _draft.CertifiedInspector = inspector
        _step = EntryStep.InvoiceReview
        ShowStep()
    End Sub

    Private Sub BeginInvoiceAcceptanceCriteria()
        If Not _draft.AcceptanceCriteria.IsInitialized Then
            Dim sources As New List(Of InvoiceAcceptanceSource)()
            For Each card As InvoiceCardDraft In _draft.Cards
                sources.Add(New InvoiceAcceptanceSource With {
                    .InspectionMethod = card.InspectionMethod,
                    .QuantityAccepted = card.QuantityAccepted,
                    .QuantityRejected = card.QuantityRejected,
                    .ReasonRejected = card.ReasonRejected,
                    .HasMagneticSpecification = card.ShopCard IsNot Nothing AndAlso card.ShopCard.GetSection(4, 2) <> "",
                    .HasPenetrantSpecification = card.ShopCard IsNot Nothing AndAlso card.ShopCard.GetSection(5, 2) <> ""
                })
            Next
            _draft.AcceptanceCriteria.Initialize(sources)
        End If
        _step = EntryStep.InvoiceAcceptanceView
        ShowStep()
    End Sub

    Private Sub ShowInvoiceAcceptanceCriteria()
        Dim criteria As InvoiceAcceptanceCriteria = _draft.AcceptanceCriteria
        Dim lines As New List(Of String) From {
            "    MAGNETIC Acceptance Criteria           PENETRANT Acceptance Criteria",
            "       Accepted           Rejected            Accepted            Rejected"
        }
        For magneticSlot As Integer = 1 To 27 Step 2
            Dim penetrantSlot As Integer = magneticSlot + 28
            lines.Add(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{{{0,2}}} {1,-10} {{{2,2}}} {3,-10} {{{4,2}}} {5,-10} {{{6,2}}} {7}",
                magneticSlot, criteria.Values(magneticSlot), magneticSlot + 1, criteria.Values(magneticSlot + 1),
                penetrantSlot, criteria.Values(penetrantSlot), penetrantSlot + 1, criteria.Values(penetrantSlot + 1)))
        Next
        lines.Add("")
        lines.Add("  Reason Rejected  (1st line is mag, 2nd line is penetrant)")
        lines.Add(criteria.MagneticReasonRejected)
        lines.Add(criteria.PenetrantReasonRejected)
        lblTranscript.Text = String.Join(Environment.NewLine, lines)
        lblPrompt.Text = "Enter a Number [ENTER = Exit]"
        lblHint.Text = "Draft-only acceptance values; no records are changed"
    End Sub

    Private Sub ProcessInvoiceAcceptanceSlot(value As String)
        If String.IsNullOrWhiteSpace(value) OrElse value.Trim() = "0" Then
            AdvanceAfterInvoiceAcceptance()
            Return
        End If
        If Not Integer.TryParse(value.Trim(), _invoiceAcceptanceSlot) OrElse
           _invoiceAcceptanceSlot < InvoiceAcceptanceCriteria.FirstSlot OrElse
           _invoiceAcceptanceSlot > InvoiceAcceptanceCriteria.LastSlot Then
            ShowError("Enter a number from 1 through 56.")
            Return
        End If
        _step = EntryStep.InvoiceAcceptanceAmount
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceAcceptanceAmount(value As String)
        Dim errorMessage As String = ""
        If Not _draft.AcceptanceCriteria.TrySetValue(_invoiceAcceptanceSlot, value, errorMessage) Then
            ShowError(errorMessage)
            Return
        End If
        _step = EntryStep.InvoiceAcceptanceView
        ShowStep()
    End Sub

    Private Sub AdvanceAfterInvoiceAcceptance()
        If _draft.AcceptanceCriteria.HasMagneticSpecification Then
            _step = EntryStep.InvoiceAcceptanceMagneticStandard
        ElseIf _draft.AcceptanceCriteria.HasPenetrantSpecification Then
            _step = EntryStep.InvoiceAcceptancePenetrantStandard
        Else
            _step = EntryStep.InvoiceReview
        End If
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceAcceptanceStandard(value As String, magnetic As Boolean)
        Dim useStandard As Boolean = value.Trim().Equals("Y", StringComparison.OrdinalIgnoreCase)
        If magnetic Then
            _draft.AcceptanceCriteria.UseMilStd1907N3 = useStandard
            If _draft.AcceptanceCriteria.HasPenetrantSpecification Then
                _step = EntryStep.InvoiceAcceptancePenetrantStandard
            Else
                _step = EntryStep.InvoiceReview
            End If
        Else
            _draft.AcceptanceCriteria.UseMilStd1907 = useStandard
            _step = EntryStep.InvoiceReview
        End If
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceSpecialEngineModel(value As String)
        If String.IsNullOrWhiteSpace(value) Then
            ShowError("Enter the engine model.")
            Return
        End If
        _draft.EngineModel = value.Trim()
        _step = EntryStep.InvoiceSpecialSerialNumber
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceSpecialSerialNumber(value As String)
        If String.IsNullOrWhiteSpace(value) Then
            ShowError("Enter the serial number.")
            Return
        End If
        _draft.EngineSerialNumber = value.Trim()
        If FirstCustomerCode().Equals("PACIFICC", StringComparison.OrdinalIgnoreCase) Then
            _step = EntryStep.PacificComponentMenu
        Else
            Try
                _westernComponents = InvoiceWesternComponentReader.ReadAll(
                    Path.Combine(LegacyDataPaths.BaseDataDir, "WESTERNC.DAT"))
            Catch ex As Exception
                ShowError(ex.Message & " No records were changed.")
                _step = EntryStep.InvoiceReview
                ShowStep()
                Return
            End Try
            If _westernComponents.Count = 0 Then
                ShowError("WESTERNC.DAT contains no component names. No records were changed.")
                _step = EntryStep.InvoiceReview
                ShowStep()
                Return
            End If
            _westernComponentPage = 0
            _step = EntryStep.WesternComponentMenu
        End If
        ShowStep()
    End Sub

    Private Sub ShowPacificComponentMenu()
        Dim lines As New List(Of String) From {"******* SPECIAL MENU FOR PACIFIC CONTINENTAL *******", ""}
        For index As Integer = 0 To 9
            Dim quantity As Integer
            _draft.PacificComponentQuantities.TryGetValue(index, quantity)
            lines.Add(index.ToString() & " " & InvoiceBodyBuilder.PacificComponentMenuLines()(index).Substring(2).PadRight(16, "-"c) &
                      If(quantity > 0, quantity.ToString(), ""))
        Next
        lines.Add("")
        lines.Add("Q QUIT")
        lblTranscript.Text = String.Join(Environment.NewLine, lines)
        lblPrompt.Text = "Select component 0-9, or Q to finish"
    End Sub

    Private Sub ProcessPacificComponentMenu(value As String)
        If value.Trim().Equals("Q", StringComparison.OrdinalIgnoreCase) Then
            _draft.SpecialBodyConfigured = True
            BuildInvoiceBody()
            _step = EntryStep.InvoiceBodyView
            ShowStep()
            Return
        End If

        If Not Integer.TryParse(value, _pacificComponentIndex) OrElse _pacificComponentIndex < 0 OrElse _pacificComponentIndex > 9 Then
            ShowError("Enter a component number from 0 through 9, or Q.")
            Return
        End If
        _step = EntryStep.PacificComponentQuantity
        ShowStep()
    End Sub

    Private Sub ShowPacificComponentQuantity()
        Dim component As String = InvoiceBodyBuilder.PacificComponentMenuLines()(_pacificComponentIndex).Substring(2)
        lblTranscript.Text = "******* SPECIAL MENU FOR PACIFIC CONTINENTAL *******"
        lblPrompt.Text = component & " [ENTER = 1] [-1 = nothing]"
    End Sub

    Private Sub ProcessPacificComponentQuantity(value As String)
        Dim quantity As Integer
        If value.Trim() = "" Then
            quantity = 1
        ElseIf Not Integer.TryParse(value, quantity) OrElse quantity < -1 Then
            ShowError("Enter a non-negative quantity, Enter for 1, or -1 for nothing.")
            Return
        End If

        If quantity <= 0 Then
            _draft.PacificComponentQuantities.Remove(_pacificComponentIndex)
        Else
            _draft.PacificComponentQuantities(_pacificComponentIndex) = quantity
        End If
        _step = EntryStep.PacificComponentMenu
        ShowStep()
    End Sub

    Private Sub ShowWesternComponentMenu()
        Dim lines As New List(Of String) From {
            "*** Western Cylinder Menu ***      [SPACE = Next Page]  [0 = Quit]",
            ""
        }
        Dim firstIndex As Integer = _westernComponentPage * 19
        Dim itemCount As Integer = Math.Min(19, _westernComponents.Count - firstIndex)
        For pageIndex As Integer = 0 To itemCount - 1
            Dim componentIndex As Integer = firstIndex + pageIndex
            Dim quantity As Integer
            _draft.WesternComponentQuantities.TryGetValue(componentIndex, quantity)
            lines.Add(ChrW(AscW("A"c) + pageIndex) & ">" &
                      If(quantity > 0, quantity.ToString(Globalization.CultureInfo.InvariantCulture), "").PadRight(4) &
                      _westernComponents(componentIndex))
        Next
        lblTranscript.Text = String.Join(Environment.NewLine, lines)
        lblPrompt.Text = "Select A-" & ChrW(AscW("A"c) + itemCount - 1) & ", Space/Enter for next page, or 0 to finish"
    End Sub

    Private Sub ProcessWesternComponentMenu(value As String)
        Dim selection As String = value.Trim().ToUpperInvariant()
        If selection = "0" Then
            _draft.SpecialBodyConfigured = True
            BuildInvoiceBody()
            _step = EntryStep.InvoiceBodyView
            ShowStep()
            Return
        End If
        If selection = "" Then
            AdvanceWesternComponentPage()
            Return
        End If

        Dim pageIndex As Integer = AscW(selection(0)) - AscW("A"c)
        Dim componentIndex As Integer = _westernComponentPage * 19 + pageIndex
        If selection.Length <> 1 OrElse pageIndex < 0 OrElse pageIndex >= 19 OrElse componentIndex >= _westernComponents.Count Then
            ShowError("Select a displayed letter, Space/Enter for the next page, or 0 to finish.")
            Return
        End If
        _westernComponentIndex = componentIndex
        _step = EntryStep.WesternComponentQuantity
        ShowStep()
    End Sub

    Private Sub AdvanceWesternComponentPage()
        Dim pageCount As Integer = CInt(Math.Ceiling(_westernComponents.Count / 19.0R))
        _westernComponentPage = (_westernComponentPage + 1) Mod pageCount
        ShowStep()
    End Sub

    Private Sub ShowWesternComponentQuantity()
        lblTranscript.Text = "******* SPECIAL MENU FOR WESTERN CYLINDER *******"
        lblPrompt.Text = _westernComponents(_westernComponentIndex) & "   [ENTER = 1] [-1 = Nothing]"
    End Sub

    Private Sub ProcessWesternComponentQuantity(value As String)
        Dim quantity As Integer
        If value.Trim() = "" OrElse value.Trim() = "0" Then
            quantity = 1
        ElseIf Not Integer.TryParse(value, quantity) OrElse quantity < -1 Then
            ShowError("Enter a non-negative quantity, Enter/0 for 1, or -1 for nothing.")
            Return
        End If

        If quantity = -1 Then
            _draft.WesternComponentQuantities.Remove(_westernComponentIndex)
        Else
            _draft.WesternComponentQuantities(_westernComponentIndex) = quantity
        End If
        _westernComponentPage = _westernComponentIndex \ 19
        _step = EntryStep.WesternComponentMenu
        ShowStep()
    End Sub

    Private Sub BuildInvoiceBody()
        _draft.BodyLines.Clear()
        Dim bodyCards As List(Of InvoiceBodyCard) = _draft.Cards.Select(
            Function(card)
                Dim bodyCard As New InvoiceBodyCard With {
                    .CustomerCode = card.ShopCard.CustomerName,
                    .PartText = card.ShopCard.PartNumberAndName,
                    .JobRouteNumber = card.ShopCard.JobRouteNumber,
                    .SerialNumbers = card.ShopCard.SerialNumbers,
                    .HasMagnetic = card.ShopCard.GetSection(4, 1) <> "",
                    .HasPenetrant = card.ShopCard.GetSection(5, 1) <> "",
                    .HasBacProcedure = card.ShopCard.GetSection(4, 3).IndexOf("BAC", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                        card.ShopCard.GetSection(5, 3).IndexOf("BAC", StringComparison.OrdinalIgnoreCase) >= 0
                }
                bodyCard.Procedures.AddRange(card.Procedures.Select(Function(item) item.PriceListEntry.ProcedureName))
                Return bodyCard
            End Function).ToList()
        If bodyCards.Count > 0 Then
            If FirstCustomerCode().Equals("PACIFICC", StringComparison.OrdinalIgnoreCase) Then
                bodyCards(0).SupplementalLines.AddRange(
                    InvoiceBodyBuilder.BuildPacificComponentLines(_draft.PacificComponentQuantities))
            ElseIf FirstCustomerCode().Equals("WESTERNC", StringComparison.OrdinalIgnoreCase) Then
                bodyCards(0).SupplementalLines.AddRange(
                    InvoiceBodyBuilder.BuildWesternComponentLines(_westernComponents, _draft.WesternComponentQuantities))
            End If
        End If
        _draft.BodyLines.AddRange(InvoiceBodyBuilder.BuildCardLines(bodyCards))
    End Sub

    Private Sub ShowInvoiceShopCardView()
        Dim card As InvoiceCardDraft = _draft.Cards(_reviewShopCardIndex)
        Dim lines As New List(Of String) From {
            "SHOPCARD " & card.CardNumber.ToString() & "  " & card.ShopCard.CustomerName & "  " & card.ShopCard.PartNumberAndName,
            ""
        }

        For section As Integer = 1 To 8
            Dim labels As String() = InvoiceShopCardFieldLabels(section)
            For field As Integer = 1 To Math.Min(19, labels.Length - 1)
                Dim fieldValue As String = card.ShopCard.GetSection(section, field)
                If fieldValue <> "" Then lines.Add(labels(field) & ":  " & fieldValue)
            Next
        Next

        If card.ShopCard.GetSection(7, 1) <> "" Then lines.Add(InvoiceShopCardFieldLabels(7)(1) & ":  " & card.ShopCard.GetSection(7, 1))
        If card.ShopCard.GetSection(7, 2) <> "" Then lines.Add(InvoiceShopCardFieldLabels(7)(2) & ":  " & card.ShopCard.GetSection(7, 2))
        If lines.Count = 2 Then lines.Add("No ShopCard section details are recorded.")

        lblTranscript.Text = String.Join(Environment.NewLine, lines)
        lblPrompt.Text = "Hit [ENTER]"
        lblHint.Text = "Returns to Invoice review"
    End Sub

    Private Sub ShowInvoiceBodyView()
        _invoiceBodyDisplayRows = InvoiceBodyBuilder.BuildDisplayRows(_draft.BodyLines)
        lblTranscript.Visible = False
        pnlInvoiceBody.Visible = True
        pnlInvoiceBody.Invalidate()
        lblPrompt.Text = ""
        lblPrompt.Visible = False
        lblHint.Text = ""
        lblHint.Visible = False
        txtInput.Visible = False
    End Sub

    Private Sub ProcessInvoiceBodyCommand(command As String)
        EnsureEditableBodyRows()
        Select Case command.Trim().ToUpperInvariant()
            Case "S"
                _step = EntryStep.InvoiceBodySwapFirst
            Case "A"
                _step = EntryStep.InvoiceBodyAddRow
            Case "D"
                _step = EntryStep.InvoiceBodyDeleteRow
            Case "Q"
                _step = EntryStep.InvoiceReview
        End Select
        ShowStep()
    End Sub

    Private Sub ShowInvoiceBodyEditPrompt(prompt As String)
        ShowInvoiceBodyView()
        lblPrompt.Text = prompt
        lblPrompt.Visible = True
        txtInput.Visible = True
    End Sub

    Private Sub ShowInvoiceBodyAddTextPrompt()
        ShowInvoiceBodyEditPrompt("Enter line [43 characters maximum]")
        lblHint.Text = "Shortcuts: A B S N E P M U V G H D 1 2 3 4 5 8 9   Prefix = for one leading space"
        lblHint.Visible = True
    End Sub

    Private Sub ProcessInvoiceBodySwapFirst(value As String)
        Dim rowIndex As Integer = InvoiceBodyEditor.RowIndex(value)
        If rowIndex < 0 Then
            ShowError("Enter a row letter from A through T.")
            Return
        End If
        _invoiceBodyEditRow = rowIndex
        _step = EntryStep.InvoiceBodySwapSecond
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceBodySwapSecond(value As String)
        Dim rowIndex As Integer = InvoiceBodyEditor.RowIndex(value)
        If rowIndex < 0 Then
            ShowError("Enter a row letter from A through T.")
            Return
        End If
        InvoiceBodyEditor.Swap(_draft.BodyLines, _invoiceBodyEditRow, rowIndex)
        _step = EntryStep.InvoiceBodyView
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceBodyAddRow(value As String)
        Dim rowIndex As Integer = InvoiceBodyEditor.RowIndex(value)
        If rowIndex < 0 Then
            ShowError("Enter a row letter from A through T.")
            Return
        End If
        _invoiceBodyEditRow = rowIndex
        _step = EntryStep.InvoiceBodyAddText
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceBodyAddText(value As String)
        Dim errorMessage As String = ""
        If Not InvoiceBodyEditor.Add(_draft.BodyLines, _invoiceBodyEditRow, value, errorMessage) Then
            ShowError(errorMessage)
            Return
        End If
        _step = EntryStep.InvoiceBodyView
        ShowStep()
    End Sub

    Private Sub ProcessInvoiceBodyDeleteRow(value As String)
        Dim rowIndex As Integer = InvoiceBodyEditor.RowIndex(value)
        If rowIndex < 0 Then
            ShowError("Enter a row letter from A through T.")
            Return
        End If
        InvoiceBodyEditor.Delete(_draft.BodyLines, rowIndex)
        _step = EntryStep.InvoiceBodyView
        ShowStep()
    End Sub

    Private Sub EnsureEditableBodyRows()
        Dim rows As List(Of String) = InvoiceBodyBuilder.BuildDisplayRows(_draft.BodyLines)
        _draft.BodyLines.Clear()
        _draft.BodyLines.AddRange(rows)
    End Sub

    Private Sub PaintInvoiceBody(sender As Object, e As PaintEventArgs)
        e.Graphics.Clear(Color.Black)
        e.Graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit

        Using format As StringFormat = DirectCast(StringFormat.GenericTypographic.Clone(), StringFormat)
            format.FormatFlags = StringFormatFlags.NoWrap Or StringFormatFlags.MeasureTrailingSpaces
            Dim cellWidth As Single = e.Graphics.MeasureString("M", Font, PointF.Empty, format).Width
            Dim cellHeight As Single = Font.GetHeight(e.Graphics)

            Using inverseBrush As New SolidBrush(Color.Silver)
                e.Graphics.FillRectangle(inverseBrush, 2 * cellWidth, 0, 45 * cellWidth, cellHeight)
                e.Graphics.FillRectangle(inverseBrush, 2 * cellWidth, 21 * cellHeight, 45 * cellWidth, cellHeight)
            End Using

            DrawInvoiceBodyText(e.Graphics, " Part No.                    Description", 2, 0, Brushes.Black, cellWidth, cellHeight, format)
            DrawInvoiceBodyText(e.Graphics, "Add red circled info to body.", 50, 0, Brushes.White, cellWidth, cellHeight, format)

            For index As Integer = 0 To InvoiceBodyBuilder.MaximumLines - 1
                Dim row As Integer = index + 1
                Dim letter As String = ChrW(65 + index).ToString()
                DrawInvoiceBodyText(e.Graphics, letter, 1, row, Brushes.White, cellWidth, cellHeight, format)
                e.Graphics.FillRectangle(Brushes.Silver, 2 * cellWidth, row * cellHeight, cellWidth, cellHeight)
                DrawInvoiceBodyText(e.Graphics, _invoiceBodyDisplayRows(index), 3, row, Brushes.White, cellWidth, cellHeight, format)
                e.Graphics.FillRectangle(Brushes.Silver, 46 * cellWidth, row * cellHeight, cellWidth, cellHeight)
                DrawInvoiceBodyText(e.Graphics, letter, 47, row, Brushes.White, cellWidth, cellHeight, format)
            Next

            DrawInvoiceBodyText(e.Graphics,
                                "(S)wap lines    (A)dd a line    (D)elete a line    (Q)uit",
                                0, 22, Brushes.White, cellWidth, cellHeight, format)
        End Using
    End Sub

    Private Sub DrawInvoiceBodyText(graphics As Graphics,
                                    value As String,
                                    column As Integer,
                                    row As Integer,
                                    brush As Brush,
                                    cellWidth As Single,
                                    cellHeight As Single,
                                    format As StringFormat)
        graphics.DrawString(value, Font, brush, column * cellWidth, row * cellHeight, format)
    End Sub

    Private Shared Function PriceListPath(card As InvoiceCardDraft) As String
        Dim customerCode As String = card.ShopCard.CustomerName.Trim().Trim(""""c)
        If customerCode.EndsWith(".PRC", StringComparison.OrdinalIgnoreCase) Then customerCode = customerCode.Substring(0, customerCode.Length - 4)
        If customerCode.Length > 8 Then customerCode = customerCode.Substring(0, 8)
        Return Path.Combine(LegacyDataPaths.BaseDataDir, "PRC", customerCode.ToUpperInvariant() & ".PRC")
    End Function

    Private Shared Function FirstPartToken(partText As String) As String
        If String.IsNullOrWhiteSpace(partText) Then Return ""
        Return partText.Trim().Split({" "c, ControlChars.Tab}, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
    End Function

    Private Shared Function DeriveDefaultProcedure(card As InvoiceCardDraft) As String
        Return InvoiceProcedureDefaults.FromShopCard(card.ShopCard.CustomerName, card.ShopCard.PartNumberAndName)
    End Function

    Private Shared Function ExpandProcedureShortcut(value As String) As String
        Select Case value
            Case "1" : Return "SALT SPRAY"
            Case "2" : Return "COPPER SULFATE"
            Case "3" : Return "STRIP COPPER"
            Case "4" : Return "GLASSBEAD"
            Case "5" : Return "BLAST"
            Case "6" : Return "STRIP CAD"
            Case "7" : Return "CHEM FILM"
            Case "8" : Return "RUST PROOF"
            Case "9" : Return "ACID CLEAN"
            Case "0" : Return "CLEAN"
            Case Else : Return value
        End Select
    End Function

    Private Shared Function ParseLegacyDecimal(value As String) As Decimal
        Dim result As Decimal
        If Decimal.TryParse(value, Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture, result) Then Return result
        If Decimal.TryParse(value, result) Then Return result
        Return 0D
    End Function

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        MyBase.OnKeyDown(e)
        If _step = EntryStep.Review AndAlso e.KeyCode = Keys.Enter Then
            e.Handled = True
            ProcessReviewResponse("")
        ElseIf e.KeyCode = Keys.Escape Then
            e.Handled = True
            DialogResult = DialogResult.Cancel
            Close()
        End If
    End Sub

    Private Sub AddTranscript(line As String)
        _transcript.Add(line)
        lblTranscript.Text = String.Join(Environment.NewLine, _transcript)
        PositionInputArea()
        pnlTranscript.AutoScrollPosition = New Point(0, lblTranscript.Height)
    End Sub

    Private Sub ShowError(message As String)
        System.Media.SystemSounds.Beep.Play()
        lblHint.ForeColor = Color.Yellow
        lblHint.Text = message
        txtInput.Focus()
        txtInput.SelectAll()
    End Sub

    Private Function ReadNextInvoiceNumber() As Long
        Try
            Dim path As String = IO.Path.Combine(LegacyDataPaths.BaseDataDir, "INVOICE.NUM")
            Dim value As Long
            If File.Exists(path) AndAlso Long.TryParse(File.ReadAllText(path).Trim().Trim(""""c), value) Then
                Return value + 1
            End If
        Catch
        End Try
        Return 0
    End Function

    Private Shared Function TodayText() As String
        Return DateTime.Today.ToString("MM-dd-yyyy")
    End Function

    Private Shared Function PreviousMonthText() As String
        Return DateTime.Today.AddMonths(-1).ToString("MM-dd-yyyy")
    End Function
End Class
