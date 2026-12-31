Option Strict On
Option Explicit On

Imports System.IO
Imports System.Text

' Price List (PLIST.ASC) rule checks. Uses a throw-away temp folder only.
Friend Module PriceListChecks
    Private count As Integer

    Private Sub Check(condition As Boolean, message As String)
        If Not condition Then Throw New InvalidOperationException("FAILED (Price List): " & message)
        count += 1
    End Sub

    Friend Function Run() As Integer
        count = 0
        CustomerNameChecks()
        ProcedureNameChecks()
        StandardProcedureChecks()
        FileChecks()
        Return count
    End Function

    Private Sub CustomerNameChecks()
        Check(PriceListRules.ValidateCustomerName("A&AMACHI") Is Nothing, "& is allowed in a customer name.")
        Check(PriceListRules.ValidateCustomerName("CAN-AMMA") Is Nothing, "Dash is allowed in a customer name.")
        Check(PriceListRules.ValidateCustomerName("3VFASTEN") Is Nothing, "Leading digit is allowed.")
        Check(PriceListRules.ValidateCustomerName("A") Is Nothing, "One-character name is allowed.")
        Check(PriceListRules.ValidateCustomerName("&ABC") IsNot Nothing, "Leading & is rejected.")
        Check(PriceListRules.ValidateCustomerName("AB CD") IsNot Nothing, "Space is rejected.")
        Check(PriceListRules.ValidateCustomerName("AB.CD") IsNot Nothing, "Period is rejected.")
        Check(PriceListRules.ValidateCustomerName("") IsNot Nothing, "Empty name is rejected.")

        Check(PriceListRules.DeriveFileName("A-1 Machine") = "A1MACHIN", "Real name derives an 8 character filename.")
        Check(PriceListRules.DeriveFileName("Smith & Jones Co") = "SMITH&JO", "Derived filename keeps &.")
        Check(PriceListRules.DeriveFileName("3V FASTENERS") = "3VFASTEN", "Derived filename keeps digits.")
    End Sub

    Private Sub ProcedureNameChecks()
        Dim err As String = Nothing
        Check(PriceListRules.ResolveProcedureName("zinc", "", err) = "ZINC", "Procedure name is upper-cased.")
        Check(PriceListRules.ResolveProcedureName("%MAG", "", err) = "%MAG", "% prefix is allowed.")
        Check(PriceListRules.ResolveProcedureName("PASS-CA61473-001", "", err) = "PASS-CA61473-001", "Dash names are allowed.")
        Check(PriceListRules.ResolveProcedureName("-NEW", "PASS-CA61473-001", err) = "PASS-NEW", "Leading dash continues the previous prefix.")
        Check(PriceListRules.ResolveProcedureName("-NEW", "ZINC", err) = "ZINC-NEW", "Leading dash continues a previous name without a dash.")
        Check(PriceListRules.ResolveProcedureName("-NEW", "", err) Is Nothing, "Leading dash with no previous procedure is rejected.")
        Check(PriceListRules.ResolveProcedureName("A--B", "", err) Is Nothing, "Double dash is rejected.")
        Check(PriceListRules.ResolveProcedureName("A""B", "", err) Is Nothing, "Quote is rejected.")
        Check(PriceListRules.ResolveProcedureName(New String("A"c, 28), "", err) Is Nothing, "More than 27 characters is rejected.")
        Check(PriceListRules.ResolveProcedureName(New String("A"c, 27), "", err) IsNot Nothing, "27 characters is accepted.")
        Check(PriceListRules.ResolveProcedureName("1ZINC", "", err) Is Nothing, "Name starting with a digit is rejected.")
        Check(PriceListRules.ResolveProcedureName("", "", err) Is Nothing, "Empty name is rejected.")
    End Sub

    Private Sub StandardProcedureChecks()
        Dim std As New List(Of String) From {"PASS", "ZINC", "ALODINE"}
        Check(PriceListRules.IsStandardProcedure("ZINC PLATE", std), "Name containing a standard name is standard.")
        Check(PriceListRules.IsStandardProcedure("PASS-CA61473-001", std), "Dash name with matching prefix is standard.")
        Check(PriceListRules.IsStandardProcedure("PASSIVATE-X", std) = False, "Dash prefix must match exactly.")
        Check(PriceListRules.IsStandardProcedure("Z", std) = False, "A short fragment is not standard.")
        Check(PriceListRules.IsStandardProcedure("COPPER", std) = False, "Unknown name is not standard.")
        Check(PriceListRules.StandardCoreName("PASS-CA61473-001") = "PASS", "Core name is the part before the first dash.")
        Check(PriceListRules.StandardCoreName("ZINC") = "ZINC", "Core name without a dash is the whole name.")
    End Sub

    Private Sub FileChecks()
        Dim dir As String = Path.Combine(Path.GetTempPath(), "PriceListChecks-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(dir)
        Try
            Dim marker As Byte() = {&H1A}

            ' Appending must land before the Ctrl-Z marker, and the marker must be kept
            Dim prc As String = Path.Combine(dir, "T.PRC")
            File.WriteAllBytes(prc, Encoding.Latin1.GetBytes("""PENE"",""09-24-2012"",55,0,""/EA""" & vbCrLf).Concat(marker).ToArray())
            PriceListRules.AppendDosLines(prc, {PriceListRules.FormatPriceListRecord("ZINC", "12-31-2026", 55D, 0.25D, "/EA")})
            Dim bytes As Byte() = File.ReadAllBytes(prc)
            Check(bytes(bytes.Length - 1) = &H1A, "Ctrl-Z marker is kept at the end.")
            Check(Array.IndexOf(bytes, CByte(&H1A)) = bytes.Length - 1, "Only one Ctrl-Z marker, at the end.")
            Dim text As String = Encoding.Latin1.GetString(bytes)
            Check(text.Contains("""ZINC"",""12-31-2026"",55,.25,""/EA"""), "Record uses DOS number format.")
            Check(text.IndexOf("PENE", StringComparison.Ordinal) < text.IndexOf("ZINC", StringComparison.Ordinal), "Existing record stays first.")

            ' File without a marker or trailing newline
            Dim plain As String = Path.Combine(dir, "P.PRC")
            File.WriteAllText(plain, """A"",""01-01-2020"",1,1,""/EA""", Encoding.Latin1)
            PriceListRules.AppendDosLines(plain, {"""B"""})
            Check(File.ReadAllText(plain, Encoding.Latin1) = """A"",""01-01-2020"",1,1,""/EA""" & vbCrLf & """B""" & vbCrLf, "Missing newline is added and no marker invented.")

            ' New file
            Dim fresh As String = Path.Combine(dir, "N.PRC")
            PriceListRules.AppendDosLines(fresh, {"""X"""})
            Check(File.ReadAllText(fresh, Encoding.Latin1) = """X""" & vbCrLf, "New file is created.")

            ' Standard procedure list
            File.WriteAllBytes(Path.Combine(dir, "PROCDURE.DAT"), Encoding.Latin1.GetBytes("MAG" & vbCrLf & "PENE" & vbCrLf).Concat(marker).ToArray())
            PriceListRules.AppendStandardProcedure(dir, "ZINC-CA123")
            Dim list As List(Of String) = PriceListRules.LoadStandardProcedures(dir)
            Check(list.Count = 3 AndAlso list(2) = "ZINC", "Standard list gains only the name before the dash and reads back.")

            ' New customer registration
            File.WriteAllBytes(Path.Combine(dir, "REALNAME.DAT"), Encoding.Latin1.GetBytes("""3VFASTEN.PRC""" & vbCrLf & """3V FASTENERS""" & vbCrLf).Concat(marker).ToArray())
            PriceListRules.RegisterNewCustomer(dir, "NEWCUST", "NEW CUSTOMER INC")
            Dim real As String = Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(dir, "REALNAME.DAT")))
            Check(real = """3VFASTEN.PRC""" & vbCrLf & """3V FASTENERS""" & vbCrLf & """NEWCUST.PRC""" & vbCrLf & """NEW CUSTOMER INC""" & vbCrLf & ChrW(&H1A), "REALNAME.DAT gets filename and real name before the marker.")
            Dim pls As String = Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(dir, "CUSTOMER.PLS")))
            Check(pls = """NEWCUST""" & vbCrLf & ChrW(&H1A), "CUSTOMER.PLS holds the new customer.")
            Check(PriceListRules.ReadLastCustomer(dir) = "NEWCUST", "Last customer reads back without quotes or Ctrl-Z.")
            File.WriteAllText(Path.Combine(dir, "CUSTOMER.PLS"), """A&B""", Encoding.Latin1)
            Check(PriceListRules.ReadLastCustomer(dir) = "A&B", "Last customer reads without trailing newline or marker.")
            File.Delete(Path.Combine(dir, "CUSTOMER.PLS"))
            Check(PriceListRules.ReadLastCustomer(dir) = "", "Missing CUSTOMER.PLS gives an empty name.")

            ' Option K: price up by percent, min charge and procedure unchanged, date = today, marker kept
            Dim inc As String = Path.Combine(dir, "INC.PRC")
            File.WriteAllBytes(inc, Encoding.Latin1.GetBytes("""PASS-CA61473-001"",""09-27-2012"",55,.2,""/EA""" & vbCrLf & """ZINC"",""01-02-2015"",30,10,""/LB""" & vbCrLf).Concat(marker).ToArray())
            Check(PriceListRules.IncreasePrices(inc, 5D, "12-31-2026") = 2, "Increase reports two records.")
            Dim incText As String = Encoding.Latin1.GetString(File.ReadAllBytes(inc))
            Check(incText = """PASS-CA61473-001"",""12-31-2026"",55,.21,""/EA""" & vbCrLf & """ZINC"",""12-31-2026"",30,10.5,""/LB""" & vbCrLf & ChrW(&H1A), "Increase changes only price and date and keeps the marker.")
            Check(Not File.Exists(inc & ".TMP"), "Temp file is cleaned up.")

            ' Unreadable file must be left exactly as it was
            Dim bad As String = Path.Combine(dir, "BAD.PRC")
            Dim badBytes As Byte() = Encoding.Latin1.GetBytes("PASS|09-27-2012|55|.2|/EA" & vbCrLf)
            File.WriteAllBytes(bad, badBytes)
            Check(PriceListRules.IncreasePrices(bad, 5D, "12-31-2026") = -1, "Unreadable file is refused.")
            Check(File.ReadAllBytes(bad).SequenceEqual(badBytes), "Unreadable file is not modified.")
            Check(PriceListRules.IncreasePrices(Path.Combine(dir, "NONE.PRC"), 5D, "12-31-2026") = -1, "Missing file is refused.")

            ' Option T: every matching record with min charge > 0 changes; zero-min and non-matching records do not
            Dim mc As String = Path.Combine(dir, "MC.PRC")
            Dim mcOriginal As String = """PASS-A"",""01-01-2020"",30,5,""/EA""" & vbCrLf & """PASS-B"",""01-01-2020"",40,6,""/EA""" & vbCrLf &
                                       """PASS-NC"",""01-01-2020"",0,7,""/EA""" & vbCrLf & """ZINC"",""01-01-2020"",20,8,""/LB""" & vbCrLf
            File.WriteAllBytes(mc, Encoding.Latin1.GetBytes(mcOriginal).Concat(marker).ToArray())
            Check(PriceListRules.ChangeMinCharge(mc, "PASS", 55.5D, "12-31-2026") = 2, "Both matching records with a min charge change.")
            Dim mcText As String = Encoding.Latin1.GetString(File.ReadAllBytes(mc))
            Check(mcText = """PASS-A"",""12-31-2026"",55.5,5,""/EA""" & vbCrLf & """PASS-B"",""12-31-2026"",55.5,6,""/EA""" & vbCrLf &
                           """PASS-NC"",""01-01-2020"",0,7,""/EA""" & vbCrLf & """ZINC"",""01-01-2020"",20,8,""/LB""" & vbCrLf & ChrW(&H1A),
                  "Only matching records with min charge > 0 are changed; date stamped only on those; marker kept.")

            ' Nothing to change must leave the file byte-for-byte alone
            Dim before As Byte() = File.ReadAllBytes(mc)
            Check(PriceListRules.ChangeMinCharge(mc, "NOSUCH", 10D, "12-31-2026") = 0, "No match reports zero changes.")
            Check(File.ReadAllBytes(mc).SequenceEqual(before), "No match leaves the file unchanged.")

            ' Comma-decimal culture must not corrupt the record
            Dim oldCulture = Globalization.CultureInfo.CurrentCulture
            Try
                Globalization.CultureInfo.CurrentCulture = New Globalization.CultureInfo("fr-FR")
                Check(PriceListRules.ChangeMinCharge(mc, "ZINC", 12.5D, "12-31-2026") = 1, "Change works under fr-FR.")
                Check(Encoding.Latin1.GetString(File.ReadAllBytes(mc)).Contains("""ZINC"",""12-31-2026"",12.5,8,""/LB"""), "Record uses invariant decimal point under fr-FR.")
            Finally
                Globalization.CultureInfo.CurrentCulture = oldCulture
            End Try
        Finally
            Directory.Delete(dir, True)
        End Try
    End Sub
End Module
