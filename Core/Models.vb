Option Strict On
Option Explicit On
Imports System

Namespace Core
    ''' <summary>1ファイル分の音量測定結果。測定のみで元ファイルは変更しない。</summary>
    Public Class LoudnessResult
        Public Property FilePath As String = ""
        Public Property FileName As String = ""
        ''' <summary>統合LUFS (input_i)。測定できなければ Nothing。</summary>
        Public Property IntegratedLufs As Double? = Nothing
        ''' <summary>トゥルーピーク dBTP (input_tp)。測定できなければ Nothing。</summary>
        Public Property TruePeakDbtp As Double? = Nothing
        ''' <summary>ラウドネスレンジ LU (input_lra)。任意。</summary>
        Public Property LoudnessRangeLu As Double? = Nothing
        ''' <summary>測定状態: OK / Error / NoAudio など。</summary>
        Public Property Status As String = ""
        Public Property Message As String = ""
        ''' <summary>目標値 (-14 LUFS) との差。未測定なら Nothing。</summary>
        Public Property TargetDiffLu As Double? = Nothing
        ''' <summary>目標値判定の文言 (例: 適正 / 大きい / 小さい)。</summary>
        Public Property TargetJudgement As String = ""
        ''' <summary>シリーズ中央値との差。未測定なら Nothing。</summary>
        Public Property MedianDiffLu As Double? = Nothing
        ''' <summary>中央値から大きく外れた外れ値かどうか。</summary>
        Public Property IsOutlier As Boolean = False
        Public ReadOnly Property HasMeasurement As Boolean
            Get
                Return IntegratedLufs.HasValue
            End Get
        End Property
    End Class
End Namespace
