using AppKit;
using CaptureOk.Core.Settings;
using CaptureOk.Mac.Capture;
using CaptureOk.Mac.Editor;
using CaptureOk.Mac.Logic;
using CaptureOk.Mac.Native;
using Foundation;

namespace CaptureOk.Mac;

/// <summary>메뉴 막대에 상주하는 앱: 아이콘·메뉴, 전역 단축키, 캡처 → 편집 창.</summary>
[Register("AppDelegate")]
public sealed class AppDelegate : NSApplicationDelegate
{
    private NSStatusItem? _statusItem;
    private EditorWindowController? _editor;
    private CaptureCoordinator? _captures;
    private CarbonHotkeys? _hotkeys;

    public override void DidFinishLaunching(NSNotification? notification)
    {
        var version = NSBundle.MainBundle.ObjectForInfoDictionary("CFBundleShortVersionString")?.ToString() ?? "";
        AppLog.Write($"CaptureOK {version} 시작 (macOS {Environment.OSVersion.Version})");
        AppActivation.ShowInDock(false);
        NSApplication.SharedApplication.MainMenu = MainMenu.Build();

        _editor = new EditorWindowController();
        _captures = new CaptureCoordinator(result => _editor.Show(result), () => _editor.IsVisible);
        BuildStatusItem(version);

        _hotkeys = new CarbonHotkeys(OnHotkey);
        var failed = _hotkeys.RegisterAll(MacHotkeys.Defaults);
        if (failed.Count > 0)
        {
            Alerts.Warning("단축키를 등록하지 못했습니다",
                $"{string.Join(", ", failed.Select(h => h.Display))} 단축키를 다른 앱이 쓰고 있을 수 있습니다.\n메뉴 막대의 CaptureOK 아이콘에서 같은 캡처를 할 수 있습니다.");
        }
    }

    public override bool ApplicationShouldTerminateAfterLastWindowClosed(NSApplication? sender) => false;

    /// <summary>Dock 아이콘을 누르거나 Finder에서 다시 열면 편집 창을 보여 준다.</summary>
    public override bool ApplicationShouldHandleReopen(NSApplication? sender, bool hasVisibleWindows)
    {
        _editor?.ShowCurrent();
        return true;
    }

    public override void WillTerminate(NSNotification? notification)
    {
        _hotkeys?.Dispose();
        AppLog.Write("CaptureOK 종료");
    }

    private void OnHotkey(uint id)
    {
        if (MacHotkeys.ModeOf(id) is { } mode) _captures?.Start(mode);
    }

    private void BuildStatusItem(string version)
    {
        _statusItem = NSStatusBar.SystemStatusBar.CreateStatusItem(-1); // NSVariableStatusItemLength
        if (_statusItem.Button is { } button)
        {
            button.Image = StatusIcon.Create();
            button.ToolTip = "CaptureOK";
        }

        var menu = new NSMenu();
        menu.AutoEnablesItems = false;
        menu.AddItem(CaptureItem("영역 캡처", CaptureMode.Region));
        menu.AddItem(CaptureItem("창 캡처", CaptureMode.Window));
        menu.AddItem(CaptureItem("전체 화면 캡처", CaptureMode.FullScreen));
        menu.AddItem(CaptureItem("마지막 영역 캡처", CaptureMode.LastRegion));
        menu.AddItem(NSMenuItem.SeparatorItem);
        menu.AddItem(new NSMenuItem("편집 창 열기", (_, _) => _editor?.ShowCurrent()));
        menu.AddItem(new NSMenuItem("기록 폴더 열기", (_, _) => OpenLogFolder()));
        menu.AddItem(NSMenuItem.SeparatorItem);
        menu.AddItem(new NSMenuItem($"CaptureOK {version}") { Enabled = false });
        menu.AddItem(new NSMenuItem("CaptureOK 종료", (_, _) => NSApplication.SharedApplication.Terminate(NSApplication.SharedApplication)) { KeyEquivalent = "q" });
        _statusItem.Menu = menu;
    }

    private NSMenuItem CaptureItem(string title, CaptureMode mode)
    {
        var hotkey = MacHotkeys.For(mode);
        var item = new NSMenuItem(title, (_, _) => _captures?.Start(mode, fromMenu: true))
        {
            KeyEquivalent = hotkey.MenuKey,
            KeyEquivalentModifierMask = NSEventModifierMask.ControlKeyMask | NSEventModifierMask.AlternateKeyMask,
        };
        return item;
    }

    private static void OpenLogFolder()
    {
        var folder = Path.GetDirectoryName(AppLog.FilePath)!;
        Directory.CreateDirectory(folder);
        NSWorkspace.SharedWorkspace.OpenUrl(NSUrl.FromFilename(folder));
    }
}
