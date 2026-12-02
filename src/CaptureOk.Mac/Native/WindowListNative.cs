using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;
using Foundation;
using ObjCRuntime;

namespace CaptureOk.Mac.Native;

/// <summary>화면에 보이는 창 목록 (앞→뒤). 제목은 읽지 않는다 (위치·크기만 쓴다).</summary>
internal static class WindowListNative
{
    public static List<WindowEntry> Snapshot()
    {
        var result = new List<WindowEntry>();
        var handle = CoreGraphicsNative.CGWindowListCopyWindowInfo(
            CoreGraphicsNative.WindowListOptionOnScreenOnly | CoreGraphicsNative.WindowListExcludeDesktopElements, 0);
        if (handle == IntPtr.Zero) return result;
        using var array = Runtime.GetNSObject<NSArray>(handle, owns: true);
        if (array is null) return result;
        for (nuint i = 0; i < array.Count; i++)
        {
            var info = array.GetItem<NSDictionary>(i);
            if (info?.ObjectForKey(new NSString("kCGWindowBounds")) is not NSDictionary bounds) continue;
            result.Add(new WindowEntry(
                Number(info, "kCGWindowNumber")?.UInt32Value ?? 0,
                new RectD(Double(bounds, "X"), Double(bounds, "Y"), Double(bounds, "Width"), Double(bounds, "Height")),
                Number(info, "kCGWindowOwnerPID")?.Int32Value ?? 0,
                Number(info, "kCGWindowLayer")?.Int32Value ?? 0,
                Number(info, "kCGWindowAlpha")?.DoubleValue ?? 1));
        }
        return result;
    }

    private static NSNumber? Number(NSDictionary d, string key) => d.ObjectForKey(new NSString(key)) as NSNumber;

    private static double Double(NSDictionary d, string key) => Number(d, key)?.DoubleValue ?? 0;
}
