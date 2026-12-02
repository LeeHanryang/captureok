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
        // 효과 결과는 원본 크기를 넘지 않으므로 원본의 3배까지 담으면 그릴 때마다 다시 계산하는 일이 없다.
        Effects = new EffectCache(Bgra, Width, Height, Math.Max(EffectCache.DefaultMaxBytes, (long)Width * Height * 4 * 3));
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
