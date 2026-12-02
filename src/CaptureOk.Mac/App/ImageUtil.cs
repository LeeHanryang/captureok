using System.Runtime.InteropServices;
using AppKit;
using CoreGraphics;

namespace CaptureOk.Mac;

/// <summary>BGRA 바이트 ↔ CGImage, 색, 뒤집힌(왼쪽 위 원점) 좌표에서 이미지 그리기.</summary>
internal static class ImageUtil
{
    public static readonly CGColorSpace Srgb = CGColorSpace.CreateSrgb()!;

    /// <summary>BGRA(알파 무시) 바이트로 CGImage를 만든다. 바이트 배열은 이미지가 살아 있는 동안 그대로 둬야 한다.</summary>
    public static CGImage ToCGImage(byte[] bgra, int width, int height)
    {
        using var provider = new CGDataProvider(bgra, 0, bgra.Length);
        return new CGImage(width, height, 8, 32, width * 4, Srgb,
            CGBitmapFlags.ByteOrder32Little | CGBitmapFlags.NoneSkipFirst, provider, null, false, CGColorRenderingIntent.Default);
    }

    /// <summary>
    /// y가 아래로 늘어나는(뒤집힌) 좌표계에서 이미지를 rect에 바로 선 모습으로 그린다.
    /// CGContext.DrawImage는 왼쪽 아래 원점을 가정해서 그대로 그리면 위아래가 뒤집힌다.
    /// </summary>
    public static void DrawImageFlipped(CGContext ctx, CGRect rect, CGImage image)
    {
        ctx.SaveState();
        ctx.TranslateCTM(rect.X, rect.Y + rect.Height);
        ctx.ScaleCTM(1, -1);
        ctx.DrawImage(new CGRect(0, 0, rect.Width, rect.Height), image);
        ctx.RestoreState();
    }

    public static NFloat N(double value) => (NFloat)value;

    public static NSColor Color(uint argb) =>
        NSColor.FromSrgb(N(((argb >> 16) & 0xFF) / 255.0), N(((argb >> 8) & 0xFF) / 255.0), N((argb & 0xFF) / 255.0), N(((argb >> 24) & 0xFF) / 255.0));

    public static CGColor CgColor(uint argb) => Color(argb).CGColor;
}
