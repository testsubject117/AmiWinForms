Option Strict On
Option Explicit On

Imports System.Globalization
Imports System.IO
Imports Microsoft.VisualBasic.FileIO

Public NotInheritable Class InvoiceCustomerAddress
    Public Property Street As String = ""
    Public Property CityStateZip As String = ""
    Public Property Phone As String = ""
End Class

Public NotInheritable Class InvoiceCustomerAddressReader
    Private Sub New()
    End Sub

    Public Shared Function Find(dataDirectory As String, customerName As String) As InvoiceCustomerAddress
        If String.IsNullOrWhiteSpace(dataDirectory) OrElse String.IsNullOrWhiteSpace(customerName) Then Return Nothing

        Dim normalizedName As String = customerName.Trim()
        Dim key As Char = Char.ToUpperInvariant(normalizedName(0))
        Dim filePath As String = Path.Combine(dataDirectory, "phone", key & ".LST")
        If Not File.Exists(filePath) Then Return Nothing

        For Each rawLine As String In File.ReadLines(filePath)
            Dim fields() As String = ParseFields(rawLine)
            If fields Is Nothing OrElse fields.Length < 8 Then Continue For
            If Not String.Equals(fields(0).Trim(), normalizedName, StringComparison.OrdinalIgnoreCase) Then Continue For

            Dim zip As String = Digits(fields(4)).PadLeft(5, "0"c)
            Dim areaCode As String = Digits(fields(5))
            Dim phoneNumber As String = Digits(fields(6)).PadLeft(7, "0"c)
            Return New InvoiceCustomerAddress With {
                .Street = fields(1).Trim(),
                .CityStateZip = fields(2).Trim() & " , " & fields(3).Trim() & zip,
                .Phone = If(areaCode = "" AndAlso phoneNumber = "0000000", "",
                    "(" & areaCode.PadLeft(3, "0"c) & ")" & phoneNumber.Substring(0, 3) & "-" & phoneNumber.Substring(3))
            }
        Next
        Return Nothing
    End Function

    Private Shared Function ParseFields(line As String) As String()
        Try
            Using parser As New TextFieldParser(New StringReader(If(line, "").TrimEnd(ChrW(26))))
                parser.SetDelimiters(",")
                parser.HasFieldsEnclosedInQuotes = True
                parser.TrimWhiteSpace = False
                Return parser.ReadFields()
            End Using
        Catch ex As MalformedLineException
            Return Nothing
        End Try
    End Function

    Private Shared Function Digits(value As String) As String
        Return New String(If(value, "").Where(AddressOf Char.IsDigit).ToArray())
    End Function
End Class
