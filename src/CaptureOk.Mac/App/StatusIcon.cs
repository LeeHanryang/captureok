using AppKit;
using CoreGraphics;

namespace CaptureOk.Mac;

/// <summary>메뉴 막대 아이콘: 네 모서리 꺾쇠(뷰파인더)와 가운데 점. 흑백 템플릿이라 밝게·어둡게 메뉴 막대에 맞게 칠해진다.</summary>
internal static class StatusIcon
{
    public static NSImage Create()
    {
        var image = NSImage.ImageWithSize(new CGSize(18, 18), false, rect =>
        {
            const double a = 2.75, b = 15.25, len = 4.5;
            var path = new NSBezierPath { LineWidth = 1.5f, LineCapStyle = NSLineCapStyle.Round, LineJoinStyle = NSLineJoinStyle.Round };
            void Corner(double x, double y, double dx, double dy)
            {
                path.MoveTo(new CGPoint(x, y + dy * len));
                path.LineTo(new CGPoint(x, y));
                path.LineTo(new CGPoint(x + dx * len, y));
            }
            Corner(a, a, 1, 1);
            Corner(b, a, -1, 1);
            Corner(a, b, 1, -1);
            Corner(b, b, -1, -1);
            NSColor.Black.SetStroke();
            path.Stroke();
            NSColor.Black.SetFill();
            NSBezierPath.FromOvalInRect(new CGRect(7.5, 7.5, 3, 3)).Fill();
            return true;
        });
        image.Template = true;
        return image;
    }
}
