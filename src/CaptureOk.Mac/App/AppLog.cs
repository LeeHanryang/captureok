namespace CaptureOk.Mac;

/// <summary>
/// 문제를 알려 줄 때 보낼 수 있는 간단한 기록. ~/Library/Logs/CaptureOK/captureok.log (1MB가 넘으면 새로 시작).
/// 화면 내용·파일 내용은 남기지 않는다.
/// </summary>
internal static class AppLog
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", "CaptureOK", "captureok.log");

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes) File.Delete(FilePath);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 기록을 못 남겨도 앱은 계속 돈다.
        }
    }
}
