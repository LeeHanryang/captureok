using CaptureOk.Mac.Capture;
using CoreGraphics;

namespace CaptureOk.Mac.Editor;

/// <summary>편집 중인 캡처의 원본 픽셀(BGRA), 그 CGImage, 모자이크·블러 결과 캐시.</summary>
internal sealed class EditorImage : IDisposable
{
    public EditorImage(CaptureResult result)
    {
        Bgra = result.Bgra;
        Width = result.Width;
        Height = result.Height;
        Scale = result.Scale;
        Image = ImageUtil.ToCGImage(Bgra, Width, Height);
        Effects = new EffectCache(Bgra, Width, Height);
    }

    public byte[] Bgra { get; }
    public int Width { get; }
    public int Height { get; }

    /// <summary>찍은 화면의 배율 (PNG DPI·클립보드 크기에 쓴다).</summary>
    public double Scale { get; }

    public CGImage Image { get; }
    public EffectCache Effects { get; }

    public void Dispose()
    {
        Effects.Dispose();
        Image.Dispose();
    }
}
