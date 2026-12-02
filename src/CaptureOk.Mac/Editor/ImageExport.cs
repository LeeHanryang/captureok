using AppKit;
using CaptureOk.Core.Editing;
using CaptureOk.Mac.Logic;
using CoreGraphics;
using Foundation;
using ImageIO;

namespace CaptureOk.Mac.Editor;

/// <summary>문서(원본 + 그린 객체 + 자르기)를 한 장으로 합치고 PNG·TIFF·클립보드로 내보낸다.</summary>
internal static class ImageExport
{
    /// <summary>원본 픽셀 1:1로 합친 이미지 (자른 영역의 왼쪽 위가 (0,0)).</summary>
    public static CGImage Flatten(CaptureDocument doc, EditorImage image)
    {
        var view = doc.ViewRect;
        int width = Math.Max(1, doc.ViewWidth), height = Math.Max(1, doc.ViewHeight);
        using var ctx = new CGBitmapContext(IntPtr.Zero, width, height, 8, width * 4, ImageUtil.Srgb,
            CGBitmapFlags.ByteOrder32Little | CGBitmapFlags.PremultipliedFirst);
        // 왼쪽 위 원점(y 아래로)으로 바꾸고, 자른 영역만큼 옮긴다. 객체 좌표는 원본 기준 그대로.
        ctx.TranslateCTM(0, height);
        ctx.ScaleCTM(1, -1);
        ctx.TranslateCTM(ImageUtil.N(-view.X), ImageUtil.N(-view.Y));
        ctx.InterpolationQuality = CGInterpolationQuality.None;
        ImageUtil.DrawImageFlipped(ctx, new CGRect(0, 0, image.Width, image.Height), image.Image);

        var ns = NSGraphicsContext.FromCGContext(ctx, true);
        NSGraphicsContext.GlobalSaveGraphicsState();
        NSGraphicsContext.CurrentContext = ns;
        try
        {
            foreach (var annotation in doc.Annotations) AnnotationDrawing.Draw(ctx, annotation, image.Effects);
        }
        finally
        {
            NSGraphicsContext.GlobalRestoreGraphicsState();
        }
        return ctx.ToImage() ?? throw new InvalidOperationException("이미지를 합치지 못했습니다.");
    }

    /// <summary>PNG. DPI는 72 × 찍은 화면 배율 (맥 미리보기에서 찍은 크기로 열리게).</summary>
    public static NSData ToPng(CGImage image, double scale)
    {
        var data = new NSMutableData();
        using (var dest = CGImageDestination.Create(data, "public.png", 1) ?? throw new InvalidOperationException("PNG를 만들지 못했습니다."))
        {
            using var props = new NSMutableDictionary();
            var dpi = NSNumber.FromDouble(ExportInfo.PngDpi(scale));
            props.SetValueForKey(dpi, ImageIO.CGImageProperties.DPIWidth);
            props.SetValueForKey(dpi, ImageIO.CGImageProperties.DPIHeight);
            dest.AddImage(image, props);
            if (!dest.Close()) throw new InvalidOperationException("PNG를 만들지 못했습니다.");
        }
        return data;
    }

    public static NSData? ToTiff(CGImage image, double scale)
    {
        using var rep = new NSBitmapImageRep(image);
        rep.Size = new CGSize(image.Width / scale, image.Height / scale); // 레티나에서 찍은 것도 붙여 넣으면 찍은 크기로
        return rep.TiffRepresentation;
    }

    /// <summary>클립보드에 PNG와 TIFF를 같이 넣는다 (맥 앱마다 읽는 형식이 달라서).</summary>
    public static bool CopyToClipboard(CGImage image, double scale)
    {
        using var png = ToPng(image, scale);
        using var tiff = ToTiff(image, scale);
        var pasteboard = NSPasteboard.GeneralPasteboard;
        pasteboard.ClearContents();
        var ok = pasteboard.SetDataForType(png, "public.png");
        if (tiff is not null) ok &= pasteboard.SetDataForType(tiff, "public.tiff");
        return ok;
    }
}
