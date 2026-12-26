Option Strict On
Option Explicit On
Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Text

Namespace Core
    ''' <summary>測定結果の一覧CSV書き出し (UTF-8 BOM付き、日本語Excelで開ける形式)。</summary>
    Public Module ResultCsvExporter
        Public Function BuildCsv(results As IEnumerable(Of LoudnessResult)) As String
            Dim sb As New StringBuilder()
            sb.AppendLine("file_name,integrated_lufs,true_peak_dbtp,loudness_range_lu,target_lufs,target_diff_lu,target_judgement,median_diff_lu,outlier_warning,status,message")
            If results Is Nothing Then Return sb.ToString()
            For Each r In results
                sb.AppendLine(String.Join(",", {
                    Csv(r.FileName),
                    Fmt(r.IntegratedLufs),
                    Fmt(r.TruePeakDbtp),
                    Fmt(r.LoudnessRangeLu),
                    LoudnessStats.DefaultTargetLufs.ToString("0.0", CultureInfo.InvariantCulture),
                    Fmt(r.TargetDiffLu),
                    Csv(r.TargetJudgement),
                    Fmt(r.MedianDiffLu),
                    If(r.IsOutlier, "警告: 中央値から大きく外れています", ""),
                    Csv(r.Status),
                    Csv(r.Message)}))
            Next
            Return sb.ToString()
        End Function

        Public Sub Export(path As String, results As IEnumerable(Of LoudnessResult))
            File.WriteAllText(path, BuildCsv(results), New UTF8Encoding(True))
        End Sub

        Private Function Fmt(v As Double?) As String
            If Not v.HasValue Then Return ""
            Return v.Value.ToString("0.00", CultureInfo.InvariantCulture)
        End Function

        Private Function Csv(s As String) As String
            If s Is Nothing Then Return ""
            If s.Contains(",") OrElse s.Contains("""") OrElse s.Contains(vbCr) OrElse s.Contains(vbLf) Then
                Return """" & s.Replace("""", """""") & """"
            End If
            Return s
        End Function
    End Module
End Namespace
