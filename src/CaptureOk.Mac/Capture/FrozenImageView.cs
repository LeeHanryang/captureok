using AppKit;
using CoreGraphics;

namespace CaptureOk.Mac.Capture;

/// <summary>멈춘 화면 이미지를 레이어 내용으로 깐다 (마우스가 움직일 때 큰 이미지를 다시 그리지 않게).</summary>
internal sealed class FrozenImageView : NSView
{
    private readonly CGImage _image;
    private readonly double _scale;

    public FrozenImageView(CGRect frame, CGImage image, double scale) : base(frame)
    {
        _image = image;
        _scale = scale;
        WantsLayer = true;
        AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable;
    }

    public override bool WantsUpdateLayer => true;

    public override void UpdateLayer()
    {
        if (Layer is not { } layer) return;
        layer.Contents = _image;
        layer.ContentsScale = (System.Runtime.InteropServices.NFloat)_scale; // 이미지 1픽셀 = 화면 물리 픽셀 1개
    }
}
