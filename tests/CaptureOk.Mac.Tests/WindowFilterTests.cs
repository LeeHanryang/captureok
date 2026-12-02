using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class WindowFilterTests
{
    private static WindowEntry W(uint id, double x, double y, double w, double h, int pid = 10, int layer = 0, double alpha = 1) =>
        new(id, new RectD(x, y, w, h), pid, layer, alpha);

    [Fact(DisplayName = "pickable-drops-own-menu-bar-invisible-and-tiny")]
    public void Pickable()
    {
        var list = new[]
        {
            W(1, 0, 0, 800, 600),
            W(2, 0, 0, 800, 600, pid: 99),       // 우리 앱
            W(3, 0, 0, 1440, 24, layer: 25),     // 메뉴 막대
            W(4, 0, 0, 800, 600, alpha: 0),      // 투명
            W(5, 0, 0, 3, 3),                    // 너무 작음
            W(6, 100, 100, 300, 200),
        };
        Assert.Equal([1u, 6u], WindowFilter.Pickable(list, ownPid: 99).Select(w => w.Id).ToArray());
    }

    [Fact(DisplayName = "topmost-at-keeps-front-to-back-order")]
    public void Topmost()
    {
        var list = new[] { W(6, 100, 100, 300, 200), W(1, 0, 0, 800, 600) };
        Assert.Equal(6u, WindowFilter.TopmostAt(list, new PointD(150, 150))!.Value.Id);
        Assert.Equal(1u, WindowFilter.TopmostAt(list, new PointD(10, 10))!.Value.Id);
        Assert.Null(WindowFilter.TopmostAt(list, new PointD(900, 900)));
    }
}
