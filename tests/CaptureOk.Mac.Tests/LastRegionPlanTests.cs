using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class LastRegionPlanTests
{
    private static readonly DisplayInfo Main = new(1, new RectD(0, 0, 1440, 900), 2, true);
    private static readonly DisplayInfo Side = new(2, new RectD(1440, 0, 1920, 1080), 1, false);

    [Fact(DisplayName = "no-remembered-region-gives-null")]
    public void NoRegion() => Assert.Null(LastRegionPlan.Resolve([Main, Side], 2, null));

    [Fact(DisplayName = "same-display-when-present")]
    public void SameDisplay()
    {
        var plan = LastRegionPlan.Resolve([Main, Side], 2, new PixelRect(10, 20, 300, 200));
        Assert.Equal((Side, new PixelRect(10, 20, 300, 200)), plan);
    }

    [Fact(DisplayName = "missing-display-falls-back-to-main-and-clamps")]
    public void MissingDisplay()
    {
        var plan = LastRegionPlan.Resolve([Main], 2, new PixelRect(2800, 1700, 300, 200));
        Assert.Equal((Main, new PixelRect(2800, 1700, 80, 100)), plan);
    }

    [Fact(DisplayName = "region-outside-display-gives-null")]
    public void Outside() => Assert.Null(LastRegionPlan.Resolve([Side], 2, new PixelRect(5000, 5000, 10, 10)));
}
