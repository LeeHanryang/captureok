using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Logic;

/// <summary>
/// 맥의 세 좌표계 사이 변환.
/// AppKit(NSScreen·NSWindow·마우스): 주 화면 왼쪽 아래 원점, 위로 갈수록 y 증가, 포인트.
/// CoreGraphics·ScreenCaptureKit: 주 화면 왼쪽 위 원점, 아래로 갈수록 y 증가, 포인트.
/// 화면 픽셀: 그 화면 왼쪽 위 원점, 물리 픽셀 (Core의 RegionSelection·PixelRect에 넘기는 좌표).
/// </summary>
public static class DisplayGeometry
{
    /// <param name="mainHeight">주 화면(메뉴 막대가 있는 화면) 높이, 포인트.</param>
    public static RectD AppKitFrameToCg(RectD appKitFrame, double mainHeight) =>
        appKitFrame with { Y = mainHeight - appKitFrame.Y - appKitFrame.Height };

    public static PointD AppKitPointToCg(PointD p, double mainHeight) => p with { Y = mainHeight - p.Y };

    /// <summary>전역 CG 점 → 그 화면의 픽셀 (내림, 화면 안으로 고정).</summary>
    public static (int X, int Y) CgPointToPixel(DisplayInfo d, PointD cg)
    {
        var x = (int)Math.Floor((cg.X - d.Frame.X) * d.Scale);
        var y = (int)Math.Floor((cg.Y - d.Frame.Y) * d.Scale);
        return (Math.Clamp(x, 0, Math.Max(0, d.PixelWidth - 1)), Math.Clamp(y, 0, Math.Max(0, d.PixelHeight - 1)));
    }

    /// <summary>전역 CG 사각형 → 그 화면의 픽셀 사각형. 바깥쪽으로 반올림하고 화면 범위로 자른다.</summary>
    public static PixelRect CgRectToPixels(DisplayInfo d, RectD cg)
    {
        const double epsilon = 1e-6; // 1.5 × 2 = 3.0000000001 같은 오차로 한 줄이 더 붙지 않게
        var left = (int)Math.Floor((cg.X - d.Frame.X) * d.Scale + epsilon);
        var top = (int)Math.Floor((cg.Y - d.Frame.Y) * d.Scale + epsilon);
        var right = (int)Math.Ceiling((cg.Right - d.Frame.X) * d.Scale - epsilon);
        var bottom = (int)Math.Ceiling((cg.Bottom - d.Frame.Y) * d.Scale - epsilon);
        return new PixelRect(left, top, right - left, bottom - top).Intersect(new PixelRect(0, 0, d.PixelWidth, d.PixelHeight));
    }

    /// <summary>점을 포함하는 화면. 없으면 주 화면, 그것도 없으면 첫 화면.</summary>
    public static DisplayInfo DisplayAt(IReadOnlyList<DisplayInfo> displays, PointD cg)
    {
        foreach (var d in displays)
        {
            if (cg.X >= d.Frame.X && cg.X < d.Frame.Right && cg.Y >= d.Frame.Y && cg.Y < d.Frame.Bottom) return d;
        }
        foreach (var d in displays)
        {
            if (d.IsMain) return d;
        }
        return displays[0];
    }

    /// <summary>화면 하나만 담은 Core 배치 (선택은 한 화면 안에서만 한다).</summary>
    public static ScreenLayout ToLayout(DisplayInfo d) =>
        new([new MonitorInfo(new PixelRect(0, 0, d.PixelWidth, d.PixelHeight), d.Scale, true)]);
}
