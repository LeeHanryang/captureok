using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Logic;

/// <summary>
/// 화면 하나. Frame은 전역 포인트, 주 화면 왼쪽 위 원점(CoreGraphics·ScreenCaptureKit 좌표).
/// 캡처 이미지는 이 화면의 물리 픽셀(PixelWidth × PixelHeight), 화면 왼쪽 위 원점이다.
/// </summary>
public readonly record struct DisplayInfo(uint Id, RectD Frame, double Scale, bool IsMain)
{
    public int PixelWidth => (int)Math.Round(Frame.Width * Scale);
    public int PixelHeight => (int)Math.Round(Frame.Height * Scale);
}
