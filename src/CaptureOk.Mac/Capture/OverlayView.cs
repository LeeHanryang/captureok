using System.Runtime.InteropServices;
using AppKit;
using CaptureOk.Core.Geometry;
using CoreGraphics;
using Foundation;
using static CaptureOk.Mac.ImageUtil;

namespace CaptureOk.Mac.Capture;

/// <summary>
/// 멈춘 화면 위에 어둡게·선택 테두리·크기·안내선·돋보기·안내를 그리고 입력을 세션으로 넘긴다.
/// 뷰는 왼쪽 위 원점(뒤집힘)이고 포인트 단위다. 픽셀 ↔ 포인트는 캡처 이미지 크기와 뷰 크기의 비율로 바꾼다.
/// </summary>
internal sealed class OverlayView : NSView
{
    private const int MagnifierSource = 15; // 돋보기에 보일 원본 픽셀 수 (가로·세로)
    private const double MagnifierZoom = 8, MagnifierOffset = 20, MagnifierLabel = 18;

    private static readonly NSColor Dim = NSColor.FromSrgb(0, 0, 0, N(0x70 / 255.0));
    private static readonly NSColor LabelBack = Color(0xCC202020);
    private static readonly NSColor Selection = Color(0xFFFF3B30);
    private static readonly NSColor Guide = Color(0x60FFFFFF);

    private readonly OverlaySession _session;
    private readonly OverlaySession.Overlay _overlay;
    private readonly CGImage _image;
    private NSTrackingArea? _tracking;

    public OverlayView(CGRect frame, OverlaySession session, OverlaySession.Overlay overlay, CGImage image) : base(frame)
    {
        _session = session;
        _overlay = overlay;
        _image = image;
        AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable;
    }

    public override bool IsFlipped => true;

    public override bool AcceptsFirstResponder() => true;

    public override bool AcceptsFirstMouse(NSEvent? theEvent) => true;

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();
        if (_tracking is not null) RemoveTrackingArea(_tracking);
        _tracking = new NSTrackingArea(Bounds,
            NSTrackingAreaOptions.MouseMoved | NSTrackingAreaOptions.ActiveAlways | NSTrackingAreaOptions.InVisibleRect | NSTrackingAreaOptions.CursorUpdate,
            this, null);
        AddTrackingArea(_tracking);
    }

    public override void CursorUpdate(NSEvent? theEvent) => NSCursor.CrosshairCursor.Set();

    public override void ResetCursorRects() => AddCursorRect(Bounds, NSCursor.CrosshairCursor);

    // ---- 입력 ----
    // 매개변수는 nullable로 받는다 (바인딩의 nullable 표시와 어긋나도 경고가 나지 않게).

    private CGPoint Local(NSEvent e) => ConvertPointFromView(e.LocationInWindow, null);

    private static bool Shift(NSEvent e) => e.ModifierFlags.HasFlag(NSEventModifierMask.ShiftKeyMask);

    public override void MouseMoved(NSEvent? theEvent)
    {
        if (theEvent is null) return;
        var local = Local(theEvent);
        // 다른 화면 위의 이동이 이 창으로 올 수 있다 — 그 화면의 오버레이가 따로 받는다.
        if (!Bounds.Contains(local)) return;
        NSCursor.CrosshairCursor.Set();
        _session.Guard(() => _session.OnMouseMove(_overlay, local, Shift(theEvent)));
    }

    public override void MouseDragged(NSEvent? theEvent)
    {
        if (theEvent is not null) _session.Guard(() => _session.OnMouseMove(_overlay, Local(theEvent), Shift(theEvent)));
    }

    public override void MouseDown(NSEvent? theEvent)
    {
        if (theEvent is not null) _session.Guard(() => _session.OnMouseDown(_overlay, Local(theEvent), (int)theEvent.ClickCount));
    }

    public override void MouseUp(NSEvent? theEvent)
    {
        if (theEvent is not null) _session.Guard(() => _session.OnMouseUp(_overlay, Local(theEvent), Shift(theEvent)));
    }

    public override void RightMouseDown(NSEvent? theEvent) => _session.Guard(() => _session.OnRightClick(_overlay));

    public override void KeyDown(NSEvent? theEvent)
    {
        if (theEvent is not null)
            _session.Guard(() => _session.OnKey(theEvent.KeyCode, Shift(theEvent), theEvent.ModifierFlags.HasFlag(NSEventModifierMask.AlternateKeyMask)));
    }

    // ---- 그리기 ----

    /// <summary>원본 픽셀 1개의 포인트 크기.</summary>
    private double PointsPerPixel => Bounds.Width / _overlay.Shot.Width;

    private CGRect ToPoints(PixelRect r)
    {
        var s = PointsPerPixel;
        return new CGRect(r.X * s, r.Y * s, r.Width * s, r.Height * s);
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        var ctx = NSGraphicsContext.CurrentContext?.CGContext;
        if (ctx is null) return;
        var s = PointsPerPixel;
        var bounds = Bounds;

        var highlight = _session.HighlightOf(_overlay);
        if (highlight is { IsEmpty: false } h)
        {
            var hole = ToPoints(h);
            ctx.AddRect(bounds);
            ctx.AddRect(hole);
            ctx.SetFillColor(Dim.CGColor);
            ctx.EOFillPath();

            var thickness = (_session.IsHoverHighlight(_overlay) ? 3 : 1) * s; // 물리 픽셀 기준 굵기
            ctx.SetStrokeColor(Selection.CGColor);
            ctx.SetLineWidth(N(thickness));
            ctx.StrokeRect(new CGRect(hole.X + thickness / 2, hole.Y + thickness / 2, Math.Max(0, hole.Width - thickness), Math.Max(0, hole.Height - thickness)));
            if (!_session.IsHoverHighlight(_overlay)) DrawSizeLabel($"{h.Width} × {h.Height}", hole);
        }
        else
        {
            ctx.SetFillColor(Dim.CGColor);
            ctx.FillRect(bounds);
        }

        if (_session.CursorOverlay != _overlay) return;
        var (cx, cy) = _overlay.Selection.Cursor;
        if (_session.ShowGuides(_overlay))
        {
            ctx.SetStrokeColor(Guide.CGColor);
            ctx.SetLineWidth(N(s));
            var gx = (cx + 0.5) * s;
            var gy = (cy + 0.5) * s;
            ctx.StrokeLineSegments([new CGPoint(0, gy), new CGPoint(bounds.Width, gy), new CGPoint(gx, 0), new CGPoint(gx, bounds.Height)]);
        }
        if (_session.Settings.ShowMagnifier) DrawMagnifier(ctx, cx, cy, s);
        if (_session.Settings.ShowCaptureHint && _session.HintOf(_overlay) is { } hint) DrawHint(hint, cy * s);
    }

    private static NSAttributedString Text(string text, double size) =>
        new(text, new NSStringAttributes { Font = NSFont.SystemFontOfSize(N(size)), ForegroundColor = NSColor.White });

    private void DrawSizeLabel(string text, CGRect hole)
    {
        using var label = Text(text, 12);
        var size = label.Size;
        const double pad = 4;
        var w = size.Width + pad * 2;
        var h = size.Height + pad;
        var top = hole.Y - h - 2 >= 0 ? hole.Y - h - 2 : hole.Y + 2;
        var left = Math.Min(hole.X, Bounds.Width - w);
        FillRounded(new CGRect(left, top, w, h), 3, LabelBack);
        label.DrawAtPoint(new CGPoint(left + pad, top + pad / 2));
    }

    private void DrawHint(string text, double cursorY)
    {
        using var label = Text(text, 13);
        var size = label.Size;
        const double padX = 14, padY = 7;
        var w = size.Width + padX * 2;
        var h = size.Height + padY * 2;
        var left = (Bounds.Width - w) / 2;
        var top = 12.0 + 24; // 메뉴 막대 아래
        if (cursorY < top + h + 24) top = Bounds.Height - h - 56;
        FillRounded(new CGRect(left, top, w, h), 6, LabelBack);
        label.DrawAtPoint(new CGPoint(left + padX, top + padY));
    }

    private static void FillRounded(CGRect rect, double radius, NSColor color)
    {
        color.SetFill();
        NSBezierPath.FromRoundedRect(rect, N(radius), N(radius)).Fill();
    }

    /// <summary>커서 주변 15×15픽셀을 8배로 (보간 없이) 보여 주고, 아래에 그 화면 기준 픽셀 좌표를 적는다.</summary>
    private void DrawMagnifier(CGContext ctx, int cx, int cy, double s)
    {
        var width = _overlay.Shot.Width;
        var height = _overlay.Shot.Height;
        if (width < MagnifierSource || height < MagnifierSource) return;
        var half = MagnifierSource / 2;
        var sx = Math.Clamp(cx - half, 0, width - MagnifierSource);
        var sy = Math.Clamp(cy - half, 0, height - MagnifierSource);
        using var crop = _image.WithImageInRect(new CGRect(sx, sy, MagnifierSource, MagnifierSource));
        if (crop is null) return;

        var size = MagnifierSource * MagnifierZoom;
        var px = cx * s;
        var py = cy * s;
        var left = px + MagnifierOffset;
        var top = py + MagnifierOffset;
        if (left + size > Bounds.Width) left = px - MagnifierOffset - size;
        if (top + size + MagnifierLabel > Bounds.Height) top = py - MagnifierOffset - size - MagnifierLabel;

        var box = new CGRect(left, top, size, size);
        ctx.SaveState();
        ctx.InterpolationQuality = CGInterpolationQuality.None;
        DrawImageFlipped(ctx, box, crop);
        ctx.RestoreState();

        ctx.SetStrokeColor(NSColor.White.CGColor);
        ctx.SetLineWidth(1);
        ctx.StrokeRect(box);
        var cell = MagnifierZoom;
        ctx.StrokeRect(new CGRect(left + (cx - sx) * cell, top + (cy - sy) * cell, cell, cell));

        var labelRect = new CGRect(left, top + size, size, MagnifierLabel);
        LabelBack.SetFill();
        NSGraphics.RectFill(labelRect);
        using var label = Text($"{cx}, {cy}", 11);
        var ls = label.Size;
        label.DrawAtPoint(new CGPoint(left + (size - ls.Width) / 2, top + size + (MagnifierLabel - ls.Height) / 2));
    }
}
