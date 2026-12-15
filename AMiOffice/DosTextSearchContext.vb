Option Strict On
Option Explicit On

Imports System
Imports System.Collections.Generic
Imports System.Text

Public NotInheritable Class DosTextSearchContext
    Public ReadOnly Property Text As String
    Public ReadOnly Property HighlightPositions As Integer()

    Private Sub New(text As String, highlightPositions As Integer())
        Me.Text = text
        Me.HighlightPositions = highlightPositions
    End Sub

    Public Shared Function Create(source As String, matchOffset As Integer, matchLength As Integer) As DosTextSearchContext
        If source Is Nothing Then Throw New ArgumentNullException(NameOf(source))
        If matchOffset < 0 OrElse matchLength < 1 OrElse matchOffset > source.Length - matchLength Then
            Throw New ArgumentOutOfRangeException(NameOf(matchOffset))
        End If

        ' TS.COM 3.10, CS:1040-10B6: retain up to 50 text bytes on each side.
        Const contextLength As Integer = 50
        Dim first As Integer = matchOffset
        While first > Math.Max(0, matchOffset - contextLength) AndAlso IsContextCharacter(source(first - 1))
            first -= 1
        End While
        Dim last As Integer = matchOffset + matchLength - 1
        Dim matchEnd As Integer = last
        While last < Math.Min(source.Length - 1, matchEnd + contextLength) AndAlso IsContextCharacter(source(last + 1))
            last += 1
        End While

        Dim cells As New List(Of Char)()
        Dim highlights As New List(Of Boolean)()
        Dim row As Integer = 0
        Dim column As Integer = 0
        For Each character As Char In "..."
            WriteCharacter(character, False, cells, highlights, row, column)
        Next
        For index As Integer = first To last
            WriteCharacter(source(index), index >= matchOffset AndAlso index <= matchEnd,
                           cells, highlights, row, column)
        Next
        For Each character As Char In "..."
            WriteCharacter(character, False, cells, highlights, row, column)
        Next

        Dim result As New StringBuilder()
        Dim positions As New List(Of Integer)()
        For start As Integer = 0 To cells.Count - 1 Step 80
            Dim finish As Integer = Math.Min(start + 79, cells.Count - 1)
            While finish >= start AndAlso cells(finish) = " "c
                finish -= 1
            End While
            If start > 0 Then result.Append(ControlChars.Lf)
            For index As Integer = start To finish
                If highlights(index) Then positions.Add(result.Length)
                result.Append(cells(index))
            Next
        Next
        Return New DosTextSearchContext(result.ToString(), positions.ToArray())
    End Function

    Private Shared Function IsContextCharacter(character As Char) As Boolean
        Dim value As Integer = AscW(character)
        ' The standard ASCII text path accepts CR, LF and TAB, but not FF/NUL.
        Return (value >= 32 AndAlso value <= 125) OrElse value = 9 OrElse value = 10 OrElse value = 13
    End Function

    Private Shared Sub WriteCharacter(character As Char, highlighted As Boolean,
                                      cells As List(Of Char), highlights As List(Of Boolean),
                                      ByRef row As Integer, ByRef column As Integer)
        Select Case character
            Case ControlChars.Cr
                ' DOS carriage return overwrites the current row; it does not advance it.
                column = 0
                Return
            Case ControlChars.Lf
                row += 1
                Return
            Case ControlChars.Tab
                Do
                    WriteCharacter(" "c, highlighted, cells, highlights, row, column)
                Loop Until column Mod 8 = 0
                Return
        End Select

        Dim position As Integer = row * 80 + column
        While cells.Count <= position
            cells.Add(" "c)
            highlights.Add(False)
        End While
        cells(position) = character
        highlights(position) = highlighted
        column += 1
        If column = 80 Then
            column = 0
            row += 1
        End If
    End Sub
End Class
