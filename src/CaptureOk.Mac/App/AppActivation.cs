using AppKit;

namespace CaptureOk.Mac;

/// <summary>메뉴 막대 앱이 창·알림을 앞으로 가져올 때 앱을 활성화한다.</summary>
internal static class AppActivation
{
    public static void Activate()
    {
        // macOS 14부터 사용 중단 표시가 붙었지만 12.3~13에서는 이것뿐이고, 14 이상에서도 동작한다.
#pragma warning disable CA1422, CS0618
        NSApplication.SharedApplication.ActivateIgnoringOtherApps(true);
#pragma warning restore CA1422, CS0618
    }

    /// <summary>편집 창이 열려 있는 동안만 Dock·⌘Tab에 보이게 한다.</summary>
    public static void ShowInDock(bool show) =>
        NSApplication.SharedApplication.ActivationPolicy = show ? NSApplicationActivationPolicy.Regular : NSApplicationActivationPolicy.Accessory;
}
