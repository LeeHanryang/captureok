using System.Globalization;
using AppKit;
using CaptureOk.Core.Editing;
using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;
using CoreGraphics;
using Foundation;
using static CaptureOk.Mac.ImageUtil;

namespace CaptureOk.Mac.Editor;

/// <summary>
/// 편집 객체를 원본 이미지 픽셀 좌표(왼쪽 위 원점, y 아래로)에 그린다. 화면(캔버스)과 내보내기가 같이 써서 결과가 어긋나지 않는다.
/// 글자는 현재 NSGraphicsContext(뒤집힌 상태)로 그리므로, 호출자는 같은 CGContext를 감싼 문맥을 현재 문맥으로 둬야 한다.
/// </summary>
internal static class AnnotationDrawing
{
    public static void Draw(CGContext ctx, Annotation annotation, EffectCache? effects)
    {
        switch (annotation)
        {
            case MosaicAnnotation or BlurAnnotation:
                if (effects?.Get(annotation) is { } effect) DrawImageFlipped(ctx, effect.Area, effect.Image);
                break;
            case StrokeAnnotation s: DrawStroke(ctx, s); break;
            case ShapeAnnotation s: DrawShape(ctx, s); break;
            case LineAnnotation l: DrawLine(ctx, l); break;
            case TextAnnotation t: DrawText(t); break;
            case NumberAnnotation n: DrawNumber(ctx, n); break;
        }
    }

    /// <summary>옮기는 중인 객체를 (dx, dy)만큼 옮겨 그린다. 효과는 다시 계산하지 않고 원래 자리의 결과를 옮긴다.</summary>
    public static void DrawMoving(CGContext ctx, Annotation annotation, double dx, double dy, EffectCache? effects)
    {
        if (annotation is MosaicAnnotation or BlurAnnotation)
        {
            if (effects?.GetShifted(annotation, dx, dy) is { } effect) DrawImageFlipped(ctx, effect.Area, effect.Image);
            return;
        }
        Draw(ctx, annotation.Offset(dx, dy), effects);
    }

    public static NSFont TextFont(double size) => NSFont.SystemFontOfSize(N(size))!;

    private static NSFont NumberFont(double size) => NSFont.BoldSystemFontOfSize(N(size))!;

    public static NSAttributedString MakeText(string text, double size, uint argb) =>
        new(text, new NSStringAttributes { Font = TextFont(size), ForegroundColor = Color(argb) });

    /// <summary>텍스트 객체의 크기 (원본 픽셀). 그릴 때와 같은 글꼴로 잰다.</summary>
    public static (double Width, double Height) MeasureText(string text, double fontSize)
    {
        using var s = MakeText(text, fontSize, 0xFF000000);
        var size = s.Size;
        return (Math.Ceiling(size.Width), Math.Ceiling(size.Height));
    }

    private static void SetPen(CGContext ctx, uint argb, double width, bool dashed)
    {
        ctx.SetStrokeColor(CgColor(argb));
        ctx.SetLineWidth(N(width));
        ctx.SetLineJoin(CGLineJoin.Round);
        if (dashed)
        {
            ctx.SetLineCap(CGLineCap.Butt);
            ctx.SetLineDash(0, [N(width * 3), N(width * 2)]); // 대시 = 굵기 × 3, 간격 = 굵기 × 2 (Windows판과 같음)
        }
        else
        {
            ctx.SetLineCap(CGLineCap.Round);
        }
    }

    private static CGPoint P(PointD p) => new(p.X, p.Y);

    private static CGRect R(RectD r) => new(r.X, r.Y, r.Width, r.Height);

    private static void DrawStroke(CGContext ctx, StrokeAnnotation s)
    {
        if (s.Points.Count == 0) return;
        var argb = s.Highlighter ? (s.Style.ColorArgb & 0x00FFFFFF) | ((uint)DrawingOptions.HighlighterAlpha << 24) : s.Style.ColorArgb;
        var w = s.DrawnWidth;
        if (s.Points.Count == 1)
        {
            var p = s.Points[0];
            ctx.SetFillColor(CgColor(argb));
            ctx.FillEllipseInRect(new CGRect(p.X - w / 2, p.Y - w / 2, w, w));
            return;
        }
        ctx.SaveState();
        SetPen(ctx, argb, w, s.Style.Dashed);
        // 한 경로로 그려야 형광펜이 자기 자신과 겹친 곳에서 진해지지 않는다.
        ctx.AddLines(s.Points.Select(P).ToArray());
        ctx.StrokePath();
        ctx.RestoreState();
    }

    private static void DrawShape(CGContext ctx, ShapeAnnotation s)
    {
        var rect = R(s.Rect);
        ctx.SaveState();
        if (s.Filled)
        {
            ctx.SetFillColor(CgColor(s.Style.ColorArgb));
            if (s.Kind == ShapeKind.Rectangle) ctx.FillRect(rect);
            else ctx.FillEllipseInRect(rect);
        }
        else
        {
            SetPen(ctx, s.Style.ColorArgb, s.Style.Width, s.Style.Dashed);
            if (s.Kind == ShapeKind.Rectangle) ctx.AddRect(rect);
            else ctx.AddEllipseInRect(rect);
            ctx.StrokePath();
        }
        ctx.RestoreState();
    }

    private static void DrawLine(CGContext ctx, LineAnnotation l)
    {
        ctx.SaveState();
        SetPen(ctx, l.Style.ColorArgb, l.Style.Width, l.Style.Dashed);
        if (!l.Arrow)
        {
            ctx.StrokeLineSegments([P(l.Start), P(l.End)]);
            ctx.RestoreState();
            return;
        }
        var dx = l.End.X - l.Start.X;
        var dy = l.End.Y - l.Start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0)
        {
            ctx.RestoreState();
            return;
        }
        var (ux, uy) = (dx / length, dy / length);
        var headLength = Math.Min(l.HeadLength, length);
        var baseCenter = new CGPoint(l.End.X - ux * headLength, l.End.Y - uy * headLength);
        // 선은 머리 밑변까지만 그려 둥근 끝이 머리 밖으로 튀어나오지 않게 한다.
        ctx.StrokeLineSegments([P(l.Start), baseCenter]);
        ctx.RestoreState();

        var half = l.HeadWidth / 2;
        ctx.SaveState();
        ctx.SetFillColor(CgColor(l.Style.ColorArgb));
        ctx.AddLines([P(l.End), new CGPoint(baseCenter.X - uy * half, baseCenter.Y + ux * half), new CGPoint(baseCenter.X + uy * half, baseCenter.Y - ux * half)]);
        ctx.ClosePath();
        ctx.FillPath();
        ctx.RestoreState();
    }

    private static void DrawText(TextAnnotation t)
    {
        if (string.IsNullOrEmpty(t.Text)) return;
        using var s = MakeText(t.Text, t.FontSize, t.ColorArgb);
        s.DrawAtPoint(P(t.Position));
    }

    private static void DrawNumber(CGContext ctx, NumberAnnotation n)
    {
        var d = n.Diameter;
        ctx.SetFillColor(CgColor(n.ColorArgb));
        ctx.FillEllipseInRect(new CGRect(n.Center.X - d / 2, n.Center.Y - d / 2, d, d));
        var color = ExportInfo.IsLight(n.ColorArgb) ? NSColor.Black : NSColor.White;
        using var s = new NSAttributedString(n.Number.ToString(CultureInfo.InvariantCulture),
            new NSStringAttributes { Font = NumberFont(d * 0.55), ForegroundColor = color });
        var size = s.Size;
        s.DrawAtPoint(new CGPoint(n.Center.X - size.Width / 2, n.Center.Y - size.Height / 2));
    }
}
