using AppKit;
using CaptureOk.Core.Geometry;
using CaptureOk.Core.Settings;
using CaptureOk.Mac.Logic;
using CaptureOk.Mac.Native;

namespace CaptureOk.Mac.Capture;

/// <summary>캡처 방식별 흐름: 먼저 화면을 찍어 멈춘 다음, 필요하면 오버레이에서 고른다.</summary>
internal sealed class CaptureCoordinator(Action<CaptureResult> captured, Func<bool> editorVisible)
{
    private static readonly TimeSpan MenuFadeDelay = TimeSpan.FromMilliseconds(250);
    private bool _busy;

    /// <param name="fromMenu">메뉴 막대에서 골랐으면 메뉴가 사라질 때까지 잠깐 기다린다 (메뉴가 찍히지 않게).</param>
    public async void Start(CaptureMode mode, bool fromMenu = false)
    {
        if (_busy) return; // 고르는 중에 단축키를 또 누르면 무시
        if (NSApplication.SharedApplication.ModalWindow is not null) return; // 저장 창·알림이 떠 있는 동안은 무시
        _busy = true;
        var previous = NSWorkspace.SharedWorkspace.FrontmostApplication;
        CaptureResult? result = null;
        try
        {
            AppLog.Write($"{mode} 캡처 시작");
            if (fromMenu) await Task.Delay(MenuFadeDelay);
            result = await RunAsync(mode);
            if (result is not null)
            {
                AppLog.Write($"{mode} 캡처 {result.Width}×{result.Height} (배율 {result.Scale})");
                captured(result);
            }
        }
        catch (CaptureFailedException ex)
        {
            AppLog.Write($"{mode} 캡처 실패: {ex.Message}");
            Alerts.Warning("캡처하지 못했습니다", ex.Message);
        }
        catch (Exception ex)
        {
            AppLog.Write($"{mode} 캡처 실패: {ex}");
            Alerts.Warning("캡처하지 못했습니다", ex.Message);
        }
        finally
        {
            _busy = false;
            // 취소했으면 원래 앞에 있던 앱으로 초점을 돌려준다.
            if (result is null && !editorVisible() && previous is not null && previous.ProcessIdentifier != Environment.ProcessId)
                previous.Activate(NSApplicationActivationOptions.ActivateAllWindows);
        }
    }

    private static async Task<CaptureResult?> RunAsync(CaptureMode mode)
    {
        var displays = DisplayList.Current();
        if (displays.Count == 0) return null;
        var settings = SettingsAccess.Load();

        switch (mode)
        {
            case CaptureMode.FullScreen:
            {
                var display = DisplayGeometry.DisplayAt(displays, DisplayList.MouseCg());
                var shots = await ScreenCapturer.CaptureAsync([display]);
                if (shots is not { Count: > 0 }) return null;
                var shot = shots[0];
                return new CaptureResult(shot.Bgra, shot.Width, shot.Height, display.Scale, display.Id, new PixelRect(0, 0, shot.Width, shot.Height));
            }
            case CaptureMode.LastRegion:
            {
                var plan = LastRegionPlan.Resolve(displays, SettingsAccess.LoadState().LastRegionDisplayId, settings.LastRegion);
                if (plan is not { } p) return await SelectAsync(CaptureMode.Region, displays, settings);
                var shots = await ScreenCapturer.CaptureAsync([p.Display]);
                if (shots is not { Count: > 0 }) return null;
                var shot = shots[0];
                var rect = p.Rect.Intersect(new PixelRect(0, 0, shot.Width, shot.Height));
                if (rect.IsEmpty) return await SelectAsync(CaptureMode.Region, displays, settings);
                return new CaptureResult(BgraImage.Crop(shot.Bgra, shot.Width, shot.Height, rect), rect.Width, rect.Height, p.Display.Scale, p.Display.Id, rect);
            }
            default:
                return await SelectAsync(mode, displays, settings);
        }
    }

    private static async Task<CaptureResult?> SelectAsync(CaptureMode mode, IReadOnlyList<DisplayInfo> displays, CaptureSettings settings)
    {
        // 창 목록은 화면을 찍기 직전에 읽어야 멈춘 화면과 맞는다.
        var windows = mode == CaptureMode.Window ? WindowFilter.Pickable(WindowListNative.Snapshot(), Environment.ProcessId) : new List<WindowEntry>();
        var shots = await ScreenCapturer.CaptureAsync(displays);
        if (shots is not { Count: > 0 }) return null;
        var result = await OverlaySession.RunAsync(mode, settings, shots, windows);
        if (result is not null) Remember(result);
        return result;
    }

    /// <summary>마지막 영역 캡처에 쓰도록 고른 영역과 그 화면을 기억한다.</summary>
    private static void Remember(CaptureResult result)
    {
        SettingsAccess.Update(s => s.LastRegion = result.Rect);
        var state = SettingsAccess.LoadState();
        state.LastRegionDisplayId = result.DisplayId;
        SettingsAccess.SaveState(state);
    }
}
