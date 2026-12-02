using AppKit;
using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;
using Foundation;

namespace CaptureOk.Mac.Capture;

/// <summary>지금 연결된 화면들 (메인 스레드에서 부른다).</summary>
internal static class DisplayList
{
    private static readonly NSString ScreenNumberKey = new("NSScreenNumber");

    public static IReadOnlyList<DisplayInfo> Current()
    {
        var screens = NSScreen.Screens;
        if (screens.Length == 0) return [];
        var mainHeight = MainHeight();
        var list = new List<DisplayInfo>(screens.Length);
        for (var i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            var f = s.Frame;
            // 0번 화면이 메뉴 막대가 있는 주 화면이다.
            list.Add(new DisplayInfo(IdOf(s), DisplayGeometry.AppKitFrameToCg(new RectD(f.X, f.Y, f.Width, f.Height), mainHeight), s.BackingScaleFactor, i == 0));
        }
        return list;
    }

    public static double MainHeight()
    {
        var screens = NSScreen.Screens;
        return screens.Length == 0 ? 0 : screens[0].Frame.Height;
    }

    public static uint IdOf(NSScreen screen) => (screen.DeviceDescription.ObjectForKey(ScreenNumberKey) as NSNumber)?.UInt32Value ?? 0;

    public static NSScreen? ScreenOf(uint displayId) => NSScreen.Screens.FirstOrDefault(s => IdOf(s) == displayId);

    /// <summary>지금 마우스 위치 (전역 CG 포인트).</summary>
    public static PointD MouseCg()
    {
        var p = NSEvent.CurrentMouseLocation;
        return DisplayGeometry.AppKitPointToCg(new PointD(p.X, p.Y), MainHeight());
    }
}
