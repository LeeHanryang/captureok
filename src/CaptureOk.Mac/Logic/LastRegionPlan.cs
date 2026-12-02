using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Logic;

/// <summary>마지막 영역 캡처: 기억한 영역(그 화면의 픽셀)을 어느 화면에서 어디로 찍을지.</summary>
public static class LastRegionPlan
{
    /// <returns>기억한 영역이 없거나 화면 밖이면 null (호출자가 영역 캡처로 넘어간다).</returns>
    public static (DisplayInfo Display, PixelRect Rect)? Resolve(IReadOnlyList<DisplayInfo> displays, uint? displayId, PixelRect? rect)
    {
        if (rect is not { } r || r.IsEmpty || displays.Count == 0) return null;
        var display = displays.Any(d => d.Id == displayId) ? displays.First(d => d.Id == displayId)
            : displays.Any(d => d.IsMain) ? displays.First(d => d.IsMain)
            : displays[0];
        var clamped = r.Intersect(new PixelRect(0, 0, display.PixelWidth, display.PixelHeight));
        return clamped.IsEmpty ? null : (display, clamped);
    }
}
