namespace CaptureOk.Mac.Logic;

/// <summary>화면 기록 권한 안내 문구. 설정 화면의 항목 이름이 macOS 15부터 바뀌었다.</summary>
public static class PermissionText
{
    public const string Title = "화면 기록 권한이 필요합니다";
    public const string OpenSettingsButton = "시스템 설정 열기";
    public const string CloseButton = "닫기";
    public const string SettingsUrl = "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture";

    public static string PaneName(int macOSMajor) => macOSMajor >= 15 ? "화면 및 시스템 오디오 기록" : "화면 기록";

    public static string Message(int macOSMajor) =>
        "CaptureOK가 화면을 캡처하려면 권한이 필요합니다.\n" +
        $"시스템 설정 > 개인정보 보호 및 보안 > {PaneName(macOSMajor)}에서 CaptureOK를 켜 주세요.\n" +
        // 서명 없는 앱은 새 버전마다 macOS가 다른 앱으로 봐서, 설정에는 켜져 있어도 권한이 없을 수 있다.
        "이미 켜져 있으면 새 버전을 설치해서일 수 있습니다. 목록에서 CaptureOK를 빼고(− 단추) 다시 캡처해 권한을 새로 주세요.\n" +
        "켠 뒤에도 캡처가 안 되면 CaptureOK를 종료했다가 다시 실행하세요.";
}
