using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class BgraImageTests
{
    /// <summary>픽셀 i의 4바이트가 모두 i인 이미지.</summary>
    private static byte[] Numbered(int width, int height)
    {
        var data = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++) data.AsSpan(i * 4, 4).Fill((byte)i);
        return data;
    }

    private static int[] PixelIds(byte[] data) => Enumerable.Range(0, data.Length / 4).Select(i => (int)data[i * 4]).ToArray();

    [Fact(DisplayName = "from-rows-strips-row-padding")]
    public void FromRowsStripsPadding()
    {
        var src = new byte[32];
        for (var i = 0; i < 12; i++)
        {
            src[i] = (byte)(i + 1);
            src[16 + i] = (byte)(i + 13);
        }
        Assert.Equal(Enumerable.Range(1, 24).Select(i => (byte)i).ToArray(), BgraImage.FromRows(src, 3, 2, 16));
    }

    [Fact(DisplayName = "crop-copies-inner-region")]
    public void CropInner() =>
        Assert.Equal([5, 6, 9, 10], PixelIds(BgraImage.Crop(Numbered(4, 3), 4, 3, new PixelRect(1, 1, 2, 2))));

    [Fact(DisplayName = "crop-clamps-to-image")]
    public void CropClamps() =>
        Assert.Equal([11], PixelIds(BgraImage.Crop(Numbered(4, 3), 4, 3, new PixelRect(3, 2, 5, 5))));

    [Fact(DisplayName = "crop-outside-throws")]
    public void CropOutside() =>
        Assert.Throws<ArgumentException>(() => BgraImage.Crop(Numbered(4, 3), 4, 3, new PixelRect(10, 10, 2, 2)));
}
