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

    /// <summary>핀치: 반올림하지 않고 곱한다 (작은 변화가 반올림에 지워지지 않게).</summary>
    public static double Scale(double zoom, double magnification) => Math.Clamp(zoom * (1 + magnification), Min, Max);

    public static double PointsPerPixel(double zoom, double backingScale) => zoom / backingScale;

    /// <summary>캡처 전체가 공간(포인트)에 보이는 확대율. 키우지는 않고(최대 100%), 1% 단위로 내린다.</summary>
    public static double Fit(double contentPixelWidth, double contentPixelHeight, double backingScale, double availableWidth, double availableHeight)
    {
        var fit = ZoomMath.Fit(contentPixelWidth / backingScale, contentPixelHeight / backingScale, availableWidth, availableHeight);
        return Math.Max(Min, Math.Floor(fit * 100 + 1e-9) / 100);
    }
}

/// <summary>
/// ⌘+스크롤 확대: 마우스 휠은 한 칸에 한 단계(10%). 트랙패드는 한 번 쓸 때 작은 이동이 수십 번 오므로
/// 일정 거리마다 한 단계로 모으고, 손을 뗀 뒤의 관성 이동은 무시한다.
/// </summary>
public sealed class ScrollZoom
{
    private const double PointsPerStep = 30;
    private double _accumulated;

    /// <returns>바꿀 단계 수 (+ 확대, − 축소).</returns>
    public int Add(double delta, bool precise, bool momentum)
    {
        if (!precise) return Math.Sign(delta);
        if (momentum) return 0;
        _accumulated += delta;
        var steps = (int)(_accumulated / PointsPerStep);
        _accumulated -= steps * PointsPerStep;
        return steps;
    }
}
