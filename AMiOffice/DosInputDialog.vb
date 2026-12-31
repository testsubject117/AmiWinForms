Imports System
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' DOS-style single-line text prompt (black background, white text), used where DOS used INPUT.
''' </summary>
Public Class DosInputDialog
    Inherits Form

    Private ReadOnly _txt As TextBox

    Public ReadOnly Property Value As String
        Get
            Return _txt.Text.Trim()
        End Get
    End Property

    Public Shared Function Prompt(owner As IWin32Window, message As String, title As String, ByRef value As String) As Boolean
        Using dlg As New DosInputDialog(message, title)
            If dlg.ShowDialog(owner) = DialogResult.OK Then
                value = dlg.Value
                Return True
            End If
        End Using
        Return False
    End Function

    Private Sub New(message As String, title As String)
        Me.Text = title
        Me.Size = New Size(640, 220)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.BackColor = Color.Black
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False

        Dim lbl As New Label() With {
            .Text = message,
            .Location = New Point(20, 20),
            .Size = New Size(590, 70),
            .Font = New Font("Consolas", 10.0F, FontStyle.Bold),
            .ForeColor = Color.White,
            .BackColor = Color.Black
        }
        Me.Controls.Add(lbl)

        _txt = New TextBox() With {
            .Location = New Point(20, 100),
            .Size = New Size(590, 28),
            .Font = New Font("Consolas", 11.0F, FontStyle.Regular),
            .BackColor = Color.White,
            .ForeColor = Color.Black
        }
        Me.Controls.Add(_txt)

        Dim hint As New Label() With {
            .Text = "[ENTER] = OK    [ESC] = Cancel",
            .Location = New Point(20, 140),
            .Size = New Size(590, 24),
            .Font = New Font("Consolas", 9.0F, FontStyle.Regular),
            .ForeColor = Color.Yellow,
            .BackColor = Color.Black
        }
        Me.Controls.Add(hint)

        Me.KeyPreview = True
        AddHandler Me.KeyDown, Sub(sender, e)
                                   If e.KeyCode = Keys.Enter Then
                                       e.Handled = True
                                       e.SuppressKeyPress = True
                                       Me.DialogResult = DialogResult.OK
                                       Me.Close()
                                   ElseIf e.KeyCode = Keys.Escape Then
                                       e.Handled = True
                                       Me.DialogResult = DialogResult.Cancel
                                       Me.Close()
                                   End If
                               End Sub
        AddHandler Me.Shown, Sub() _txt.Focus()
    End Sub
End Class
