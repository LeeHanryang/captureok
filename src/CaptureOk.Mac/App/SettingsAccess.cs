using CaptureOk.Core.Settings;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac;

/// <summary>Core 설정 파일(~/Library/Application Support/CaptureOK/settings.json)과 맥 전용 상태 파일.</summary>
internal static class SettingsAccess
{
    public static string Home { get; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static readonly SettingsStore Store = new(MacPaths.SettingsFile(Home));
    private static readonly MacStateStore StateStore = new(MacPaths.StateFile(Home));

    public static CaptureSettings Load()
    {
        try
        {
            return Store.Load(Home);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write($"설정 읽기 실패: {ex.Message}");
            return CaptureSettings.CreateDefault(Home);
        }
    }

    public static void Update(Action<CaptureSettings> change)
    {
        try
        {
            Store.Update(Home, change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write($"설정 저장 실패: {ex.Message}");
        }
    }

    public static MacState LoadState() => StateStore.Load();

    public static void SaveState(MacState state)
    {
        try
        {
            StateStore.Save(state);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write($"상태 저장 실패: {ex.Message}");
        }
    }
}
