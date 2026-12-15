Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Security.Cryptography
Imports System.Text

Module Program
    Private _assertions As Integer

    Sub Main(args As String())
        Dim temporaryDirectory As String = Path.Combine(Path.GetTempPath(), "DosTextSearch-" & Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory(temporaryDirectory)
        Try
            TestRenderer()
            TestSearch(temporaryDirectory)
            If args.Length > 0 Then TestReferenceDocument(args(0))
            Console.WriteLine("PASS: " & _assertions & " assertions.")
        Finally
            Directory.Delete(temporaryDirectory, True)
        End Try
    End Sub

    Private Sub Check(condition As Boolean, name As String)
        If Not condition Then Throw New InvalidOperationException("FAIL: " & name)
        _assertions += 1
    End Sub

    Private Sub TestRenderer()
        Dim result As DosTextSearchContext = DosTextSearchContext.Create("TEST" & vbCr & "NEXT", 0, 4)
        Check(result.Text = "NEXT...", "CR overwrites instead of making another line")
        Check(result.HighlightPositions.Length = 0, "overwritten highlights do not survive")

        result = DosTextSearchContext.Create("TEST" & vbCrLf & "NEXT", 0, 4)
        Check(result.Text = "...TEST" & vbLf & "NEXT...", "CRLF advances to the next row")
        Check(result.HighlightPositions.SequenceEqual({3, 4, 5, 6}), "CRLF preserves original match positions")

        result = DosTextSearchContext.Create("AAA" & vbFormFeed & "TEST" & vbFormFeed & "ZZZ", 4, 4)
        Check(result.Text = "...TEST...", "form feeds stop the context scan")

        result = DosTextSearchContext.Create("A" & vbTab & "TEST", 2, 4)
        Check(result.Text = "...A    TEST...", "tabs expand to eight-column stops")
        Check(result.HighlightPositions.SequenceEqual({8, 9, 10, 11}), "tab-expanded match positions")

        result = DosTextSearchContext.Create(New String("A"c, 60) & "TEST" & New String("Z"c, 60), 60, 4)
        Check(result.Text.Replace(vbLf, "") = "..." & New String("A"c, 50) & "TEST" & New String("Z"c, 50) & "...",
              "50 bytes of context per side, not sectors or 49 display characters")
        Check(result.Text.Split(ControlChars.Lf)(0).Length = 80, "80-column wrapping")

        result = DosTextSearchContext.Create("TEST", 0, 4)
        Check(result.Text = "...TEST...", "match at both file boundaries")
    End Sub

    Private Sub TestSearch(directoryPath As String)
        Dim filePath As String = Path.Combine(directoryPath, "SPECINDX.DOC")
        Dim service As New WordProcessorSearchService(directoryPath)
        File.WriteAllText(filePath, "TEST" & vbCr & "test" & vbCrLf & "TeSt", Encoding.Latin1)
        Dim lines As New List(Of Integer)()
        Dim progress As String = Nothing
        Dim count As Integer = service.SearchFileInteractive(filePath, "F:\WORD\SPECINDX.DOC", "tEsT",
            Sub(name) progress = name,
            Function(name, line, context)
                lines.Add(line)
                Return True
            End Function)
        Check(count = 3, "case-insensitive search")
        Check(lines.SequenceEqual({1, 1, 2}), "only LF increments the line counter")
        Check(progress = "F:\WORD\SPECINDX.DOC", "progress path")
        Check(service.SearchFileInteractive(filePath, "", "TEST", Nothing, Function(n, l, c) False) = 1,
              "N callback stops immediately after the first result")
        Check(service.SearchFileInteractive(filePath, "", "NOMATCH", Nothing, Nothing) = 0, "no matches")
        Check(service.SearchFileInteractive("missing", "", " ", Nothing, Nothing) = 0, "blank fragment cancels without opening a file")
        Check(service.SearchFilesInteractive("TEST", Nothing, Function(n, l, c) True) = 3,
              "Main Menu R still uses the separate physical-line method")

        File.WriteAllText(filePath, "ABABA", Encoding.Latin1)
        Check(service.SearchFileInteractive(filePath, "", "ABA", Nothing, Function(n, l, c) True) = 2,
              "search resumes one byte later and retains overlapping occurrences")
        Dim callbackFailed As Boolean = False
        Try
            service.SearchFileInteractive(filePath, "", "ABA", Nothing,
                Function(n, l, c) As Boolean
                    Throw New InvalidOperationException("callback failure")
                End Function)
        Catch ex As InvalidOperationException When ex.Message = "callback failure"
            callbackFailed = True
        End Try
        Check(callbackFailed, "callback failure is not reported as no matches")

        File.WriteAllText(filePath, "", Encoding.Latin1)
        Check(service.SearchFileInteractive(filePath, "", "TEST", Nothing, Nothing) = 0, "empty file")
        File.Delete(filePath)
        Dim missingFailed As Boolean = False
        Try
            service.SearchFileInteractive(filePath, "", "TEST", Nothing, Nothing)
        Catch ex As FileNotFoundException
            missingFailed = True
        End Try
        Check(missingFailed, "missing file is not reported as no matches")
    End Sub

    Private Sub TestReferenceDocument(filePath As String)
        Const expectedHash As String = "780D608EB81B231DCF727835D0ACF6AA0DBF59942F259A81E69703709D67EFE6"
        Dim hash As String = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filePath)))
        Check(hash = expectedHash, "reference document identity")
        Dim service As New WordProcessorSearchService(Path.GetDirectoryName(filePath))
        Dim matches As New List(Of DosTextSearchContext)()
        Dim lines As New List(Of Integer)()
        Dim count As Integer = service.SearchFileInteractive(filePath, "SPECINDX.DOC", "test", Nothing,
            Function(name, line, context)
                matches.Add(context)
                lines.Add(line)
                Return matches.Count < 8
            End Function)
        Check(count = 8, "eight reference matches before cancellation")
        Check(lines.SequenceEqual({2, 2, 3, 5, 5, 5, 5, 5}), "reference LF line labels")
        Dim expected As String() = {
            "       EMS-92377    NC-TEST & INSPECT INORGANIC FINISHES" & New String(" "c, 21) & "...",
            "       QPS-135   921-73-CASTING & FORGING C...PROC.",
            "     PPS-2003         PENETRANT INSPECTION...ST METHOD"
        }
        For index As Integer = 0 To 2
            Check(matches(index).Text = expected(index), "DOS screenshot context " & (index + 1))
            Console.WriteLine("Line " & lines(index) & ": " & matches(index).Text)
        Next
        Check(matches(0).HighlightPositions.Length = 4, "EMS match retains four flashing characters")
        Check(matches(1).HighlightPositions.Length = 0, "QPS match is entirely overwritten, not flashing invisibly")
        Dim third As DosTextSearchContext = matches(2)
        Dim visibleMatch As String = New String(third.HighlightPositions.Select(Function(i) third.Text(i)).ToArray())
        Check(visibleMatch = "ST", "PPS display retains only flashing ST")
        Dim offPhase As Char() = third.Text.ToCharArray()
        For Each position As Integer In third.HighlightPositions
            offPhase(position) = " "c
        Next
        Check(New String(offPhase) = "     PPS-2003         PENETRANT INSPECTION...   METHOD", "PPS blink-off display")
    End Sub
End Module
