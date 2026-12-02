using CaptureOk.Mac.Logic;
using CoreFoundation;
using CoreGraphics;
using CoreMedia;
using CoreVideo;
using Foundation;
using ObjCRuntime;
using ScreenCaptureKit;

namespace CaptureOk.Mac.Capture;

/// <summary>권한 말고 다른 이유로 캡처하지 못함 (사용자에게 이유를 알린다).</summary>
public sealed class CaptureFailedException(string message) : Exception(message);

/// <summary>화면 한 장의 물리 픽셀 BGRA (화면 왼쪽 위 원점).</summary>
public sealed record CapturedDisplay(DisplayInfo Info, byte[] Bgra, int Width, int Height);

/// <summary>
/// ScreenCaptureKit으로 화면마다 한 프레임만 받는다 (macOS 12.3+ 모든 버전에서 같은 방식).
/// 크기는 픽셀로 직접 주고(안 주면 레티나에서 절반 해상도) 커서는 넣지 않는다.
/// </summary>
internal static class ScreenCapturer
{
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(2);
    private const long UserDeclinedError = -3801; // SCStreamErrorUserDeclined
    private static readonly DispatchQueue Queue = new("io.github.leehanryang.captureok.frames");

    /// <returns>권한이 없으면 안내를 띄우고 null. 그 밖의 실패는 <see cref="CaptureFailedException"/> (호출자가 알린다).</returns>
    public static async Task<IReadOnlyList<CapturedDisplay>?> CaptureAsync(IReadOnlyList<DisplayInfo> displays)
    {
        if (displays.Count == 0) throw new CaptureFailedException("연결된 화면을 찾지 못했습니다.");
        if (!PermissionGuide.Ensure()) return null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SCShareableContent content;
        try
        {
            content = await GetContentAsync();
        }
        catch (NSErrorException ex) when (ex.Error.Code == UserDeclinedError || !CoreGraphicsPermission())
        {
            AppLog.Write($"화면 목록을 가져오지 못함(권한): {ex.Error.Code} {ex.Error.LocalizedDescription}");
            PermissionGuide.Show();
            return null;
        }
        catch (NSErrorException ex)
        {
            AppLog.Write($"화면 목록을 가져오지 못함: {ex.Error.Code} {ex.Error.LocalizedDescription}");
            throw new CaptureFailedException($"화면 목록을 가져오지 못했습니다. ({ex.Error.LocalizedDescription})");
        }

        try
        {
            var jobs = new List<Task<CapturedDisplay>>();
            foreach (var info in displays)
            {
                var display = content.Displays.FirstOrDefault(d => d.DisplayId == info.Id);
                if (display is null)
                {
                    AppLog.Write($"화면 {info.Id}를 캡처 목록에서 찾지 못함");
                    throw new CaptureFailedException("화면 구성이 바뀐 것 같습니다. 잠시 뒤 다시 캡처해 주세요.");
                }
                jobs.Add(CaptureOneAsync(display, info));
            }
            var shots = await Task.WhenAll(jobs);
            AppLog.Write($"화면 {shots.Length}개 캡처 {clock.ElapsedMilliseconds}ms");
            return shots;
        }
        catch (NSErrorException ex) when (ex.Error.Code == UserDeclinedError)
        {
            AppLog.Write("캡처 거부됨 (권한)");
            PermissionGuide.Show();
            return null;
        }
        catch (NSErrorException ex)
        {
            AppLog.Write($"캡처 시작 실패: {ex.Error.Code} {ex.Error.LocalizedDescription}");
            throw new CaptureFailedException($"화면을 캡처하지 못했습니다. ({ex.Error.LocalizedDescription})");
        }
        finally
        {
            content.Dispose();
        }
    }

    private static bool CoreGraphicsPermission() => CaptureOk.Mac.Native.CoreGraphicsNative.CGPreflightScreenCaptureAccess();

    private static Task<SCShareableContent> GetContentAsync()
    {
        var tcs = new TaskCompletionSource<SCShareableContent>(TaskCreationOptions.RunContinuationsAsynchronously);
        SCShareableContent.GetShareableContent((content, error) =>
        {
            if (error is not null) tcs.TrySetException(new NSErrorException(error));
            else if (content is null) tcs.TrySetException(new CaptureFailedException("화면 목록이 비어 있습니다."));
            else tcs.TrySetResult(content);
        });
        return tcs.Task;
    }

    private static async Task<CapturedDisplay> CaptureOneAsync(SCDisplay display, DisplayInfo info)
    {
        using var filter = new SCContentFilter(display, [], SCContentFilterOption.Exclude);
        using var config = new SCStreamConfiguration
        {
            Width = (nuint)info.PixelWidth,
            Height = (nuint)info.PixelHeight,
            ShowsCursor = false,
            WeakColorSpaceName = CGColorSpaceNames.Srgb, // sRGB로 받아 편집·저장 색이 화면과 맞게
        };
        using var grabber = new FrameGrabber(info);
        using var stream = new SCStream(filter, config, null);
        if (!stream.AddStreamOutput(grabber, SCStreamOutputType.Screen, Queue, out var addError))
        {
            AppLog.Write($"캡처 출력 연결 실패: {addError?.LocalizedDescription}");
            throw new CaptureFailedException("화면 캡처를 시작하지 못했습니다.");
        }

        try
        {
            await RunAsync(done => stream.StartCapture(error => done(error)));
            var first = await Task.WhenAny(grabber.Frame, Task.Delay(FrameTimeout));
            if (first != grabber.Frame)
            {
                AppLog.Write($"화면 {info.Id}: {FrameTimeout.TotalSeconds}초 안에 프레임이 오지 않음");
                throw new CaptureFailedException("화면이 응답하지 않습니다. 잠시 뒤 다시 캡처해 주세요.");
            }
            return await grabber.Frame ?? throw new CaptureFailedException("화면 이미지를 읽지 못했습니다.");
        }
        finally
        {
            try
            {
                await RunAsync(done => stream.StopCapture(error => done(error)));
            }
            catch (NSErrorException ex)
            {
                AppLog.Write($"캡처 멈추기 실패(무시): {ex.Error.LocalizedDescription}");
            }
            stream.RemoveStreamOutput(grabber, SCStreamOutputType.Screen, out _);
        }
    }

    private static Task RunAsync(Action<Action<NSError?>> start)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        start(error =>
        {
            if (error is null) tcs.TrySetResult();
            else tcs.TrySetException(new NSErrorException(error));
        });
        return tcs.Task;
    }

    /// <summary>첫 완성 프레임 하나를 BGRA로 복사하고 나머지는 버린다.</summary>
    private sealed class FrameGrabber(DisplayInfo info) : NSObject, ISCStreamOutput
    {
        private static readonly NSString? StatusKey = LoadStatusKey();
        private const int FrameComplete = 0; // SCFrameStatusComplete

        private readonly TaskCompletionSource<CapturedDisplay?> _frame = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<CapturedDisplay?> Frame => _frame.Task;

        [Export("stream:didOutputSampleBuffer:ofType:")]
        public void DidOutputSampleBuffer(SCStream stream, CMSampleBuffer sampleBuffer, SCStreamOutputType type)
        {
            try
            {
                if (_frame.Task.IsCompleted || type != SCStreamOutputType.Screen || !IsComplete(sampleBuffer)) return;
                using var imageBuffer = sampleBuffer.GetImageBuffer();
                if (imageBuffer is not CVPixelBuffer pixels) return;
                pixels.Lock(CVPixelBufferLock.ReadOnly);
                try
                {
                    var width = (int)pixels.Width;
                    var height = (int)pixels.Height;
                    var bytesPerRow = (int)pixels.BytesPerRow;
                    byte[] bgra;
                    unsafe
                    {
                        bgra = BgraImage.FromRows(new ReadOnlySpan<byte>((void*)pixels.BaseAddress, checked(bytesPerRow * height)), width, height, bytesPerRow);
                    }
                    _frame.TrySetResult(new CapturedDisplay(info, bgra, width, height));
                }
                finally
                {
                    pixels.Unlock(CVPixelBufferLock.ReadOnly);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"프레임 복사 실패: {ex}");
                _frame.TrySetResult(null);
            }
            finally
            {
                sampleBuffer.Dispose(); // 넘겨받은 버퍼를 바로 놓아 큰 화면에서 메모리가 쌓이지 않게
            }
        }

        /// <summary>프레임 상태가 "완성"인지. 상태를 못 읽으면 이미지가 있는 첫 프레임을 쓴다.</summary>
        private static bool IsComplete(CMSampleBuffer sampleBuffer)
        {
            if (StatusKey is null) return true;
            var attachments = sampleBuffer.GetSampleAttachments(false);
            if (attachments is null || attachments.Length == 0) return true;
            return attachments[0]?.Dictionary?.ObjectForKey(StatusKey) is not NSNumber status || status.Int32Value == FrameComplete;
        }

        private static NSString? LoadStatusKey()
        {
            var lib = Dlfcn.dlopen("/System/Library/Frameworks/ScreenCaptureKit.framework/ScreenCaptureKit", 0);
            return lib == IntPtr.Zero ? null : Dlfcn.GetStringConstant(lib, "SCStreamFrameInfoStatus");
        }
    }
}
