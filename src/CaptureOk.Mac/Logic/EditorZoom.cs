using CaptureOk.Core.Editing;

namespace CaptureOk.Mac.Logic;

/// <summary>
/// 편집 창 확대율. 100%는 원본 1픽셀 = 화면 물리 픽셀 1개 (레티나에서도 찍은 크기 그대로).
/// 그래서 화면 포인트로는 원본 1픽셀 = 확대율 ÷ 화면 배율 포인트.
/// </summary>
public static class EditorZoom
{
    public const double Min = 0.1, Max = 8.0, StepSize = 0.1;

    public static double Step(double zoom, int direction) => Math.Clamp(Math.Round(zoom + StepSize * direction, 1), Min, Max);

    public static double PointsPerPixel(double zoom, double backingScale) => zoom / backingScale;

    /// <summary>캡처 전체가 공간(포인트)에 보이는 확대율. 키우지는 않고(최대 100%), 1% 단위로 내린다.</summary>
    public static double Fit(double contentPixelWidth, double contentPixelHeight, double backingScale, double availableWidth, double availableHeight)
    {
        var fit = ZoomMath.Fit(contentPixelWidth / backingScale, contentPixelHeight / backingScale, availableWidth, availableHeight);
        return Math.Max(Min, Math.Floor(fit * 100 + 1e-9) / 100);
    }
}
