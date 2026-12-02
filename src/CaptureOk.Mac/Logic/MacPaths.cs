namespace CaptureOk.Mac.Logic;

/// <summary>맥판 설정·상태 파일 위치. 이 폴더(Logic)의 파일은 macOS API를 쓰지 않는다 — Windows에서도 테스트한다.</summary>
public static class MacPaths
{
    public static string Folder(string home) => Path.Combine(home, "Library", "Application Support", "CaptureOK");

    /// <summary>Core 설정(<c>CaptureSettings</c>) 파일.</summary>
    public static string SettingsFile(string home) => Path.Combine(Folder(home), "settings.json");

    /// <summary>맥에서만 쓰는 값(마지막 영역을 찍은 화면 등).</summary>
    public static string StateFile(string home) => Path.Combine(Folder(home), "mac-state.json");
}
