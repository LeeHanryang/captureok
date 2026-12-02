using AppKit;

namespace CaptureOk.Mac;

/// <summary>
/// await 뒤의 코드가 메인 스레드에서 이어지게 한다 (AppKit은 메인 스레드에서만 써야 한다).
/// 런타임이 이미 메인 스레드 문맥을 깔아 두었으면 그대로 쓴다.
/// </summary>
internal sealed class MainThreadContext : SynchronizationContext
{
    public static void InstallIfMissing()
    {
        if (Current is null) SetSynchronizationContext(new MainThreadContext());
    }

    public override void Post(SendOrPostCallback d, object? state) =>
        NSApplication.SharedApplication.BeginInvokeOnMainThread(() => d(state));

    public override void Send(SendOrPostCallback d, object? state) =>
        NSApplication.SharedApplication.InvokeOnMainThread(() => d(state));

    public override SynchronizationContext CreateCopy() => this;
}
