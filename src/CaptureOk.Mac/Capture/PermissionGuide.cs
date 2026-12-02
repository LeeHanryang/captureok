using AppKit;
using CaptureOk.Mac.Logic;
using CaptureOk.Mac.Native;
using Foundation;

namespace CaptureOk.Mac.Capture;

/// <summary>화면 기록 권한 확인과 안내. 권한이 없으면 캡처를 시작하지 않는다 (검은 화면이 조용히 찍히지 않게).</summary>
internal static class PermissionGuide
{
    private static bool _requested;

    /// <returns>권한이 있으면 true. 없으면 안내 창을 띄우고 false.</returns>
    public static bool Ensure()
    {
        if (CoreGraphicsNative.CGPreflightScreenCaptureAccess()) return true;
        if (!_requested)
        {
            // 처음 한 번: 앱을 설정의 목록에 올리고 시스템 확인 창을 띄운다. 시스템 창과 겹치지 않게 우리 안내는 다음 시도부터.
            _requested = true;
            if (CoreGraphicsNative.CGRequestScreenCaptureAccess()) return true;
            AppLog.Write("화면 기록 권한 요청 (시스템 확인 창)");
            return false;
        }
        AppLog.Write("화면 기록 권한 없음");
        Show();
        return false;
    }

    public static void Show()
    {
        var major = OperatingSystem.IsMacOSVersionAtLeast(15) ? 15 : 14;
        AppActivation.Activate();
        using var alert = new NSAlert
        {
            MessageText = PermissionText.Title,
            InformativeText = PermissionText.Message(major),
            AlertStyle = NSAlertStyle.Warning,
        };
        alert.AddButton(PermissionText.OpenSettingsButton);
        alert.AddButton(PermissionText.CloseButton);
        if (alert.RunModal() == Alerts.FirstButton)
        {
            using var url = new NSUrl(PermissionText.SettingsUrl);
            NSWorkspace.SharedWorkspace.OpenUrl(url);
        }
    }
}
