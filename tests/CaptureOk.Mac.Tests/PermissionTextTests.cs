using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class PermissionTextTests
{
    [Fact(DisplayName = "pane-name-macos-15-mentions-audio")]
    public void Pane15()
    {
        Assert.Equal("화면 및 시스템 오디오 기록", PermissionText.PaneName(15));
        Assert.Contains("화면 및 시스템 오디오 기록", PermissionText.Message(15));
        Assert.Equal("화면 및 시스템 오디오 기록", PermissionText.PaneName(26));
    }

    [Fact(DisplayName = "pane-name-macos-14-and-12")]
    public void PaneOlder()
    {
        Assert.Equal("화면 기록", PermissionText.PaneName(14));
        Assert.Equal("화면 기록", PermissionText.PaneName(12));
    }

    [Fact(DisplayName = "message-exact-text")]
    public void MessageText() =>
        Assert.Equal("CaptureOK가 화면을 캡처하려면 권한이 필요합니다.\n시스템 설정 > 개인정보 보호 및 보안 > 화면 기록에서 CaptureOK를 켜 주세요.\n이미 켜져 있으면 새 버전을 설치해서일 수 있습니다. 목록에서 CaptureOK를 빼고(− 단추) 다시 캡처해 권한을 새로 주세요.\n켠 뒤에도 캡처가 안 되면 CaptureOK를 종료했다가 다시 실행하세요.",
            PermissionText.Message(13));

    [Fact(DisplayName = "fixed-strings")]
    public void Fixed()
    {
        Assert.Equal("화면 기록 권한이 필요합니다", PermissionText.Title);
        Assert.Equal("시스템 설정 열기", PermissionText.OpenSettingsButton);
        Assert.Equal("닫기", PermissionText.CloseButton);
        Assert.Equal("x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture", PermissionText.SettingsUrl);
    }
}
