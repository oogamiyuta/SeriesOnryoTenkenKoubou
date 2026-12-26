Option Strict On
Option Explicit On
Imports System
Imports System.IO

Namespace Core
    ''' <summary>簡易ファイルログ。失敗しても本体処理は止めない。</summary>
    Public Module AppLog
        Private ReadOnly LogPath As String = Path.Combine(AppContext.BaseDirectory, "SeriesOnryoTenkenKoubou.log")
        Public Sub Info(message As String)
            Write("INFO", message)
        End Sub
        Public Sub Warn(message As String)
            Write("WARN", message)
        End Sub
        Public Sub LogError(message As String, ex As Exception)
            Write("ERROR", message & " : " & If(ex Is Nothing, "", ex.ToString()))
        End Sub
        Private Sub Write(level As String, message As String)
            Try
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") & " [" & level & "] " & message & Environment.NewLine)
            Catch
            End Try
        End Sub
    End Module
End Namespace
