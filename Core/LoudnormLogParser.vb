Option Strict On
Option Explicit On
Imports System
Imports System.Globalization
Imports System.Text.RegularExpressions

Namespace Core
    ''' <summary>
    ''' ffmpeg loudnorm の print_format=json 出力 (標準エラーに流れる) から
    ''' input_i / input_tp / input_lra を取り出すパーサ。
    ''' JSONブロックが複数ある場合は最後のものを採用する。
    ''' </summary>
    Public Module LoudnormLogParser
        Private ReadOnly RxI As New Regex("""input_i""\s*:\s*""(?<v>[^""]+)""", RegexOptions.Compiled)
        Private ReadOnly RxTp As New Regex("""input_tp""\s*:\s*""(?<v>[^""]+)""", RegexOptions.Compiled)
        Private ReadOnly RxLra As New Regex("""input_lra""\s*:\s*""(?<v>[^""]+)""", RegexOptions.Compiled)

        Public Function Parse(logText As String, result As LoudnessResult) As Boolean
            If result Is Nothing Then Return False
            If String.IsNullOrEmpty(logText) Then Return False
            Dim iVal As Double? = LastValue(RxI, logText)
            Dim tpVal As Double? = LastValue(RxTp, logText)
            Dim lraVal As Double? = LastValue(RxLra, logText)
            If Not iVal.HasValue Then Return False
            result.IntegratedLufs = iVal
            result.TruePeakDbtp = tpVal
            result.LoudnessRangeLu = lraVal
            Return True
        End Function

        Private Function LastValue(rx As Regex, text As String) As Double?
            Dim matches As MatchCollection = rx.Matches(text)
            If matches.Count = 0 Then Return Nothing
            Dim raw As String = matches(matches.Count - 1).Groups("v").Value.Trim()
            If String.Equals(raw, "-inf", StringComparison.OrdinalIgnoreCase) Then Return Nothing
            If String.Equals(raw, "inf", StringComparison.OrdinalIgnoreCase) Then Return Nothing
            Dim v As Double
            If Double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, v) Then Return v
            Return Nothing
        End Function
    End Module
End Namespace
