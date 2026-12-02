using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Logic;

/// <summary>창 하나 (CGWindowList 정보). Frame은 전역 CG 포인트, Layer 0이 보통 창.</summary>
public readonly record struct WindowEntry(uint Id, RectD Frame, int Pid, int Layer, double Alpha);

public static class WindowFilter
{
    private const double MinSize = 20; // 포인트. 이보다 작은 창(보이지 않는 도우미 창 등)은 고르지 않는다

    /// <summary>창 캡처에서 고를 수 있는 창: 보통 창(레이어 0)이고 보이며, 우리 앱 창이 아님. 순서(앞→뒤)는 그대로.</summary>
    public static List<WindowEntry> Pickable(IEnumerable<WindowEntry> frontToBack, int ownPid) =>
        frontToBack.Where(w => w.Layer == 0 && w.Alpha > 0 && w.Pid != ownPid && w.Frame.Width >= MinSize && w.Frame.Height >= MinSize).ToList();

    /// <summary>점을 포함하는 가장 앞 창.</summary>
    public static WindowEntry? TopmostAt(IReadOnlyList<WindowEntry> frontToBack, PointD cg)
    {
        foreach (var w in frontToBack)
        {
            if (cg.X >= w.Frame.X && cg.X < w.Frame.Right && cg.Y >= w.Frame.Y && cg.Y < w.Frame.Bottom) return w;
        }
        return null;
    }
}
