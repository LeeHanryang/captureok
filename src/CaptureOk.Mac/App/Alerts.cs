using AppKit;

namespace CaptureOk.Mac;

internal static class Alerts
{
    public static void Warning(string title, string message)
    {
        AppActivation.Activate();
        using var alert = new NSAlert { MessageText = title, InformativeText = message, AlertStyle = NSAlertStyle.Warning };
        alert.AddButton("확인");
        alert.RunModal();
    }

    /// <returns>첫 번째 버튼을 눌렀으면 true.</returns>
    public static bool Ask(string title, string message, string yes, string no)
    {
        AppActivation.Activate();
        using var alert = new NSAlert { MessageText = title, InformativeText = message, AlertStyle = NSAlertStyle.Warning };
        alert.AddButton(yes);
        alert.AddButton(no);
        return alert.RunModal() == FirstButton;
    }

    /// <summary>NSAlertFirstButtonReturn.</summary>
    public const long FirstButton = 1000;
}
