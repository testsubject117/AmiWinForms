Option Strict On
Option Explicit On

Imports System.IO

Public Class InvoiceDraft
    Public Property PONumberSuffix As String = ""
    Public Property InvoiceNumber As Long
    Public Property DateReceived As String = ""
    Public Property DateTested As String = ""
    Public Property InspectorNumber As Integer
    Public Property CertifiedInspector As String = ""
    Public Property PrintFaaStamp As Boolean
    Public Property EngineModel As String = ""
    Public Property EngineSerialNumber As String = ""
    Public Property CustomerDisplayName As String = ""
    Public Property CustomerAddressLine1 As String = ""
    Public Property CustomerAddressLine2 As String = ""
    Public Property CustomerAddressLine3 As String = ""
    Public Property SpecialBodyConfigured As Boolean
    Public ReadOnly Property PacificComponentQuantities As New Dictionary(Of Integer, Integer)()
    Public ReadOnly Property WesternComponentQuantities As New Dictionary(Of Integer, Integer)()
    Public ReadOnly Property BodyLines As New List(Of String)()
    Public ReadOnly Property AcceptanceCriteria As New InvoiceAcceptanceCriteria()
    Public ReadOnly Property Cards As New List(Of InvoiceCardDraft)()

    Public ReadOnly Property Total As Decimal
        Get
            Dim value As Decimal
            For Each card As InvoiceCardDraft In Cards
                value += card.Total
            Next
            Return value
        End Get
    End Property
End Class

Public Class InvoiceCardDraft
    Public Property CardNumber As Integer
    Public Property FilePath As String = ""
    Public Property ShopCard As ShopCardRecord
    Public Property QuantityAccepted As Integer
    Public Property QuantityRejected As Integer
    Public Property InspectionMethod As String = ""
    Public Property ReasonRejected As String = ""
    Public Property WorkState As String = ""
    Public ReadOnly Property Procedures As New List(Of InvoiceProcedureDraft)()

    Public ReadOnly Property Total As Decimal
        Get
            Dim value As Decimal
            For Each procedure As InvoiceProcedureDraft In Procedures
                value += procedure.Amount
            Next
            Return value
        End Get
    End Property
End Class

Public NotInheritable Class InvoiceShopCardReader
    Private Sub New()
    End Sub

    Public Shared Function Read(cardNumber As Integer) As InvoiceCardDraft
        Dim matches As List(Of String) = FindCardFiles(cardNumber)
        If matches.Count = 0 Then Return Nothing

        Dim filePath As String = matches.
            OrderByDescending(Function(path) File.GetLastWriteTime(path)).
            First()
        Dim lines() As String = File.ReadAllLines(filePath)
        If lines.Length < 10 Then Throw New InvalidDataException("Shopcard file is incomplete.")

        Dim record As New ShopCardRecord() With {
            .CardNumber = cardNumber.ToString(),
            .CustomerName = LegacyText(lines(0)),
            .PartNumberAndName = LegacyText(lines(1)),
            .PONumber = LegacyText(lines(2)),
            .HeatTreat = LegacyText(lines(3)),
            .Material = LegacyText(lines(4)),
            .NumberOfPans = LegacyText(lines(5)),
            .NumberOfBoxes = LegacyText(lines(6)),
            .Weight = LegacyText(lines(7)),
            .QuantityAccepted = LegacyText(lines(8)),
            .QuantityReceived = LegacyText(lines(9)),
            .EntryDate = File.GetLastWriteTime(filePath).ToString("MM-dd-yyyy")
        }

        If lines.Length > 12 Then record.JobRouteNumber = LegacyText(lines(12))

        Dim index As Integer = 13
        While index + 2 < lines.Length
            Dim section As Integer
            Dim field As Integer
            If Not Integer.TryParse(lines(index).Trim(), section) OrElse
               Not Integer.TryParse(lines(index + 1).Trim(), field) Then
                Exit While
            End If

            Dim value As String = LegacyText(lines(index + 2))
            If section = -1 Then
                record.SerialNumbers &= value
            ElseIf section >= 1 AndAlso section <= 8 AndAlso field >= 1 AndAlso field <= 19 Then
                record.SetSection(section, field, value)
            End If
            index += 3
        End While

        Return New InvoiceCardDraft() With {
            .CardNumber = cardNumber,
            .FilePath = filePath,
            .ShopCard = record,
            .InspectionMethod = DetectInspectionMethod(record),
            .WorkState = DetectWorkState(record)
        }
    End Function

    Private Shared Function FindCardFiles(cardNumber As Integer) As List(Of String)
        Dim results As New List(Of String)()
        Dim shopCardRoot As String = Path.Combine(LegacyDataPaths.BaseDataDir, "SHOPCARD")
        If Not Directory.Exists(shopCardRoot) Then Return results

        Dim fileName As String = cardNumber.ToString() & ".CRD"
        For Each folder As String In Directory.GetDirectories(shopCardRoot)
            Dim candidate As String = Path.Combine(folder, fileName)
            If File.Exists(candidate) Then results.Add(candidate)
        Next

        Dim rootCandidate As String = Path.Combine(shopCardRoot, fileName)
        If File.Exists(rootCandidate) Then results.Add(rootCandidate)
        Return results
    End Function

    Private Shared Function LegacyText(value As String) As String
        If value Is Nothing Then Return ""
        Return value.Trim().Trim(""""c)
    End Function

    Private Shared Function DetectInspectionMethod(record As ShopCardRecord) As String
        If record.GetSection(4, 1) <> "" Then Return "M"
        If record.GetSection(5, 1) <> "" Then Return "P"
        Return ""
    End Function

    Private Shared Function DetectWorkState(record As ShopCardRecord) As String
        If record.GetSection(7, 6) <> "" Then Return "In Process"
        If record.GetSection(7, 7) <> "" Then Return "In Service"
        If record.GetSection(7, 8) <> "" Then Return "Final"
        Return ""
    End Function
End Class
