using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class EditorZoomTests
{
    [Fact(DisplayName = "step-rounds-and-clamps")]
    public void Step()
    {
        Assert.Equal(1.1, EditorZoom.Step(1.0, +1), 6);
        Assert.Equal(0.9, EditorZoom.Step(1.0, -1), 6);
        Assert.Equal(0.1, EditorZoom.Step(0.1, -1), 6);
        Assert.Equal(8.0, EditorZoom.Step(8.0, +1), 6);
        Assert.Equal(0.7, EditorZoom.Step(0.57, +1), 6); // Windows판과 같이 더한 뒤 소수 첫째 자리로 반올림
    }

    [Fact(DisplayName = "hundred-percent-is-one-physical-pixel")]
    public void PointsPerPixel()
    {
        Assert.Equal(0.5, EditorZoom.PointsPerPixel(1.0, 2));
        Assert.Equal(1.0, EditorZoom.PointsPerPixel(1.0, 1));
        Assert.Equal(1.0, EditorZoom.PointsPerPixel(2.0, 2));
    }

    [Fact(DisplayName = "fit-floors-to-percent")]
    public void Fit()
    {
        // 2000px 캡처, 배율 2 화면에서 1000pt = 2000px 공간의 절반 → 50%
        Assert.Equal(0.5, EditorZoom.Fit(2000, 1000, 2, 500, 1000), 6);
        // 작은 캡처는 키우지 않는다
        Assert.Equal(1.0, EditorZoom.Fit(100, 100, 2, 500, 500), 6);
        // 33.3%는 33%로 내린다
        Assert.Equal(0.33, EditorZoom.Fit(3000, 100, 1, 1000, 1000), 6);
    }
}

public class ScrollZoomTests
{
    [Fact(DisplayName = "mouse-wheel-click-is-one-step")]
    public void Wheel()
    {
        var z = new ScrollZoom();
        Assert.Equal(1, z.Add(3, precise: false, momentum: false));
        Assert.Equal(-1, z.Add(-0.5, precise: false, momentum: false));
        Assert.Equal(0, z.Add(0, precise: false, momentum: false));
    }

    [Fact(DisplayName = "trackpad-deltas-accumulate-to-steps")]
    public void Trackpad()
    {
        var z = new ScrollZoom();
        Assert.Equal(0, z.Add(10, precise: true, momentum: false));
        Assert.Equal(0, z.Add(10, precise: true, momentum: false));
        Assert.Equal(1, z.Add(15, precise: true, momentum: false)); // 35 → 한 단계, 5 남음
        Assert.Equal(1, z.Add(25, precise: true, momentum: false));
        Assert.Equal(-2, z.Add(-60, precise: true, momentum: false));
    }

    [Fact(DisplayName = "trackpad-momentum-is-ignored")]
    public void Momentum()
    {
        var z = new ScrollZoom();
        Assert.Equal(0, z.Add(500, precise: true, momentum: true));
        Assert.Equal(0, z.Add(10, precise: true, momentum: false));
    }

    [Fact(DisplayName = "pinch-scales-without-rounding")]
    public void Pinch()
    {
        Assert.Equal(1.01, EditorZoom.Scale(1.0, 0.01), 6);
        Assert.Equal(EditorZoom.Max, EditorZoom.Scale(7.9, 0.5), 6);
        Assert.Equal(EditorZoom.Min, EditorZoom.Scale(0.1, -0.5), 6);
    }
}
