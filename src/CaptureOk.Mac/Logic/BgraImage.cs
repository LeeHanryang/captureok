using CaptureOk.Core.Geometry;

namespace CaptureOk.Mac.Logic;

/// <summary>BGRA(4바이트/픽셀, 행 사이 여백 없음) 이미지 바이트 처리.</summary>
public static class BgraImage
{
    /// <summary>행 끝에 여백이 있는 버퍼(예: CVPixelBuffer)에서 여백 없는 배열로 복사한다.</summary>
    public static byte[] FromRows(ReadOnlySpan<byte> data, int width, int height, int bytesPerRow)
    {
        var rowBytes = width * 4;
        if (bytesPerRow < rowBytes) throw new ArgumentException("행 길이가 너비보다 짧습니다.", nameof(bytesPerRow));
        var result = new byte[rowBytes * height];
        for (var y = 0; y < height; y++)
            data.Slice(y * bytesPerRow, rowBytes).CopyTo(result.AsSpan(y * rowBytes, rowBytes));
        return result;
    }

    /// <summary>영역을 잘라 낸다. 영역은 이미지 안으로 자르고, 잘린 뒤 비면 ArgumentException.</summary>
    public static byte[] Crop(byte[] src, int srcWidth, int srcHeight, PixelRect rect)
    {
        var r = rect.Intersect(new PixelRect(0, 0, srcWidth, srcHeight));
        if (r.IsEmpty) throw new ArgumentException("자를 영역이 이미지 밖입니다.", nameof(rect));
        var rowBytes = r.Width * 4;
        var result = new byte[rowBytes * r.Height];
        for (var y = 0; y < r.Height; y++)
            Buffer.BlockCopy(src, ((r.Y + y) * srcWidth + r.X) * 4, result, y * rowBytes, rowBytes);
        return result;
    }
}
