using AppKit;

namespace CaptureOk.Mac;

public static class Program
{
    // 대리자가 가비지 수집되지 않게 붙잡아 둔다.
    private static AppDelegate? _delegate;

    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Write($"처리되지 않은 예외: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Write($"관찰되지 않은 작업 예외: {e.Exception}");
            e.SetObserved();
        };

        NSApplication.Init();
        MainThreadContext.InstallIfMissing();
        var app = NSApplication.SharedApplication;
        _delegate = new AppDelegate();
        app.Delegate = _delegate;
        app.Run();
    }
}
