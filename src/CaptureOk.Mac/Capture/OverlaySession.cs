using AppKit;
using CaptureOk.Core.Geometry;
using CaptureOk.Core.Selection;
using CaptureOk.Core.Settings;
using CaptureOk.Mac.Logic;
using CaptureOk.Mac.Native;
using CoreGraphics;

namespace CaptureOk.Mac.Capture;

/// <summary>
/// 멈춘 화면 위에서 영역·창을 고르는 한 번의 흐름. 화면마다 오버레이 하나, 선택 상태도 화면마다 하나다.
/// 영역은 처음 누른 화면 안에서만 고른다 (배율이 다른 화면끼리는 픽셀 좌표가 이어지지 않는다).
/// </summary>
internal sealed class OverlaySession
{
    /// <summary>화면 하나의 오버레이와 그 화면의 선택 상태.</summary>
    public sealed class Overlay(CapturedDisplay shot, CGImage image, RegionSelection selection)
    {
        public CapturedDisplay Shot { get; } = shot;
        public CGImage Image { get; } = image;
        public RegionSelection Selection { get; } = selection;
        public uint Id => Shot.Info.Id;
        public OverlayPanel? Window { get; set; }
        public OverlayView? View { get; set; }

        /// <summary>창 캡처: 마우스 아래 창의 영역 (이 화면의 픽셀).</summary>
        public PixelRect? HoveredWindow { get; set; }
    }

    private readonly CaptureMode _mode;
    private readonly IReadOnlyList<WindowEntry> _windows;
    private readonly List<Overlay> _overlays = [];
    private readonly SelectionLock _lock = new();
    private readonly TaskCompletionSource<CaptureResult?> _done = new();
    private PixelRect? _pressedWindow;
    private Overlay? _pressedOn;
    private bool _finished;

    private OverlaySession(CaptureMode mode, CaptureSettings settings, IReadOnlyList<WindowEntry> windows)
    {
        _mode = mode;
        Settings = settings;
        _windows = windows;
    }

    public CaptureSettings Settings { get; }

    /// <summary>마우스가 있는 화면의 오버레이 (안내선·돋보기·안내는 여기만 그린다).</summary>
    public Overlay? CursorOverlay { get; private set; }

    /// <param name="mode">Region 또는 Window.</param>
    public static Task<CaptureResult?> RunAsync(CaptureMode mode, CaptureSettings settings, IReadOnlyList<CapturedDisplay> shots, IReadOnlyList<WindowEntry> windows)
    {
        var session = new OverlaySession(mode, settings, windows);
        session.Start(shots);
        return session._done.Task;
    }

    private void Start(IReadOnlyList<CapturedDisplay> shots)
    {
        foreach (var shot in shots)
        {
            if (DisplayList.ScreenOf(shot.Info.Id) is not { } screen) continue;
            var image = ImageUtil.ToCGImage(shot.Bgra, shot.Width, shot.Height);
            var layout = new ScreenLayout([new MonitorInfo(new PixelRect(0, 0, shot.Width, shot.Height), shot.Info.Scale, true)]);
            var overlay = new Overlay(shot, image, new RegionSelection(layout, confirmOnRelease: Settings.ConfirmOnRelease));
            var frame = screen.Frame;
            var panel = new OverlayPanel(frame);
            var local = new CGRect(0, 0, frame.Width, frame.Height);
            var container = new NSView(local);
            container.AddSubview(new FrozenImageView(local, image, (double)frame.Width == 0 ? 1 : shot.Width / (double)frame.Width));
            var view = new OverlayView(local, this, overlay, image);
            container.AddSubview(view);
            panel.ContentView = container;
            overlay.Window = panel;
            overlay.View = view;
            _overlays.Add(overlay);
        }
        if (_overlays.Count == 0)
        {
            _done.TrySetResult(null);
            return;
        }

        // 시작할 때 커서가 있는 화면에 커서 위치를 알려 둔다 (돋보기·안내선이 바로 보이게).
        var mouse = DisplayList.MouseCg();
        foreach (var o in _overlays)
        {
            var f = o.Shot.Info.Frame;
            if (mouse.X < f.X || mouse.X >= f.Right || mouse.Y < f.Y || mouse.Y >= f.Bottom) continue;
            CursorOverlay = o;
            var (x, y) = ToPixel(o, new CGPoint(mouse.X - f.X, mouse.Y - f.Y));
            o.Selection.MouseMove(x, y, shift: false);
            if (_mode == CaptureMode.Window) o.HoveredWindow = WindowRectAt(o, new CGPoint(mouse.X - f.X, mouse.Y - f.Y));
        }

        NSApplication.SharedApplication.UnhideWithoutActivation(); // 편집 창을 닫으며 숨긴 앱이면 창이 안 보이므로
        foreach (var o in _overlays) o.Window!.OrderFrontRegardless();
        var key = CursorOverlay ?? _overlays[0];
        AppActivation.Activate();
        key.Window!.MakeKeyAndOrderFront(key.Window);
        key.Window.MakeFirstResponder(key.View);
        NSCursor.CrosshairCursor.Set();
    }

    // ---- 그리기에 쓰는 상태 ----

    public bool IsHoverHighlight(Overlay o) => _mode == CaptureMode.Window && o.Selection.Phase == SelectionPhase.Hovering;

    public PixelRect? HighlightOf(Overlay o) => IsHoverHighlight(o) ? (CursorOverlay == o ? o.HoveredWindow : null) : o.Selection.Rect;

    public bool ShowGuides(Overlay o) => Settings.ShowGuides && _mode == CaptureMode.Region && o.Selection.Phase == SelectionPhase.Hovering && _lock.Accepts(o.Id);

    public string? HintOf(Overlay o) => MacCaptureHint.For(_mode, o.Selection.Phase, Settings.ConfirmOnRelease);

    // ---- 입력 ----

    private static (int X, int Y) ToPixel(Overlay o, CGPoint local)
    {
        var f = o.Shot.Info.Frame;
        var x = (int)Math.Floor(local.X * (o.Shot.Width / f.Width));
        var y = (int)Math.Floor(local.Y * (o.Shot.Height / f.Height));
        return (Math.Clamp(x, 0, o.Shot.Width - 1), Math.Clamp(y, 0, o.Shot.Height - 1));
    }

    private PixelRect? WindowRectAt(Overlay o, CGPoint local)
    {
        var f = o.Shot.Info.Frame;
        if (WindowFilter.TopmostAt(_windows, new PointD(f.X + local.X, f.Y + local.Y)) is not { } w) return null;
        var info = o.Shot.Info;
        // 캡처 이미지 크기 기준으로 바꾼다 (화면 정보의 픽셀 크기와 다를 수 있어서).
        var scaled = info with { Scale = o.Shot.Width / f.Width };
        var r = DisplayGeometry.CgRectToPixels(scaled, w.Frame).Intersect(new PixelRect(0, 0, o.Shot.Width, o.Shot.Height));
        return r.IsEmpty ? null : r;
    }

    public void OnMouseMove(Overlay o, CGPoint local, bool shift)
    {
        if (_finished) return;
        var previous = CursorOverlay;
        CursorOverlay = o;
        // 다른 화면이 선택을 잡고 있어도, 아직 고르지 않은 화면이면 커서(돋보기·좌표)는 따라간다.
        if (_lock.Accepts(o.Id) || o.Selection.Phase == SelectionPhase.Hovering)
        {
            var (x, y) = ToPixel(o, local);
            o.Selection.MouseMove(x, y, shift);
            if (_mode == CaptureMode.Window) o.HoveredWindow = WindowRectAt(o, local);
        }
        Redraw(o);
        if (previous is not null && previous != o) Redraw(previous);
    }

    public void OnMouseDown(Overlay o, CGPoint local, int clickCount)
    {
        if (_finished) return;
        CursorOverlay = o;
        if (_mode == CaptureMode.Window)
        {
            o.HoveredWindow = WindowRectAt(o, local);
            _pressedWindow = o.HoveredWindow;
            _pressedOn = o;
            return;
        }
        if (!_lock.Accepts(o.Id) && Owner() is { } other && other.Selection.Phase == SelectionPhase.Selected)
        {
            other.Selection.Key(SelectionKey.RightButton, fast: false, alt: false); // 고른 영역을 풀고
            _lock.Reset();
            Redraw(other);
        }
        if (!_lock.TryBegin(o.Id)) return;
        if (clickCount >= 2)
        {
            o.Selection.DoubleClick();
            Check(o);
            return;
        }
        var (x, y) = ToPixel(o, local);
        o.Selection.MouseDown(x, y);
        Redraw(o);
    }

    public void OnMouseUp(Overlay o, CGPoint local, bool shift)
    {
        if (_finished) return;
        if (_mode == CaptureMode.Window)
        {
            // 누른 창과 같은 창에서 떼야 고른다 (누른 채 다른 창으로 옮기면 취소).
            var now = WindowRectAt(o, local);
            if (_pressedOn == o && now is { } r && r == _pressedWindow)
            {
                o.Selection.Confirm(r);
                Check(o);
            }
            _pressedOn = null;
            return;
        }
        if (!_lock.Accepts(o.Id)) return;
        var (x, y) = ToPixel(o, local);
        o.Selection.MouseUp(x, y, shift);
        if (o.Selection.Phase == SelectionPhase.Hovering) _lock.Reset(); // 클릭만 했으면 다른 화면에서도 다시 고를 수 있게
        Check(o);
    }

    public void OnRightClick(Overlay o)
    {
        if (_finished) return;
        var target = Owner() ?? o;
        target.Selection.Key(SelectionKey.RightButton, fast: false, alt: false);
        if (target.Selection.Phase == SelectionPhase.Hovering) _lock.Reset();
        Check(target);
    }

    public void OnKey(ushort keyCode, bool shift, bool alt)
    {
        if (_finished || MacKeyCodes.ToSelectionKey(keyCode) is not { } key) return;
        if (key == SelectionKey.Escape)
        {
            Finish(null);
            return;
        }
        var target = Owner() ?? CursorOverlay ?? _overlays[0];
        if (_mode == CaptureMode.Window)
        {
            if (key == SelectionKey.Enter && target.HoveredWindow is { } r)
            {
                target.Selection.Confirm(r);
                Check(target);
            }
            return;
        }
        if (target.Selection.Key(key, shift, alt)) WarpCursor(target);
        Check(target);
    }

    /// <summary>선택을 잡고 있는 화면 (없으면 null).</summary>
    private Overlay? Owner() => _overlays.FirstOrDefault(o => o.Selection.Phase != SelectionPhase.Hovering);

    /// <summary>방향키로 옮긴 선택 커서 자리로 실제 마우스 커서를 옮긴다.</summary>
    private static void WarpCursor(Overlay o)
    {
        var f = o.Shot.Info.Frame;
        var (x, y) = o.Selection.Cursor;
        var cg = new CGPoint(f.X + (x + 0.5) * (f.Width / o.Shot.Width), f.Y + (y + 0.5) * (f.Height / o.Shot.Height));
        CoreGraphicsNative.CGWarpMouseCursorPosition(cg);
        CoreGraphicsNative.CGAssociateMouseAndMouseCursorPosition(1);
    }

    private void Check(Overlay o)
    {
        switch (o.Selection.Phase)
        {
            case SelectionPhase.Confirmed when o.Selection.Rect is { IsEmpty: false } rect:
                Finish(Cut(o, rect));
                return;
            case SelectionPhase.Confirmed or SelectionPhase.Cancelled:
                Finish(null);
                return;
        }
        Redraw(o);
    }

    private static CaptureResult Cut(Overlay o, PixelRect rect)
    {
        var shot = o.Shot;
        var r = rect.Intersect(new PixelRect(0, 0, shot.Width, shot.Height));
        return new CaptureResult(BgraImage.Crop(shot.Bgra, shot.Width, shot.Height, r), r.Width, r.Height, shot.Info.Scale, shot.Info.Id, r);
    }

    private static void Redraw(Overlay o)
    {
        if (o.View is { } v) v.NeedsDisplay = true;
    }

    /// <summary>입력 처리 중 예외가 나면 화면을 덮은 채 남지 않게 닫는다.</summary>
    public void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLog.Write($"오버레이 입력 처리 실패: {ex}");
            Finish(null);
        }
    }

    private void Finish(CaptureResult? result)
    {
        if (_finished) return;
        _finished = true;
        foreach (var o in _overlays)
        {
            var window = o.Window;
            var image = o.Image;
            window?.OrderOut(window);
            window?.Close();
            // 지금 그 창의 이벤트를 처리하는 중일 수 있으므로 해제는 다음 차례로 미룬다.
            NSApplication.SharedApplication.BeginInvokeOnMainThread(() =>
            {
                window?.Dispose();
                image.Dispose();
            });
        }
        _overlays.Clear();
        _done.TrySetResult(result);
    }
}
