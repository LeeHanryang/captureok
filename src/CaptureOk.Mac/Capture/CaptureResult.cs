using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Capture;

/// <summary>캡처 한 장: 잘라 낸 BGRA 픽셀, 찍은 화면의 배율·번호, 그 화면 안의 영역(픽셀).</summary>
public sealed record CaptureResult(byte[] Bgra, int Width, int Height, double Scale, uint DisplayId, PixelRect Rect);
