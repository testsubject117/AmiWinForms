Option Strict On
Option Explicit On

Imports System.Globalization
Imports System.IO

Module Program
    Private checks As Integer

    Public Sub Main()
        Dim originalCulture As CultureInfo = CultureInfo.CurrentCulture
        Try
            For Each cultureName As String In {"en-US", "fr-FR"}
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName)
                RunChecks()
            Next
            Console.WriteLine("PASS: " & checks.ToString(CultureInfo.InvariantCulture) & " Invoice pricing regression checks. No production files were written.")
        Finally
            CultureInfo.CurrentCulture = originalCulture
        End Try
    End Sub

    Private Sub RunChecks()
        Dim entry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""CLEAN"",""10-28-2026"",10,1.25,""/EA""")
        Check(entry.ProcedureName = "CLEAN", "Procedure name is parsed.")
        Check(entry.EffectiveDate = "10-28-2026", "Effective date is parsed.")
        Check(entry.MinimumCharge = 10D, "Minimum charge uses invariant decimal parsing.")
        Check(entry.Price = 1.25D, "Price uses invariant decimal parsing.")
        Check(entry.PriceType = "/EA", "Price type is normalized.")

        Check(InvoiceProcedureDefaults.FromShopCard("TESTCUST", "NORMAL EACH TEST") = "NORMAL",
              "Normal customer defaults use the first ShopCard part token.")
        Check(InvoiceProcedureDefaults.FromShopCard("PSIBEARI", "P123-45 BEARING") = "123",
              "PSI Bearing defaults remove the leading P and truncate at the hyphen.")
        Check(InvoiceProcedureDefaults.FromShopCard("psibeari", "PABC BEARING") = "ABC",
              "PSI Bearing customer matching is case-insensitive.")
        Check(InvoiceProcedureDefaults.FromShopCard("PSIBEARI", "AB-12 BEARING") = "AB",
              "PSI Bearing defaults truncate a hyphenated token without a leading P.")
        Check(InvoiceCustomerDefaults.PrintFaaStamp("STARENGI") AndAlso
              InvoiceCustomerDefaults.PrintFaaStamp("PACIFICC") AndAlso
              InvoiceCustomerDefaults.PrintFaaStamp("HUMMINGB"),
              "DOS FAA customer groups default the FAA stamp on.")
        Check(InvoiceCustomerDefaults.PrintFaaStamp(" westernc "),
              "FAA stamp customer matching ignores case and surrounding spaces.")
        Check(Not InvoiceCustomerDefaults.PrintFaaStamp("TESTCUST"),
              "Customers outside the DOS FAA groups default the FAA stamp off.")

        Dim acceptance As New InvoiceAcceptanceCriteria()
        acceptance.Initialize({
            New InvoiceAcceptanceSource With {.InspectionMethod = "M", .QuantityAccepted = 12, .QuantityRejected = 1, .ReasonRejected = "Porosity", .HasMagneticSpecification = True},
            New InvoiceAcceptanceSource With {.InspectionMethod = "P", .QuantityAccepted = 8, .QuantityRejected = 2, .ReasonRejected = "Inclusions", .HasPenetrantSpecification = True},
            New InvoiceAcceptanceSource With {.InspectionMethod = "m", .QuantityAccepted = 3, .QuantityRejected = 0, .ReasonRejected = "Linear"}
        })
        Check(acceptance.IsInitialized, "Acceptance criteria records initialization.")
        Check(acceptance.Values(1) = "12" AndAlso acceptance.Values(2) = "1" AndAlso acceptance.Values(3) = "3" AndAlso acceptance.Values(4) = "0",
              "Magnetic quantities populate consecutive accepted/rejected slots.")
        Check(acceptance.Values(29) = "8" AndAlso acceptance.Values(30) = "2",
              "Penetrant quantities populate slots beginning at 29.")
        Check(acceptance.MagneticReasonRejected = "\Porosity\Linear" AndAlso acceptance.PenetrantReasonRejected = "\Inclusions",
              "Acceptance rejection reasons remain separated by inspection method.")
        Check(acceptance.HasMagneticSpecification AndAlso acceptance.HasPenetrantSpecification,
              "Acceptance standard prompts are gated by ShopCard specification presence.")
        Dim acceptanceError As String = ""
        Check(acceptance.TrySetValue(56, "12345", acceptanceError) AndAlso acceptance.Values(56) = "12345",
              "Acceptance values allow five characters in slot 56.")
        Check(Not acceptance.TrySetValue(57, "1", acceptanceError), "Acceptance slots remain limited to 1 through 56.")
        Check(Not acceptance.TrySetValue(1, "123456", acceptanceError), "Acceptance values reject more than five characters.")
        Check(Not acceptance.TrySetValue(1, """1", acceptanceError), "Acceptance values reject quotes.")
        Check(acceptance.TrySetValue(1, "", acceptanceError) AndAlso acceptance.Values(1) = "",
              "Acceptance values may be cleared like the DOS editor.")

        Dim bodyCard As New InvoiceBodyCard With {
            .PartText = "P123-45 BEARING",
            .JobRouteNumber = "JOB 123",
            .SerialNumbers = New String("S"c, 50)
        }
        bodyCard.Procedures.Add("MAGNETIC INSPECTION")
        bodyCard.Procedures.Add("CLEAN")
        Dim bodyLines As List(Of String) = InvoiceBodyBuilder.BuildCardLines({bodyCard})
        Check(bodyLines.Count = 5 AndAlso bodyLines.All(Function(line) line.Length = 43),
              "Invoice body card lines use the DOS 43-character width.")
        Check(bodyLines(0).StartsWith("P123-45 BEARING".PadRight(28) & "MAGNETIC INS"),
              "Invoice body first line combines the part column and first procedure.")
        Check(bodyLines(1) = (Space(28) & "CLEAN").PadRight(43),
              "Additional Invoice procedures begin in DOS column 29.")
        Check(bodyLines(2) = "JOB 123".PadRight(43),
              "Invoice body appends the ShopCard job or route in the next empty DOS row.")
        Check(bodyLines(3) = New String("S"c, 43) AndAlso bodyLines(4) = New String("S"c, 7).PadRight(43),
              "Invoice body splits serial text across consecutive DOS-width rows.")
        Dim displayRows As List(Of String) = InvoiceBodyBuilder.BuildDisplayRows(bodyLines)
        Check(displayRows.Count = 20 AndAlso displayRows.All(Function(line) line.Length = 43),
              "Invoice body display always renders the DOS A-through-T grid.")
        Check(displayRows.Take(5).SequenceEqual(bodyLines) AndAlso
              displayRows.Skip(5).All(Function(line) line = Space(43)),
              "Invoice body display preserves populated rows and pads blank rows.")

        Dim editableRows As List(Of String) = InvoiceBodyBuilder.BuildDisplayRows({"FIRST", "SECOND"})
        Check(InvoiceBodyEditor.RowIndex("a") = 0 AndAlso InvoiceBodyEditor.RowIndex("T") = 19 AndAlso
              InvoiceBodyEditor.RowIndex("U") = -1,
              "Invoice body editor accepts only DOS row letters A through T.")
        Check(InvoiceBodyEditor.Swap(editableRows, 0, 1) AndAlso editableRows(0).StartsWith("SECOND") AndAlso editableRows(1).StartsWith("FIRST"),
              "Invoice body swap exchanges two fixed rows.")
        Check(InvoiceBodyEditor.Delete(editableRows, 0) AndAlso editableRows(0) = Space(43) AndAlso editableRows(1).StartsWith("FIRST"),
              "Invoice body delete blanks a row without shifting later rows.")
        Dim editError As String = ""
        Check(InvoiceBodyEditor.Add(editableRows, 2, "=INDENTED", editError) AndAlso editableRows(2) = " INDENTED".PadRight(43),
              "Invoice body add supports the DOS equals-sign leading-space convention.")
        Check(InvoiceBodyEditor.Add(editableRows, 3, "B", editError) AndAlso
              editableRows(3) = "(BAC) Processor Vendor Code, 560449".PadRight(43),
              "Invoice body add expands DOS one-line shortcuts.")
        Check(Not InvoiceBodyEditor.Add(editableRows, 19, "G", editError) AndAlso editError = "NOT ENOUGH ROOM THERE",
              "Invoice body multi-line shortcuts enforce the DOS room check.")
        Check(Not InvoiceBodyEditor.Add(editableRows, 4, New String("X"c, 44), editError) AndAlso
              editError = "Line must be 43 characters or less.",
              "Invoice body add rejects free text wider than the DOS body.")
        Check(InvoiceBodyEditor.Add(editableRows, 0, "8", editError) AndAlso
              editableRows.All(Function(line) line.Length = 43),
              "Invoice body DOS presets preserve the fixed 43-character row width.")

        Dim combinedSerialCards As InvoiceBodyCard() = {
            New InvoiceBodyCard With {.SerialNumbers = "ABC"},
            New InvoiceBodyCard With {.SerialNumbers = "DEF"}
        }
        Check(InvoiceBodyBuilder.BuildCardLines(combinedSerialCards).Single() = "ABCDEF".PadRight(43),
              "Invoice body concatenates serial text across ShopCards before splitting DOS rows.")

        Dim saturnCard As New InvoiceBodyCard With {
            .CustomerCode = "SATURNFA",
            .HasMagnetic = True,
            .HasPenetrant = True,
            .HasBacProcedure = True
        }
        Dim automaticRows As List(Of String) = InvoiceBodyBuilder.BuildDisplayRows(
            InvoiceBodyBuilder.BuildCardLines({saturnCard}))
        Check(automaticRows(17) = "(BAC) Processor Vendor Code, 560449".PadRight(43),
              "BAC procedures place the DOS processor-vendor text on fixed row R.")
        Check(automaticRows(18) = "LOCKHEED vendor code PQA010 (For PENE Only)",
              "SATURNFA Penetrant text takes DOS precedence on fixed row S.")

        Dim magneticOnlyCard As New InvoiceBodyCard With {
            .CustomerCode = "saturnfa",
            .HasMagnetic = True
        }
        Check(InvoiceBodyBuilder.BuildDisplayRows(InvoiceBodyBuilder.BuildCardLines({magneticOnlyCard}))(18) =
              "LOCKHEED vendor code PQA010 (For MAG Only) ",
              "SATURNFA Magnetic text uses the exact fixed-row DOS wording.")

        Dim pacificLines As List(Of String) = InvoiceBodyBuilder.BuildPacificComponentLines(
            New Dictionary(Of Integer, Integer) From {{0, 2}, {1, 3}, {9, 1}})
        Check(pacificLines.Count = 2 AndAlso
              pacificLines(0) = ("2 CAMSHAFT".PadRight(21) & "3 BOLTS & NUTS").PadRight(43),
              "PACIFICC packs two selected component quantities into one DOS body row.")
        Check(pacificLines(1) = "1 FULCRUM".PadRight(43),
              "PACIFICC pads an unmatched final component to the DOS body width.")

        Dim westernComponents As New List(Of String) From {
            "ADAPTER,PROP GOV. DRIVE", "ADAPTER & NUT,OIL FILTER", "CAMSHAFT"
        }
        Dim westernLines As List(Of String) = InvoiceBodyBuilder.BuildWesternComponentLines(
            westernComponents,
            New Dictionary(Of Integer, Integer) From {{0, 2}, {1, 1}, {2, 3}})
        Check(westernLines.Count = 2 AndAlso westernLines(0) = "2 ADAPTER,PROP GOV. DRIVE".PadRight(43),
              "WESTERNC leaves a selected item alone when the next item would exceed the DOS length limit.")
        Check(westernLines(1) = ("1 ADAPTER & NUT,OIL FILTER" & Space(7) & "3 CAMSHAFT"),
              "WESTERNC combines selected items when their text totals no more than 40 characters.")

        Dim westernPath As String = Path.GetTempFileName()
        Try
            File.WriteAllLines(westernPath, {"""ACC. HOUSING""", """ADAPTER,ACC. DRIVE""", ChrW(26)})
            Dim readWesternComponents As List(Of String) = InvoiceWesternComponentReader.ReadAll(westernPath)
            Check(readWesternComponents.SequenceEqual({"ACC. HOUSING", "ADAPTER,ACC. DRIVE"}),
                  "WESTERNC component reader preserves quoted commas and ignores DOS EOF markers.")
        Finally
            File.Delete(westernPath)
        End Try

        Dim commaEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""WASH, CLEAN"",""10-28-2026"",0,2.5,""/#""")
        Check(commaEntry.ProcedureName = "WASH, CLEAN", "Quoted commas remain inside procedure names.")

        Dim minimum As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(entry, 1D, 0D)
        Check(minimum.Amount = 10D, "Minimum charge floors a low per-each amount.")
        Check(minimum.BillingUnit = "M/C" AndAlso minimum.UsedMinimumCharge, "Minimum-charge result is identified.")

        Dim perEach As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(entry, 20D, 0D)
        Check(perEach.BasisQuantity = 20D AndAlso perEach.Amount = 25D, "Per-each pricing uses quantity received.")
        Check(perEach.BillingUnit = "/EA" AndAlso Not perEach.UsedMinimumCharge, "Per-each unit is retained above minimum.")

        Dim acceptedQuantity As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(entry, 20D, 12D, 0D)
        Check(acceptedQuantity.BasisQuantity = 12D AndAlso acceptedQuantity.Amount = 15D,
              "Normal per-each pricing uses accepted quantity when supplied.")
        Dim defaultedAcceptedQuantity As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(entry, 20D, 0D, 0D)
        Check(defaultedAcceptedQuantity.BasisQuantity = 20D,
              "Normal per-each pricing defaults a missing accepted quantity from quantity received.")
        Dim chemFilmEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""CHEM FILM"",""10-28-2026"",0,2,""/EA""")
        Dim chemFilm As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(chemFilmEntry, 20D, 12D, 0D)
        Check(chemFilm.BasisQuantity = 20D AndAlso chemFilm.Amount = 40D,
              "Chem Film per-each pricing uses quantity received instead of accepted quantity.")
        Dim anodizeEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""ANODIZE TYPE II"",""10-28-2026"",0,3,""/EA""")
        Dim anodize As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(anodizeEntry, 20D, 12D, 0D)
        Check(anodize.BasisQuantity = 20D AndAlso anodize.Amount = 60D,
              "Anodize per-each pricing uses quantity received instead of accepted quantity.")

        Dim perPoundEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""BLAST"",""10-28-2026"",0,4,""/#""")
        Dim perPound As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(perPoundEntry, 99D, 2.5D)
        Check(perPound.BasisQuantity = 2.5D AndAlso perPound.Amount = 10D, "Per-pound pricing uses weight rather than quantity.")
        Check(perPound.BillingUnit = "/#", "Per-pound unit is retained.")

        Dim zeroEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""CORRECTED CERT"",""10-28-2026"",0,0,""/EA""")
        Dim zeroResult As InvoicePriceCalculation = InvoicePricingCalculator.Calculate(zeroEntry, 1D, 0D)
        Check(zeroResult.Amount = 0D AndAlso Not zeroResult.UsedMinimumCharge, "Zero-price corrected certification is not marked as minimum charge.")

        Check(InvoiceSpecialPricing.Identify("SALT SPRAY") = InvoiceSpecialProcedureKind.SaltSpray,
              "Salt procedure names select Salt Spray pricing.")
        Check(InvoiceSpecialPricing.Identify("HIGH HUMIDITY") = InvoiceSpecialProcedureKind.HighHumidity,
              "High Humidity procedure names select High Humidity pricing.")
        Check(InvoiceSpecialPricing.Identify("COPPER SULFATE") = InvoiceSpecialProcedureKind.CopperSulfate,
              "Copper Sulfate procedure names select Copper Sulfate pricing.")
        Check(InvoiceSpecialPricing.Identify("CLEAN") = InvoiceSpecialProcedureKind.None,
              "Normal procedures do not select special pricing.")
        Check(InvoiceSpecialPricing.SectionField(InvoiceSpecialProcedureKind.SaltSpray) = 14 AndAlso
              InvoiceSpecialPricing.SectionField(InvoiceSpecialProcedureKind.CopperSulfate) = 17 AndAlso
              InvoiceSpecialPricing.SectionField(InvoiceSpecialProcedureKind.HighHumidity) = 19,
              "Special pricing uses the DOS ShopCard section 2 fields.")
        Check(InvoiceSpecialPricing.ParsePieceCount("6 Hours: 24") = 6D,
              "High Humidity piece parsing ignores trailing hours text.")

        Dim specialEntry As InvoicePriceListEntry = InvoicePriceListReader.ParseLine("""SALT SPRAY"",""10-28-2026"",10,2,""/EA""")
        Dim specialMinimum As InvoicePriceCalculation = InvoiceSpecialPricing.Calculate(specialEntry, 3D)
        Check(specialMinimum.BasisQuantity = 3D AndAlso specialMinimum.Amount = 10D,
              "Special pricing uses piece count and applies the minimum charge.")
        Check(specialMinimum.BillingUnit = "M/C" AndAlso specialMinimum.UsedMinimumCharge,
              "Special minimum-charge results are identified.")
        Dim specialPerEach As InvoicePriceCalculation = InvoiceSpecialPricing.Calculate(specialEntry, 6D)
        Check(specialPerEach.Amount = 12D AndAlso specialPerEach.BillingUnit = "/EA" AndAlso Not specialPerEach.UsedMinimumCharge,
              "Special pricing retains per-each pricing above the minimum.")
        Dim specialSummary As String = InvoiceSpecialPricing.BuildSummary(InvoiceSpecialProcedureKind.SaltSpray, 10D, 8D, 2D)
        Check(specialSummary.Length = 43 AndAlso specialSummary.StartsWith("Salt Spray 10 pcs  Acc: 8  Rej: 2", StringComparison.Ordinal),
              "Special summaries preserve DOS wording and 43-character padding.")
        Check(InvoiceSpecialPricing.BuildSpecificationSuffix(InvoiceSpecialProcedureKind.SaltSpray, 10D, 8D, 2D) =
              "/SALT SPRAY 10 8A 2R",
              "Special specification suffixes preserve DOS encoding.")

        Dim tempPath As String = Path.GetTempFileName()
        Try
            File.WriteAllLines(tempPath, {
                """CLEAN"",""10-28-2026"",10,1.25,""/EA""",
                "",
                """BLAST"",""10-28-2026"",0,4,""/#""",
                ChrW(26)
            })
            Dim entries As List(Of InvoicePriceListEntry) = InvoicePriceListReader.ReadAll(tempPath)
            Check(entries.Count = 2, "Blank lines and DOS EOF markers in price lists are ignored.")
        Finally
            File.Delete(tempPath)
        End Try

        Dim appendPath As String = Path.GetTempFileName()
        Try
            File.WriteAllText(appendPath, "")
            InvoicePriceListReader.Append(appendPath, New InvoicePriceListEntry With {
                .ProcedureName = "WASH, CLEAN",
                .EffectiveDate = "11-11-2026",
                .MinimumCharge = 12.5D,
                .Price = 1.25D,
                .PriceType = "/EA"
            })
            Dim appendedText As String = File.ReadAllText(appendPath).Trim()
            Check(appendedText = """WASH, CLEAN"",""11-11-2026"",12.5000,1.2500,""/EA""", "Appended records use DOS-compatible invariant formatting.")
            Dim appendedEntries As List(Of InvoicePriceListEntry) = InvoicePriceListReader.ReadAll(appendPath)
            Check(appendedEntries.Count = 1 AndAlso appendedEntries(0).ProcedureName = "WASH, CLEAN", "Appended records read back without data loss.")
        Finally
            File.Delete(appendPath)
        End Try

        ExpectException(Of InvalidDataException)(
            Sub() InvoicePriceListReader.ParseLine("""BROKEN"",10"),
            "Malformed records are rejected.")
        ExpectException(Of InvalidDataException)(
            Sub() InvoicePricingCalculator.Calculate(New InvoicePriceListEntry With {.PriceType = "/GAL"}, 1D, 1D),
            "Unsupported pricing units are rejected.")
        ExpectException(Of ArgumentOutOfRangeException)(
            Sub() InvoicePricingCalculator.Calculate(entry, -1D, 0D),
            "Negative quantity is rejected.")
        ExpectException(Of ArgumentOutOfRangeException)(
            Sub() InvoiceSpecialPricing.Calculate(specialEntry, -1D),
            "Negative special piece count is rejected.")

        TestInvoiceRecordUpdate()
        TestInvoicePrintLayout()
        TestInvoiceCustomerAddressReader()
        TestInvoiceReviewCardSelection()
        TestInvoiceReviewActionGate()
    End Sub

    Private Sub TestInvoiceReviewCardSelection()
        Dim cardIndex As Integer = -1
        Check(InvoiceReviewCardSelection.TryGetCardIndex("1", 14, cardIndex) AndAlso cardIndex = 0,
              "Invoice review selects the first ShopCard by number.")
        Check(InvoiceReviewCardSelection.TryGetCardIndex("9", 14, cardIndex) AndAlso cardIndex = 8,
              "Invoice review preserves single-digit ShopCard selection.")
        Check(InvoiceReviewCardSelection.TryGetCardIndex("10", 14, cardIndex) AndAlso cardIndex = 9,
              "Invoice review supports the first multi-digit ShopCard selection.")
        Check(InvoiceReviewCardSelection.TryGetCardIndex("14", 14, cardIndex) AndAlso cardIndex = 13,
              "Invoice review supports the last allowed ShopCard selection.")
        Check(Not InvoiceReviewCardSelection.TryGetCardIndex("0", 14, cardIndex),
              "Invoice review rejects ShopCard position zero.")
        Check(Not InvoiceReviewCardSelection.TryGetCardIndex("15", 14, cardIndex),
              "Invoice review rejects positions beyond the displayed ShopCards.")
        Check(Not InvoiceReviewCardSelection.TryGetCardIndex("A", 14, cardIndex),
              "Invoice review leaves letter commands out of numeric ShopCard selection.")
    End Sub

    Private Sub TestInvoiceReviewActionGate()
        Dim gate As New InvoiceReviewActionGate()
        Check(gate.BeginAction(InvoiceReviewAction.PrintAndUpdate, 10.99D),
              "Print/update requires acknowledgment for an unusual low total.")
        Check(gate.PendingAction = InvoiceReviewAction.PrintAndUpdate,
              "The unusual-total gate preserves the pending print/update action.")
        gate.Cancel()
        Check(gate.PendingAction = InvoiceReviewAction.None,
              "Canceling unusual-total confirmation clears the pending action.")

        Check(gate.BeginAction(InvoiceReviewAction.UpdateOnly, 501D),
              "Update-only requires acknowledgment for an unusual high total.")
        gate.Acknowledge(501D)
        Check(Not gate.BeginAction(InvoiceReviewAction.PrintAndUpdate, 501D),
              "Acknowledgment is reused when switching D/U actions at the same total.")
        Check(gate.BeginAction(InvoiceReviewAction.UpdateOnly, 502D),
              "Changing an unusual total requires a fresh acknowledgment.")
        Check(Not gate.BeginAction(InvoiceReviewAction.UpdateOnly, 500D),
              "Normal totals bypass unusual-total confirmation.")
    End Sub

    Private Sub TestInvoicePrintLayout()
        Check(Not InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(0D), "Zero-dollar invoices do not trigger the DOS unusual-total warning.")
        Check(InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(10.99D), "Positive totals below eleven dollars trigger the unusual-total warning.")
        Check(Not InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(11D), "Eleven dollars is the lower normal-total boundary.")
        Check(Not InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(500D), "Five hundred dollars is the upper normal-total boundary.")
        Check(InvoicePrintLayout.RequiresUnusualTotalAcknowledgment(500.01D), "Totals above five hundred dollars trigger the unusual-total warning.")

        Dim draft As InvoiceDraft = CreateUpdateDraft()
        draft.CertifiedInspector = "JAMES E. JORDAN"
        draft.DateReceived = "12-09-2026"
        draft.DateTested = "12-10-2026"
        draft.PrintFaaStamp = True
        draft.CustomerDisplayName = "Saturn Fasteners"
        draft.CustomerAddressLine1 = "100 Test Way"
        draft.CustomerAddressLine2 = "Hartford , CT06101"
        draft.CustomerAddressLine3 = "(860)555-1212"
        draft.EngineModel = "PT6A"
        draft.EngineSerialNumber = "SN123"
        draft.BodyLines.Add("P123-45 SATURN TEST         CLEAN")
        draft.BodyLines.Add(Space(28) & "P123")
        draft.Cards.Add(New InvoiceCardDraft With {
            .ShopCard = New ShopCardRecord With {
                .NumberOfPans = "3",
                .NumberOfBoxes = "4CR 2"
            }
        })
        draft.AcceptanceCriteria.Initialize({
            New InvoiceAcceptanceSource With {
                .InspectionMethod = "M",
                .QuantityAccepted = 9,
                .QuantityRejected = 1,
                .ReasonRejected = "Porosity",
                .HasMagneticSpecification = True
            }
        })
        draft.Cards(0).ShopCard.SetSection(2, 6, "YES")
        draft.Cards(0).ShopCard.SetSection(4, 2, "YES")
        draft.Cards(0).ShopCard.SetSection(4, 3, "MAG-SPEC")
        draft.Cards(0).ShopCard.SetSection(5, 2, "YES")
        draft.Cards(0).ShopCard.SetSection(5, 3, "PENE-SPEC")

        Dim lines As List(Of String) = InvoicePrintLayout.BuildLines(draft, New Date(2026, 12, 10))
        Check(lines(0).Length = 79 AndAlso lines(0).EndsWith("390201", StringComparison.Ordinal),
              "Printed invoice number is right-aligned to the DOS 79-column width.")
        Check(lines.Contains("All work was performed in") AndAlso lines.Contains("FAA Station # VMGR331L"),
              "The complete DOS FAA certification prints when enabled.")
        Check(lines.Contains("        Saturn Fasteners"), "Resolved customer name begins at the DOS ninth column.")
        Check(lines.Contains("        100 Test Way") AndAlso lines.Contains("        Hartford , CT06101") AndAlso
              lines.Contains("        (860)555-1212"), "DOS phone-list address lines print at column nine.")
        Check(lines.Contains("ENGINE MDL: PT6A  SER#: SN123"), "Special-customer engine model and serial TOPLINE prints.")
        Check(lines.Any(Function(line) line.StartsWith("12-10-2026", StringComparison.Ordinal) AndAlso
                                      line.IndexOf("12-09-2026", StringComparison.Ordinal) = 13 AndAlso
                                      line.IndexOf("PO20", StringComparison.Ordinal) = 38),
              "Print header uses the DOS date, received, tested, and PO columns.")
        Check(lines.Any(Function(line) line.IndexOf("5Pan 3Box 7Crate", StringComparison.Ordinal) = 63),
              "Pan, box, and crate counts from all ShopCards print in the DOS container column.")
        Check(lines.Any(Function(line) line.Length >= 55 AndAlso
                                      line.Substring(12, 43).TrimEnd() = "P123-45 SATURN TEST         CLEAN"),
              "Invoice body rows are preserved in the DOS body column.")
        Dim detailLines As List(Of String) = InvoicePrintLayout.BuildDetailLines(draft)
        Check(detailLines(0).StartsWith("8 4#", StringComparison.Ordinal) AndAlso
              detailLines(0).Substring(12, 43).TrimEnd() = "P123-45 SATURN TEST         CLEAN",
              "First procedure detail prints quantity/weight in columns 1-12 and body text in columns 13-55.")
        Check(detailLines(0).IndexOf("M/C", StringComparison.Ordinal) = 56 AndAlso
              detailLines(0).Length = 79 AndAlso detailLines(0).EndsWith("12.50", StringComparison.Ordinal),
              "Minimum-charge unit and amount print in the DOS unit and amount columns.")
        Check(detailLines(1).Substring(0, 12) = Space(12) AndAlso
              detailLines(1).IndexOf("12.50/EA", StringComparison.Ordinal) = 56 AndAlso
              detailLines(1).EndsWith("12.50", StringComparison.Ordinal),
              "Additional procedures omit repeated quantity and print their rate/unit and amount.")
        Check(lines.Any(Function(line) line.Length = 79 AndAlso line.EndsWith("TOTAL 25.00", StringComparison.Ordinal)),
              "Invoice total is invariant-formatted and right-aligned.")
        Check(lines.Contains("STEEL/HT/FINAL"), "Invoice footer prints distinct material, heat-treatment, and status values.")
        Check(lines.Contains(Space(7) & "MIL-S-5002DA1"), "Invoice footer prints DOS process specifications.")
        Check(lines.Contains(Space(14) & "ASTM-E-1444-01/MAG-SPEC"), "Invoice footer prints DOS magnetic specifications.")
        Check(lines.Contains(Space(23) & "MIL-STD-6866N1/PENE-SPEC"), "Invoice footer prints DOS penetrant specifications.")
        Check(lines.Any(Function(line) line.Contains("MAGNETIC ACCEPTANCE CRITERIA")),
              "Acceptance Criteria print with readable headings.")
        Check(lines.Any(Function(line) line.Contains("Accepted 9  Rejected 1")),
              "Acceptance quantities print as accepted/rejected pairs.")
        Check(lines.Last().Length = 79 AndAlso lines.Last().EndsWith("JAMES E. JORDAN", StringComparison.Ordinal),
              "Certified inspector is right-aligned to the DOS print width.")

        draft.PrintFaaStamp = False
        Dim noFaaLines As List(Of String) = InvoicePrintLayout.BuildLines(draft, New Date(2026, 12, 10))
        Check(Not noFaaLines.Contains("FAA Station # VMGR331L"), "FAA station text is omitted when disabled.")
    End Sub

    Private Sub TestInvoiceCustomerAddressReader()
        Dim dataDirectory As String = Path.Combine(Path.GetTempPath(), "AMiOffice-InvoiceAddress-" & Guid.NewGuid().ToString("N"))
        Dim phoneDirectory As String = Path.Combine(dataDirectory, "phone")
        Directory.CreateDirectory(phoneDirectory)
        Try
            File.WriteAllLines(Path.Combine(phoneDirectory, "S.LST"), {
                """SOMEONE ELSE"",""1 Other Rd"",""Albany"",""NY"",12207,518,5551000,""""",
                """Saturn Fasteners"",""100 Test Way"",""Hartford"",""CT"",6101,860,5551212,""FAX:5551213"""
            })
            Dim address As InvoiceCustomerAddress = InvoiceCustomerAddressReader.Find(dataDirectory, "Saturn Fasteners")
            Check(address IsNot Nothing AndAlso address.Street = "100 Test Way", "Invoice address lookup matches the exact resolved customer name.")
            Check(address IsNot Nothing AndAlso address.CityStateZip = "Hartford , CT06101", "Invoice address lookup reproduces DOS city, state, and five-digit ZIP formatting.")
            Check(address IsNot Nothing AndAlso address.Phone = "(860)555-1212", "Invoice address lookup reproduces DOS phone formatting.")
            Check(InvoiceCustomerAddressReader.Find(dataDirectory, "Missing Customer") Is Nothing, "Missing phone-list customers leave invoice address lines blank.")

            File.WriteAllText(Path.Combine(phoneDirectory, "B.LST"), "not,a,complete,record")
            Check(InvoiceCustomerAddressReader.Find(dataDirectory, "Broken") Is Nothing, "Malformed phone-list records are ignored safely.")
        Finally
            Directory.Delete(dataDirectory, recursive:=True)
        End Try
    End Sub

    Private Sub TestInvoiceRecordUpdate()
        Check(Not InvoiceRecordUpdateService.RequiresOverwriteConfirmation(Nothing, "SATURNFA"),
              "A missing Invoice record does not require overwrite confirmation.")
        Check(Not InvoiceRecordUpdateService.RequiresOverwriteConfirmation(
                  New InvoiceChkRecord With {.IsFound = True, .CompanyCode = "SATURNFA"}, "saturnfa"),
              "The same company does not require overwrite confirmation.")
        Check(Not InvoiceRecordUpdateService.RequiresOverwriteConfirmation(
                  New InvoiceChkRecord With {.IsFound = True, .CompanyCode = ""}, "SATURNFA"),
              "A blank legacy company does not require overwrite confirmation.")
        Check(InvoiceRecordUpdateService.RequiresOverwriteConfirmation(
                  New InvoiceChkRecord With {.IsFound = True, .CompanyCode = "OTHERCO"}, "SATURNFA"),
              "A different company requires explicit overwrite confirmation.")

        Dim logBookDraft As InvoiceDraft = CreateUpdateDraft()
        Dim logBookCard As InvoiceCardDraft = logBookDraft.Cards(0)
        Check(InvoiceRecordUpdateService.LogBookAcceptedQuantity(logBookCard) = "8",
              "LogBook accepted quantity falls back to quantity received when the ShopCard accepted field is blank.")
        logBookCard.ShopCard.SetSection(7, 3, "6")
        Check(InvoiceRecordUpdateService.LogBookAcceptedQuantity(logBookCard) = "6",
              "LogBook accepted quantity uses the ShopCard accepted field when present.")
        logBookCard.ShopCard.CustomerName = "WESTERNC"
        logBookDraft.EngineModel = "PT6A"
        logBookDraft.EngineSerialNumber = "SN123"
        Check(InvoiceRecordUpdateService.BuildSpecification(logBookCard, logBookDraft).Contains("MOD:PT6A/SN:SN123", StringComparison.Ordinal),
              "Western/Pacific LogBook specifications include the DOS engine model and serial format.")

        Dim dataDirectory As String = Path.Combine(Path.GetTempPath(), "AMiOffice-InvoiceUpdate-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(dataDirectory)
        Try
            File.WriteAllText(Path.Combine(dataDirectory, "INVOICE.NUM"), "390200" & Environment.NewLine)
            File.WriteAllText(Path.Combine(dataDirectory, "LASTINVO.ICE"), "389000,""11-30-2026""" & Environment.NewLine)
            File.WriteAllLines(Path.Combine(dataDirectory, "MONTH.INV"), {"300000", "0", "0"})
            File.WriteAllBytes(Path.Combine(dataDirectory, "INVOICE.CHK"), New Byte((390201 - 75000) * 26 - 1) {})
            File.WriteAllBytes(Path.Combine(dataDirectory, "INSPECT.DAT"), New Byte((390201 - 277000) * 13 - 1) {})

            Dim draft As InvoiceDraft = CreateUpdateDraft()
            InvoiceRecordUpdateService.Apply(dataDirectory, draft, New Date(2026, 12, 10))

            Dim journalLines() As String = File.ReadAllLines(Path.Combine(dataDirectory, "JOURNAL.CUR"))
            Check(journalLines.Length = 12, "Invoice update appends one six-line journal record per procedure.")
            Dim logLines() As String = File.ReadAllLines(Path.Combine(dataDirectory, "LOGBOOK.26"))
            Check(logLines.Length = 12 AndAlso logLines(3) = "390201", "Invoice update appends a twelve-field LogBook record.")
            Dim invoiceRecord As InvoiceChkRecord = InvoiceChkReader.ReadRecord(Path.Combine(dataDirectory, "INVOICE.CHK"), 390201)
            Check(invoiceRecord.IsFound AndAlso invoiceRecord.Amount = 25D AndAlso invoiceRecord.CompanyCode = "SATURNFA" AndAlso invoiceRecord.Flag = "J",
                  "Invoice update writes the complete legacy INVOICE.CHK record.")
            Dim inspectBytes() As Byte = File.ReadAllBytes(Path.Combine(dataDirectory, "INSPECT.DAT"))
            Dim inspectOffset As Integer = CInt((390201L - 277000L - 1L) * 13L)
            Check(CInt(InvoiceChkReader.DecodeMbfSingle(inspectBytes, inspectOffset + 9)) = 42,
                  "Invoice update writes the inspector number in MBF format.")
            Check(File.ReadAllText(Path.Combine(dataDirectory, "INVOICE.NUM")).Trim() = "390201",
                  "Invoice update advances INVOICE.NUM.")
            Check(File.ReadAllLines(Path.Combine(dataDirectory, "MONTH.INV")).SequenceEqual({"300000", "390200", "0"}),
                  "New-month tracking replaces the first eligible zero marker with the prior Invoice number.")

            Dim beforeJournal() As Byte = File.ReadAllBytes(Path.Combine(dataDirectory, "JOURNAL.CUR"))
            File.Delete(Path.Combine(dataDirectory, "INVOICE.NUM"))
            Directory.CreateDirectory(Path.Combine(dataDirectory, "INVOICE.NUM"))
            ExpectException(Of Exception)(
                Sub() InvoiceRecordUpdateService.Apply(dataDirectory, draft, New Date(2026, 12, 10)),
                "Invoice update reports a write failure.")
            Check(File.ReadAllBytes(Path.Combine(dataDirectory, "JOURNAL.CUR")).SequenceEqual(beforeJournal),
                  "Invoice update restores earlier files when a later write fails.")
        Finally
            Directory.Delete(dataDirectory, recursive:=True)
        End Try
    End Sub

    Private Function CreateUpdateDraft() As InvoiceDraft
        Dim draft As New InvoiceDraft With {
            .InvoiceNumber = 390201,
            .InspectorNumber = 42,
            .EngineModel = "TEST ENGINE"
        }
        Dim record As New ShopCardRecord With {
            .CustomerName = "SATURNFA",
            .PONumber = "PO20",
            .NumberOfPans = "2",
            .NumberOfBoxes = "1",
            .NumberOfCrates = "3",
            .PartNumberAndName = "P123-45 SATURN TEST",
            .QuantityReceived = "8",
            .Weight = "4",
            .Material = "STEEL",
            .HeatTreat = "HT"
        }
        Dim card As New InvoiceCardDraft With {
            .CardNumber = 992010,
            .ShopCard = record,
            .QuantityAccepted = 9,
            .QuantityRejected = 1,
            .ReasonRejected = "POROSITY",
            .WorkState = "Final"
        }
        card.Procedures.Add(New InvoiceProcedureDraft With {
            .PriceListEntry = New InvoicePriceListEntry With {.ProcedureName = "CLEAN", .Price = 1.25D},
            .Amount = 12.5D,
            .BillingUnit = "M/C",
            .SpecificationSuffix = "/SPEC-A"
        })
        card.Procedures.Add(New InvoiceProcedureDraft With {
            .PriceListEntry = New InvoicePriceListEntry With {.ProcedureName = "P123", .Price = 12.5D},
            .Amount = 12.5D,
            .BillingUnit = "/EA"
        })
        draft.Cards.Add(card)
        Return draft
    End Function

    Private Sub Check(condition As Boolean, message As String)
        If Not condition Then Throw New InvalidOperationException("FAILED: " & message)
        checks += 1
    End Sub

    Private Sub ExpectException(Of T As Exception)(action As Action, message As String)
        Try
            action()
        Catch ex As T
            checks += 1
            Return
        End Try
        Throw New InvalidOperationException("FAILED: " & message)
    End Sub
End Module
