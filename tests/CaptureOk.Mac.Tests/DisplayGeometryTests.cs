using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class DisplayGeometryTests
{
    private static readonly DisplayInfo Retina = new(1, new RectD(0, 0, 1440, 900), 2, true);
    private static readonly DisplayInfo Left = new(2, new RectD(-1920, 0, 1920, 1080), 1, false);

    [Fact(DisplayName = "appkit-frame-above-main-gets-negative-y")]
    public void FrameAboveMain() =>
        Assert.Equal(new RectD(0, -1080, 1920, 1080), DisplayGeometry.AppKitFrameToCg(new RectD(0, 900, 1920, 1080), 900));

    [Fact(DisplayName = "appkit-frame-below-main")]
    public void FrameBelowMain() =>
        Assert.Equal(new RectD(0, 900, 1920, 1080), DisplayGeometry.AppKitFrameToCg(new RectD(0, -1080, 1920, 1080), 900));

    [Fact(DisplayName = "appkit-point-flips-y")]
    public void PointFlips() =>
        Assert.Equal(new PointD(10, 900), DisplayGeometry.AppKitPointToCg(new PointD(10, 0), 900));

    [Fact(DisplayName = "cg-point-to-pixel-retina")]
    public void PointToPixelRetina() =>
        Assert.Equal((20, 41), DisplayGeometry.CgPointToPixel(Retina, new PointD(10.25, 20.5)));

    [Fact(DisplayName = "cg-point-to-pixel-left-display")]
    public void PointToPixelLeft() =>
        Assert.Equal((1919, 5), DisplayGeometry.CgPointToPixel(Left, new PointD(-1, 5)));

    [Fact(DisplayName = "cg-point-clamps-to-last-pixel")]
    public void PointClamps() =>
        Assert.Equal((2879, 1799), DisplayGeometry.CgPointToPixel(Retina, new PointD(1440, 900)));

    [Fact(DisplayName = "cg-rect-rounds-outward")]
    public void RectRoundsOutward() =>
        Assert.Equal(new PixelRect(20, 20, 11, 11), DisplayGeometry.CgRectToPixels(Retina, new RectD(10.3, 10.3, 5, 5)));

    [Fact(DisplayName = "cg-rect-clipped-to-display")]
    public void RectClipped() =>
        Assert.Equal(new PixelRect(0, 0, 90, 90),
            DisplayGeometry.CgRectToPixels(new DisplayInfo(3, new RectD(0, 0, 1920, 1080), 1, true), new RectD(-10, -10, 100, 100)));

    [Fact(DisplayName = "cg-rect-on-left-display-uses-local-origin")]
    public void RectOnLeftDisplay() =>
        Assert.Equal(new PixelRect(1820, 10, 100, 50), DisplayGeometry.CgRectToPixels(Left, new RectD(-100, 10, 100, 50)));

    [Fact(DisplayName = "display-at-finds-containing-display")]
    public void DisplayAtContaining() =>
        Assert.Equal(Left, DisplayGeometry.DisplayAt([Retina, Left], new PointD(-5, 5)));

    [Fact(DisplayName = "display-at-falls-back-to-main")]
    public void DisplayAtFallback() =>
        Assert.Equal(Retina, DisplayGeometry.DisplayAt([Left, Retina], new PointD(5000, 5000)));

    [Fact(DisplayName = "to-layout-uses-pixel-bounds")]
    public void ToLayout()
    {
        var layout = DisplayGeometry.ToLayout(Retina);
        Assert.Equal(new PixelRect(0, 0, 2880, 1800), layout.VirtualBounds);
        Assert.Equal(2, layout.Primary.Scale);
    }

    [Fact(DisplayName = "pixel-size-rounds-fractional-scale")]
    public void PixelSize()
    {
        var d = new DisplayInfo(4, new RectD(0, 0, 1512, 982), 2, true);
        Assert.Equal(3024, d.PixelWidth);
        Assert.Equal(1964, d.PixelHeight);
    }
}
