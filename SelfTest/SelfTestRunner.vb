Option Strict On
Option Explicit On
Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Text
Imports SeriesOnryoTenkenKoubou.Core

Namespace SelfTest
    Public Module SelfTestRunner
        Public Function Run(outputFolder As String) As Integer
            Dim lines As New List(Of String)()
            Dim failures As Integer = 0
            Dim total As Integer = 0
            Dim check As Action(Of String, Boolean) = Sub(name, ok)
                                                           total += 1
                                                           lines.Add(If(ok, "PASS: ", "FAIL: ") & name)
                                                           If Not ok Then failures += 1
                                                       End Sub
            Try
                Directory.CreateDirectory(outputFolder)

                ' --- Median ---
                check("median odd count [-14,-13,-20] = -14", Math.Abs(LoudnessStats.Median({-14.0, -13.0, -20.0}).Value - (-14.0)) < 0.001)
                check("median even count [-14,-12] = -13", Math.Abs(LoudnessStats.Median({-14.0, -12.0}).Value - (-13.0)) < 0.001)
                check("median single [-10] = -10", Math.Abs(LoudnessStats.Median({-10.0}).Value - (-10.0)) < 0.001)
                check("median empty = Nothing", Not LoudnessStats.Median(New Double() {}).HasValue)

                ' --- Target judgement (-14 LUFS, tolerance 1.0) ---
                check("target -14.0 -> proper", LoudnessStats.JudgeTarget(-14.0, -14.0, 1.0) = "適正")
                check("target -13.2 -> proper (within 1.0)", LoudnessStats.JudgeTarget(-13.2, -14.0, 1.0) = "適正")
                check("target -10.0 -> too loud", LoudnessStats.JudgeTarget(-10.0, -14.0, 1.0) = "大きい")
                check("target -20.0 -> too quiet", LoudnessStats.JudgeTarget(-20.0, -14.0, 1.0) = "小さい")
                check("target Nothing -> unmeasured", LoudnessStats.JudgeTarget(Nothing, -14.0, 1.0) = "未測定")

                ' --- Series comparison / outlier ---
                Dim series As New List(Of LoudnessResult) From {
                    New LoudnessResult With {.FileName = "ep1.mp4", .IntegratedLufs = -14.0, .Status = "OK"},
                    New LoudnessResult With {.FileName = "ep2.mp4", .IntegratedLufs = -13.5, .Status = "OK"},
                    New LoudnessResult With {.FileName = "ep3.mp4", .IntegratedLufs = -14.5, .Status = "OK"},
                    New LoudnessResult With {.FileName = "ep4-quiet.mp4", .IntegratedLufs = -24.0, .Status = "OK"},
                    New LoudnessResult With {.FileName = "ep5-broken.mp4", .IntegratedLufs = Nothing, .Status = "Error"}}
                LoudnessStats.ApplySeriesComparison(series)
                Dim med As Double? = LoudnessStats.SeriesMedian(series)
                check("series median of 4 measured = -14.25", med.HasValue AndAlso Math.Abs(med.Value - (-14.25)) < 0.001)
                check("outlier: ep4-quiet flagged", series(3).IsOutlier)
                check("outlier: ep1 not flagged", Not series(0).IsOutlier)
                check("outlier: ep2 not flagged", Not series(1).IsOutlier)
                check("outlier: unmeasured not flagged", Not series(4).IsOutlier)
                check("median diff ep4 = -9.75", series(3).MedianDiffLu.HasValue AndAlso Math.Abs(series(3).MedianDiffLu.Value - (-9.75)) < 0.001)
                check("target judgement ep4 = too quiet", series(3).TargetJudgement = "小さい")
                check("single measured: no median comparison", SingleMeasuredNoMedian())

                ' --- Loudnorm log parser ---
                Dim synthetic As String = String.Join(Environment.NewLine, {
                    "Input #0, mov,mp4,m4a,3gp,3g2,mj2, from 'ep1.mp4':",
                    "[Parsed_loudnorm_0 @ 000001] ",
                    "{",
                    vbTab & """input_i"" : ""-14.05"",",
                    vbTab & """input_tp"" : ""-1.20"",",
                    vbTab & """input_lra"" : ""5.60"",",
                    vbTab & """output_i"" : ""-14.00""",
                    "}"})
                Dim parsed As New LoudnessResult()
                check("loudnorm parse ok", LoudnormLogParser.Parse(synthetic, parsed))
                check("loudnorm input_i = -14.05", parsed.IntegratedLufs.HasValue AndAlso Math.Abs(parsed.IntegratedLufs.Value - (-14.05)) < 0.001)
                check("loudnorm input_tp = -1.20", parsed.TruePeakDbtp.HasValue AndAlso Math.Abs(parsed.TruePeakDbtp.Value - (-1.2)) < 0.001)
                check("loudnorm input_lra = 5.60", parsed.LoudnessRangeLu.HasValue AndAlso Math.Abs(parsed.LoudnessRangeLu.Value - 5.6) < 0.001)
                check("loudnorm empty log -> False", Not LoudnormLogParser.Parse("", New LoudnessResult()))
                check("loudnorm no-json log -> False", Not LoudnormLogParser.Parse("some other ffmpeg log", New LoudnessResult()))

                ' --- CSV ---
                Dim csv As String = ResultCsvExporter.BuildCsv(series)
                check("CSV header", csv.Contains("file_name,integrated_lufs,true_peak_dbtp"))
                check("CSV has ep4 row with -24.00", csv.Contains("ep4-quiet.mp4") AndAlso csv.Contains("-24.00"))
                check("CSV has outlier warning text", csv.Contains("警告: 中央値から大きく外れています"))
                Dim csvPath As String = Path.Combine(outputFolder, "selftest-results.csv")
                ResultCsvExporter.Export(csvPath, series)
                check("CSV file written lines=6", File.ReadAllLines(csvPath, Encoding.UTF8).Length = 6)

                ' --- Real ffmpeg measurement ---
                Dim ffmpeg As String = FfmpegRunner.FindTool("ffmpeg.exe", "")
                lines.Add("INFO: ffmpeg=" & If(ffmpeg = "", "(not found)", ffmpeg))
                If ffmpeg <> "" Then
                    Dim loudPath As String = Path.Combine(outputFolder, "test-loud.mp4")
                    Dim loud2Path As String = Path.Combine(outputFolder, "test-loud2.mp4")
                    Dim quietPath As String = Path.Combine(outputFolder, "test-quiet.mp4")
                    Dim genLoud As Integer = GenerateTestMp4(ffmpeg, loudPath, "0.50")
                    Dim genLoud2 As Integer = GenerateTestMp4(ffmpeg, loud2Path, "0.45")
                    Dim genQuiet As Integer = GenerateTestMp4(ffmpeg, quietPath, "0.02")
                    check("ffmpeg generated 3 test mp4 (loud/loud2/quiet)", genLoud = 0 AndAlso genLoud2 = 0 AndAlso genQuiet = 0 AndAlso File.Exists(loudPath) AndAlso File.Exists(loud2Path) AndAlso File.Exists(quietPath))
                    Dim rLoud As LoudnessResult = FfmpegRunner.MeasureFile(ffmpeg, loudPath)
                    Dim rLoud2 As LoudnessResult = FfmpegRunner.MeasureFile(ffmpeg, loud2Path)
                    Dim rQuiet As LoudnessResult = FfmpegRunner.MeasureFile(ffmpeg, quietPath)
                    lines.Add("INFO: measured loud  LUFS=" & FmtN(rLoud.IntegratedLufs) & " TP=" & FmtN(rLoud.TruePeakDbtp))
                    lines.Add("INFO: measured loud2 LUFS=" & FmtN(rLoud2.IntegratedLufs) & " TP=" & FmtN(rLoud2.TruePeakDbtp))
                    lines.Add("INFO: measured quiet LUFS=" & FmtN(rQuiet.IntegratedLufs) & " TP=" & FmtN(rQuiet.TruePeakDbtp))
                    check("real ffmpeg: loud measured OK", rLoud.Status = "OK" AndAlso rLoud.IntegratedLufs.HasValue)
                    check("real ffmpeg: quiet measured OK", rQuiet.Status = "OK" AndAlso rQuiet.IntegratedLufs.HasValue)
                    check("real ffmpeg: true peak present", rLoud.TruePeakDbtp.HasValue)
                    Dim lufsDiff As Double = If(rLoud.IntegratedLufs.HasValue AndAlso rQuiet.IntegratedLufs.HasValue, rLoud.IntegratedLufs.Value - rQuiet.IntegratedLufs.Value, 0)
                    lines.Add("INFO: LUFS diff loud-quiet=" & lufsDiff.ToString("0.00", CultureInfo.InvariantCulture))
                    check("real ffmpeg: LUFS diff loud vs quiet >= 10 LU", lufsDiff >= 10.0)
                    Dim realSeries As New List(Of LoudnessResult) From {rLoud, rLoud2, rQuiet}
                    LoudnessStats.ApplySeriesComparison(realSeries)
                    lines.Add("INFO: real series median=" & FmtN(LoudnessStats.SeriesMedian(realSeries)) & " quiet outlier=" & rQuiet.IsOutlier.ToString() & " loud outlier=" & rLoud.IsOutlier.ToString())
                    check("real ffmpeg: quiet flagged as outlier", rQuiet.IsOutlier)
                    check("real ffmpeg: loud not flagged as outlier", Not rLoud.IsOutlier)
                    Dim realCsvPath As String = Path.Combine(outputFolder, "selftest-real-results.csv")
                    ResultCsvExporter.Export(realCsvPath, realSeries)
                    check("real ffmpeg: CSV written", File.Exists(realCsvPath))
                Else
                    lines.Add("SKIP: real ffmpeg test (ffmpeg not found)")
                    check("ffmpeg present on this machine", False)
                End If
            Catch ex As Exception
                lines.Add("FAIL: exception " & ex.ToString())
                failures += 1
            End Try
            lines.Add("INFO: checks=" & total.ToString() & " failures=" & failures.ToString())
            lines.Add(If(failures = 0, "RESULT: ALL PASS", "RESULT: FAILURES=" & failures.ToString()))
            Directory.CreateDirectory(outputFolder)
            File.WriteAllLines(Path.Combine(outputFolder, "selftest-report.txt"), lines, Encoding.UTF8)
            Console.WriteLine(String.Join(Environment.NewLine, lines))
            Return If(failures = 0, 0, 1)
        End Function

        Private Function SingleMeasuredNoMedian() As Boolean
            Dim one As New List(Of LoudnessResult) From {
                New LoudnessResult With {.FileName = "only.mp4", .IntegratedLufs = -30.0, .Status = "OK"}}
            LoudnessStats.ApplySeriesComparison(one)
            Return Not one(0).IsOutlier AndAlso Not one(0).MedianDiffLu.HasValue AndAlso one(0).TargetJudgement = "小さい"
        End Function

        ''' <summary>黒画面+サイン波のテスト mp4 を生成する。volume で音量を変える。</summary>
        Private Function GenerateTestMp4(ffmpeg As String, path As String, volume As String) As Integer
            Dim args As String() = {"-y",
                "-f", "lavfi", "-i", "color=c=black:s=320x240:r=10:d=3",
                "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000:d=3",
                "-af", "volume=" & volume,
                "-shortest", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", path}
            Return FfmpegRunner.RunProcess(ffmpeg, args)
        End Function

        Private Function FmtN(v As Double?) As String
            If Not v.HasValue Then Return "(none)"
            Return v.Value.ToString("0.00", CultureInfo.InvariantCulture)
        End Function
    End Module
End Namespace
