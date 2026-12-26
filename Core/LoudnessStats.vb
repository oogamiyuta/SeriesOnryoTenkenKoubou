Option Strict On
Option Explicit On
Imports System
Imports System.Collections.Generic
Imports System.Linq

Namespace Core
    ''' <summary>
    ''' 中央値・目標値判定・外れ値判定の純粋ロジック (UI・ffmpeg非依存、SelfTest対象)。
    ''' </summary>
    Public Module LoudnessStats
        ''' <summary>無料版の目安目標値 (YouTube等の目安として一般的な -14 LUFS)。</summary>
        Public Const DefaultTargetLufs As Double = -14.0
        ''' <summary>目標値との許容差 (LU)。この範囲内なら「適正」。</summary>
        Public Const DefaultTargetToleranceLu As Double = 1.0
        ''' <summary>中央値からの外れ値しきい値 (LU)。これを超えたら警告。</summary>
        Public Const DefaultOutlierThresholdLu As Double = 3.0

        Public Function Median(values As IEnumerable(Of Double)) As Double?
            If values Is Nothing Then Return Nothing
            Dim list As List(Of Double) = values.OrderBy(Function(v) v).ToList()
            If list.Count = 0 Then Return Nothing
            If list.Count Mod 2 = 1 Then
                Return list(list.Count \ 2)
            Else
                Return (list(list.Count \ 2 - 1) + list(list.Count \ 2)) / 2.0
            End If
        End Function

        ''' <summary>目標値判定。戻り値: 適正 / 大きい / 小さい / 未測定。</summary>
        Public Function JudgeTarget(integratedLufs As Double?, targetLufs As Double, toleranceLu As Double) As String
            If Not integratedLufs.HasValue Then Return "未測定"
            Dim diff As Double = integratedLufs.Value - targetLufs
            If Math.Abs(diff) <= toleranceLu Then Return "適正"
            If diff > 0 Then Return "大きい"
            Return "小さい"
        End Function

        ''' <summary>
        ''' 結果一覧へ目標値判定と中央値比較を適用する (インプレース)。
        ''' 測定できたファイルが2件未満なら中央値比較は行わない。
        ''' </summary>
        Public Sub ApplySeriesComparison(results As IList(Of LoudnessResult),
                                         Optional targetLufs As Double = DefaultTargetLufs,
                                         Optional toleranceLu As Double = DefaultTargetToleranceLu,
                                         Optional outlierThresholdLu As Double = DefaultOutlierThresholdLu)
            If results Is Nothing Then Return
            For Each r In results
                If r.HasMeasurement Then
                    r.TargetDiffLu = r.IntegratedLufs.Value - targetLufs
                    r.TargetJudgement = JudgeTarget(r.IntegratedLufs, targetLufs, toleranceLu)
                Else
                    r.TargetDiffLu = Nothing
                    r.TargetJudgement = "未測定"
                End If
                r.MedianDiffLu = Nothing
                r.IsOutlier = False
            Next
            Dim measured As New List(Of Double)()
            For Each r In results
                If r.HasMeasurement Then measured.Add(r.IntegratedLufs.Value)
            Next
            If measured.Count < 2 Then Return
            Dim med As Double? = Median(measured)
            If Not med.HasValue Then Return
            For Each r In results
                If r.HasMeasurement Then
                    r.MedianDiffLu = r.IntegratedLufs.Value - med.Value
                    r.IsOutlier = Math.Abs(r.MedianDiffLu.Value) > outlierThresholdLu
                End If
            Next
        End Sub

        Public Function SeriesMedian(results As IEnumerable(Of LoudnessResult)) As Double?
            If results Is Nothing Then Return Nothing
            Dim vals As New List(Of Double)()
            For Each r In results
                If r.HasMeasurement Then vals.Add(r.IntegratedLufs.Value)
            Next
            Return Median(vals)
        End Function
    End Module
End Namespace
