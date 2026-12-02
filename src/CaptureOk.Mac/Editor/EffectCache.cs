using CaptureOk.Core.Editing;
using CaptureOk.Core.Imaging;
using CoreGraphics;

namespace CaptureOk.Mac.Editor;

/// <summary>효과 계산 한 건: 종류, 원본에서의 정수 영역, 세기.</summary>
internal readonly record struct EffectJob(bool Blur, PixelRegion Region, int Strength);

/// <summary>
/// 원본 한 장에 대한 모자이크·블러 결과 캐시. 효과는 원본 픽셀에만 적용하고, (종류, 정수 영역, 세기)가 같으면 다시 계산하지 않는다.
/// 오래된 결과부터 버려 전체 크기를 maxBytes 안으로 유지한다.
/// 드래그 미리보기는 Prepare(메인) → Run(아무 스레드) → Finish(메인)로 나눠 화면을 멈추지 않고 계산한다.
/// </summary>
internal sealed class EffectCache(byte[] pixels, int width, int height, long maxBytes = EffectCache.DefaultMaxBytes) : IDisposable
{
    public const long DefaultMaxBytes = 64L * 1024 * 1024;
    private const int MaxEntries = 256;
    private const int BlurPasses = 3;
    private const double Epsilon = 1e-6;

    private readonly Dictionary<EffectJob, CGImage> _cache = [];
    private readonly LinkedList<EffectJob> _order = new();
    private long _cachedBytes;

    /// <summary>효과 객체가 원본 위에 그릴 이미지와 그 영역(원본 픽셀). 효과가 아니거나 영역이 비면 null.</summary>
    public (CGImage Image, CGRect Area)? Get(Annotation annotation)
    {
        if (Prepare(annotation) is not { } job) return null;
        if (_cache.TryGetValue(job, out var image)) return (image, AreaOf(job));
        return Finish(job, Run(job), remember: true);
    }

    public EffectJob? Prepare(Annotation annotation)
    {
        var (blur, rect, strength) = annotation switch
        {
            MosaicAnnotation m => (false, m.Rect, m.BlockSize),
            BlurAnnotation b => (true, b.Rect, b.Radius),
            _ => (false, default, 0),
        };
        if (strength <= 0) return null;
        // 바깥쪽으로 맞춰서, 소수 좌표로 옮긴 뒤에도 가장자리 한 줄이 원본으로 남지 않게 한다.
        var left = (int)Math.Floor(rect.X + Epsilon);
        var top = (int)Math.Floor(rect.Y + Epsilon);
        var right = (int)Math.Ceiling(rect.Right - Epsilon);
        var bottom = (int)Math.Ceiling(rect.Bottom - Epsilon);
        var region = new PixelRegion(left, top, right - left, bottom - top).ClampTo(width, height);
        return region.Width <= 0 || region.Height <= 0 ? null : new EffectJob(blur, region, strength);
    }

    /// <summary>아무 스레드: 효과를 계산한 영역 픽셀(BGRA). 원본은 읽기만 한다.</summary>
    public byte[] Run(EffectJob job)
    {
        var region = job.Region;
        var margin = job.Blur ? job.Strength * BlurPasses : 0; // 블러는 영역 바깥도 표본으로 써야 가장자리가 자연스럽다
        var sample = new PixelRegion(region.X - margin, region.Y - margin, region.Width + margin * 2, region.Height + margin * 2).ClampTo(width, height);
        var buffer = new byte[sample.Width * sample.Height * 4];
        for (var y = 0; y < sample.Height; y++)
            Buffer.BlockCopy(pixels, ((sample.Y + y) * width + sample.X) * 4, buffer, y * sample.Width * 4, sample.Width * 4);

        var local = new PixelRegion(region.X - sample.X, region.Y - sample.Y, region.Width, region.Height);
        if (job.Blur) PixelOps.Blur(buffer, sample.Width, sample.Height, local, job.Strength);
        else PixelOps.Pixelate(buffer, sample.Width, sample.Height, local, job.Strength);

        var result = new byte[region.Width * region.Height * 4];
        for (var y = 0; y < region.Height; y++)
            Buffer.BlockCopy(buffer, ((local.Y + y) * sample.Width + local.X) * 4, result, y * region.Width * 4, region.Width * 4);
        return result;
    }

    /// <summary>메인: 계산한 픽셀을 그릴 이미지로 만든다. remember면 캐시에 넣는다.</summary>
    public (CGImage Image, CGRect Area) Finish(EffectJob job, byte[] result, bool remember)
    {
        if (remember && _cache.TryGetValue(job, out var cached)) return (cached, AreaOf(job));
        var image = ImageUtil.ToCGImage(result, job.Region.Width, job.Region.Height);
        if (remember) Remember(job, image);
        return (image, AreaOf(job));
    }

    /// <summary>옮기는 중인 효과: 원래 자리의 결과를 (dx, dy)만큼 옮겨 그린다 (놓으면 새 자리에서 계산).</summary>
    public (CGImage Image, CGRect Area)? GetShifted(Annotation annotation, double dx, double dy)
    {
        if (Get(annotation) is not { } effect) return null;
        var a = effect.Area;
        return (effect.Image, new CGRect(a.X + dx, a.Y + dy, a.Width, a.Height));
    }

    private void Remember(EffectJob job, CGImage image)
    {
        _cache[job] = image;
        _order.AddLast(job);
        _cachedBytes += BytesOf(job.Region);
        while (_order.Count > 1 && (_order.Count > MaxEntries || _cachedBytes > maxBytes))
        {
            var oldest = _order.First!.Value;
            _order.RemoveFirst();
            if (_cache.Remove(oldest, out var old)) old.Dispose();
            _cachedBytes -= BytesOf(oldest.Region);
        }
    }

    private static CGRect AreaOf(EffectJob job) => new(job.Region.X, job.Region.Y, job.Region.Width, job.Region.Height);

    private static long BytesOf(PixelRegion r) => (long)r.Width * r.Height * 4;

    public void Dispose()
    {
        foreach (var image in _cache.Values) image.Dispose();
        _cache.Clear();
        _order.Clear();
        _cachedBytes = 0;
    }
}
