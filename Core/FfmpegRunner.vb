Option Strict On
Option Explicit On
Imports System
Imports System.Diagnostics
Imports System.Globalization
Imports System.IO

Namespace Core
    ''' <summary>
    ''' ffmpeg の探索と loudnorm 測定。探索順: ユーザー指定パス -> アプリと同じフォルダ -> PATH。
    ''' ffmpeg は同梱しない。入力ファイルは読み取り専用で、出力は null muxer のみ (書き換え・ノーマライズは一切しない)。
    ''' </summary>
    Public Module FfmpegRunner
        Public Function FindTool(exeName As String, Optional userSpecifiedPath As String = "") As String
            Try
                If Not String.IsNullOrWhiteSpace(userSpecifiedPath) Then
                    If File.Exists(userSpecifiedPath) Then Return userSpecifiedPath
                    Dim combined As String = Path.Combine(userSpecifiedPath, exeName)
                    If File.Exists(combined) Then Return combined
                End If
                Dim local As String = Path.Combine(AppContext.BaseDirectory, exeName)
                If File.Exists(local) Then Return local
                Dim pathVar As String = Environment.GetEnvironmentVariable("PATH")
                If Not String.IsNullOrEmpty(pathVar) Then
                    For Each dirPath In pathVar.Split(";"c)
                        Dim d As String = dirPath.Trim().Trim(""""c)
                        If d = "" Then Continue For
                        Try
                            Dim candidate As String = Path.Combine(d, exeName)
                            If File.Exists(candidate) Then Return candidate
                        Catch
                        End Try
                    Next
                End If
            Catch ex As Exception
                AppLog.LogError("ffmpeg探索でエラー", ex)
            End Try
            Return ""
        End Function

        ''' <summary>
        ''' 1ファイルを loudnorm で測定する。例外は投げず、結果の Status/Message に記録する。
        ''' </summary>
        Public Function MeasureFile(ffmpegPath As String, mediaPath As String) As LoudnessResult
            Dim result As New LoudnessResult With {.FilePath = mediaPath, .FileName = Path.GetFileName(mediaPath)}
            Try
                If String.IsNullOrEmpty(ffmpegPath) OrElse Not File.Exists(ffmpegPath) Then
                    result.Status = "Error"
                    result.Message = "ffmpeg が見つかりません。"
                    Return result
                End If
                If Not File.Exists(mediaPath) Then
                    result.Status = "Error"
                    result.Message = "ファイルが見つかりません。"
                    Return result
                End If
                Dim psi As New ProcessStartInfo(ffmpegPath) With {.UseShellExecute = False, .RedirectStandardOutput = True, .RedirectStandardError = True, .CreateNoWindow = True}
                psi.ArgumentList.Add("-hide_banner")
                psi.ArgumentList.Add("-nostats")
                psi.ArgumentList.Add("-i") : psi.ArgumentList.Add(mediaPath)
                psi.ArgumentList.Add("-vn")
                psi.ArgumentList.Add("-af")
                psi.ArgumentList.Add("loudnorm=I=" & LoudnessStats.DefaultTargetLufs.ToString("0", CultureInfo.InvariantCulture) & ":TP=-1.0:LRA=11:print_format=json")
                psi.ArgumentList.Add("-f") : psi.ArgumentList.Add("null")
                psi.ArgumentList.Add("-")
                Dim logText As String
                Using p As Process = Process.Start(psi)
                    Dim errTask = p.StandardError.ReadToEndAsync()
                    Dim outTask = p.StandardOutput.ReadToEndAsync()
                    If Not p.WaitForExit(600000) Then
                        Try : p.Kill() : Catch : End Try
                        result.Status = "Error"
                        result.Message = "ffmpeg の測定がタイムアウトしました。"
                        Return result
                    End If
                    logText = errTask.Result & outTask.Result
                End Using
                If LoudnormLogParser.Parse(logText, result) Then
                    result.Status = "OK"
                    result.Message = ""
                Else
                    result.Status = "NoAudio"
                    result.Message = "音声の測定結果が得られませんでした (音声トラックが無い、または無音の可能性があります)。"
                    AppLog.Warn("loudnorm parse failed: " & mediaPath)
                End If
            Catch ex As Exception
                result.Status = "Error"
                result.Message = ex.Message
                AppLog.LogError("測定でエラー: " & mediaPath, ex)
            End Try
            Return result
        End Function

        ''' <summary>SelfTest 用の汎用プロセス実行 (テスト素材生成)。</summary>
        Public Function RunProcess(exePath As String, args As String()) As Integer
            Dim psi As New ProcessStartInfo(exePath) With {.UseShellExecute = False, .RedirectStandardOutput = True, .RedirectStandardError = True, .CreateNoWindow = True}
            For Each a In args : psi.ArgumentList.Add(a) : Next
            Using p As Process = Process.Start(psi)
                Dim e = p.StandardError.ReadToEndAsync() : Dim o = p.StandardOutput.ReadToEndAsync()
                If Not p.WaitForExit(120000) Then
                    Try : p.Kill() : Catch : End Try
                    Return -1
                End If
                Return p.ExitCode
            End Using
        End Function
    End Module
End Namespace
