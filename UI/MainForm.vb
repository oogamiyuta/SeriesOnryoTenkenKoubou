Option Strict On
Option Explicit On
Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports SeriesOnryoTenkenKoubou.Core

Namespace UI
    ''' <summary>
    ''' シリーズ音量そろえ点検工房 (無料版) のメイン画面。
    ''' フォルダ内の mp4/mkv を一括測定し、統合LUFS・トゥルーピーク・-14 LUFS目安判定・
    ''' シリーズ中央値との外れ値警告を一覧表示する。測定のみでファイルは書き換えない。
    ''' </summary>
    Public Class MainForm
        Inherits Form

        Private ReadOnly txtFolder As New TextBox()
        Private ReadOnly btnBrowse As New Button()
        Private ReadOnly btnMeasure As New Button()
        Private ReadOnly btnCsv As New Button()
        Private ReadOnly numOutlier As New NumericUpDown()
        Private ReadOnly lstResults As New ListView()
        Private ReadOnly lblStatus As New Label()
        Private ReadOnly lblSummary As New Label()
        Private results As New List(Of LoudnessResult)()
        Private ffmpegPath As String = ""

        Public Sub New()
            Text = "シリーズ音量そろえ点検工房 (無料版)"
            Width = 980
            Height = 620
            StartPosition = FormStartPosition.CenterScreen

            Dim lblFolder As New Label() With {.Text = "対象フォルダ:", .Left = 12, .Top = 15, .Width = 90}
            txtFolder.Left = 105 : txtFolder.Top = 12 : txtFolder.Width = 640
            btnBrowse.Text = "参照..." : btnBrowse.Left = 755 : btnBrowse.Top = 10 : btnBrowse.Width = 90
            AddHandler btnBrowse.Click, AddressOf OnBrowse

            Dim lblOutlier As New Label() With {.Text = "中央値からの外れ値しきい値 (LU):", .Left = 12, .Top = 48, .Width = 210}
            numOutlier.Left = 225 : numOutlier.Top = 45 : numOutlier.Width = 70
            numOutlier.Minimum = 0.5D : numOutlier.Maximum = 20D : numOutlier.DecimalPlaces = 1 : numOutlier.Increment = 0.5D
            numOutlier.Value = CDec(LoudnessStats.DefaultOutlierThresholdLu)

            btnMeasure.Text = "測定開始" : btnMeasure.Left = 320 : btnMeasure.Top = 43 : btnMeasure.Width = 110
            AddHandler btnMeasure.Click, AddressOf OnMeasure
            btnCsv.Text = "CSV書き出し" : btnCsv.Left = 440 : btnCsv.Top = 43 : btnCsv.Width = 110 : btnCsv.Enabled = False
            AddHandler btnCsv.Click, AddressOf OnCsv

            lblSummary.Left = 12 : lblSummary.Top = 78 : lblSummary.Width = 940
            lblSummary.Text = "目標値の目安は -14 LUFS です。測定のみを行い、ファイルの書き換え・ノーマライズは行いません。"

            lstResults.Left = 12 : lstResults.Top = 105 : lstResults.Width = 940 : lstResults.Height = 420
            lstResults.View = View.Details
            lstResults.FullRowSelect = True
            lstResults.GridLines = True
            lstResults.Columns.Add("ファイル名", 250)
            lstResults.Columns.Add("統合LUFS", 90)
            lstResults.Columns.Add("トゥルーピーク (dBTP)", 130)
            lstResults.Columns.Add("目標との差", 90)
            lstResults.Columns.Add("目標判定", 80)
            lstResults.Columns.Add("中央値との差", 100)
            lstResults.Columns.Add("警告", 190)

            lblStatus.Left = 12 : lblStatus.Top = 535 : lblStatus.Width = 940
            lblStatus.Text = "フォルダを選んで「測定開始」を押してください。"

            Controls.AddRange(New Control() {lblFolder, txtFolder, btnBrowse, lblOutlier, numOutlier, btnMeasure, btnCsv, lblSummary, lstResults, lblStatus})

            ffmpegPath = FfmpegRunner.FindTool("ffmpeg.exe", "")
            If ffmpegPath = "" Then
                lblStatus.Text = "ffmpeg が見つかりません。ffmpeg を導入してから再起動してください (例: winget install Gyan.FFmpeg)。"
                btnMeasure.Enabled = False
            Else
                AppLog.Info("ffmpeg: " & ffmpegPath)
            End If
        End Sub

        Private Sub OnBrowse(sender As Object, e As EventArgs)
            Using dlg As New FolderBrowserDialog()
                dlg.Description = "シリーズ動画のフォルダを選んでください (mp4 / mkv が対象です)"
                If dlg.ShowDialog(Me) = DialogResult.OK Then txtFolder.Text = dlg.SelectedPath
            End Using
        End Sub

        Private Async Sub OnMeasure(sender As Object, e As EventArgs)
            Try
                If ffmpegPath = "" Then
                    MessageBox.Show("ffmpeg が見つかりません。ffmpeg を導入してから再起動してください (例: winget install Gyan.FFmpeg)。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    Return
                End If
                Dim folder As String = txtFolder.Text.Trim()
                If folder = "" OrElse Not Directory.Exists(folder) Then
                    MessageBox.Show("対象フォルダを選んでください。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    Return
                End If
                Dim files As List(Of String) = Directory.GetFiles(folder).
                    Where(Function(f) f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) OrElse f.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase)).
                    OrderBy(Function(f) f).ToList()
                If files.Count = 0 Then
                    MessageBox.Show("フォルダ内に mp4 / mkv ファイルがありません。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Return
                End If
                btnMeasure.Enabled = False
                btnCsv.Enabled = False
                results = New List(Of LoudnessResult)()
                Dim threshold As Double = CDbl(numOutlier.Value)
                For Each f In files
                    lblStatus.Text = "測定中: " & Path.GetFileName(f) & " (" & (results.Count + 1).ToString() & " / " & files.Count.ToString() & ")"
                    Dim pathCopy As String = f
                    Dim r As LoudnessResult = Await Task.Run(Function() FfmpegRunner.MeasureFile(ffmpegPath, pathCopy))
                    results.Add(r)
                Next
                LoudnessStats.ApplySeriesComparison(results, LoudnessStats.DefaultTargetLufs, LoudnessStats.DefaultTargetToleranceLu, threshold)
                ShowResults()
                Dim med As Double? = LoudnessStats.SeriesMedian(results)
                Dim outlierCount As Integer = results.Where(Function(r) r.IsOutlier).Count()
                lblSummary.Text = "測定 " & results.Count.ToString() & " 件 / シリーズ中央値 " &
                    If(med.HasValue, med.Value.ToString("0.00") & " LUFS", "(測定なし)") &
                    " / 中央値から大きく外れた警告 " & outlierCount.ToString() & " 件 (しきい値 " & threshold.ToString("0.0") & " LU)"
                lblStatus.Text = "測定が終わりました。元ファイルは変更していません。"
                btnCsv.Enabled = True
            Catch ex As Exception
                AppLog.LogError("測定処理でエラー", ex)
                MessageBox.Show("測定中にエラーが発生しました。" & Environment.NewLine & ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                btnMeasure.Enabled = True
            End Try
        End Sub

        Private Sub ShowResults()
            lstResults.Items.Clear()
            For Each r In results
                Dim item As New ListViewItem(r.FileName)
                item.SubItems.Add(If(r.IntegratedLufs.HasValue, r.IntegratedLufs.Value.ToString("0.00"), "-"))
                item.SubItems.Add(If(r.TruePeakDbtp.HasValue, r.TruePeakDbtp.Value.ToString("0.00"), "-"))
                item.SubItems.Add(If(r.TargetDiffLu.HasValue, r.TargetDiffLu.Value.ToString("+0.00;-0.00"), "-"))
                item.SubItems.Add(r.TargetJudgement)
                item.SubItems.Add(If(r.MedianDiffLu.HasValue, r.MedianDiffLu.Value.ToString("+0.00;-0.00"), "-"))
                If r.Status <> "OK" Then
                    item.SubItems.Add(r.Message)
                ElseIf r.IsOutlier Then
                    item.SubItems.Add("警告: 中央値から大きく外れています")
                Else
                    item.SubItems.Add("")
                End If
                If r.IsOutlier Then item.BackColor = Color.MistyRose
                lstResults.Items.Add(item)
            Next
        End Sub

        Private Sub OnCsv(sender As Object, e As EventArgs)
            Try
                Using dlg As New SaveFileDialog()
                    dlg.Filter = "CSVファイル (*.csv)|*.csv"
                    dlg.FileName = "series-loudness-" & DateTime.Now.ToString("yyyyMMdd-HHmmss") & ".csv"
                    If dlg.ShowDialog(Me) = DialogResult.OK Then
                        ResultCsvExporter.Export(dlg.FileName, results)
                        lblStatus.Text = "CSVを書き出しました: " & dlg.FileName
                    End If
                End Using
            Catch ex As Exception
                AppLog.LogError("CSV書き出しでエラー", ex)
                MessageBox.Show("CSV書き出しでエラーが発生しました。" & Environment.NewLine & ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Sub
    End Class
End Namespace
