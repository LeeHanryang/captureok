using CaptureOk.Core.Settings;

namespace CaptureOk.Mac.Logic;

/// <param name="Id">Carbon 단축키 등록 번호 (1부터).</param>
/// <param name="KeyCode">맥 가상 키 코드 (자판 배치와 무관한 물리 키).</param>
/// <param name="Modifiers">Carbon 보조 키 값의 합.</param>
/// <param name="Display">메뉴·안내에 보일 표기.</param>
/// <param name="MenuKey">메뉴 항목 옆 단축키 표시에 쓰는 글자.</param>
public sealed record MacHotkey(uint Id, CaptureMode Mode, uint KeyCode, uint Modifiers, string Display, string MenuKey);

/// <summary>
/// 맥 전역 단축키. 기본값 ⌃⌥ + R·W·F·L은 macOS 기본 캡처(⌘⇧3·4·5)와 겹치지 않고 Windows판(Ctrl+Alt+R 등)과 같은 글자다.
/// </summary>
public static class MacHotkeys
{
    // Carbon(HIToolbox Events.h) 보조 키 값
    public const uint CommandKey = 0x100, ShiftKey = 0x200, OptionKey = 0x800, ControlKey = 0x1000;

    // 맥 가상 키 코드 (kVK_ANSI_*)
    private const uint KeyR = 15, KeyW = 13, KeyF = 3, KeyL = 37;

    public static IReadOnlyList<MacHotkey> Defaults { get; } =
    [
        new(1, CaptureMode.Region, KeyR, ControlKey | OptionKey, "⌃⌥R", "r"),
        new(2, CaptureMode.Window, KeyW, ControlKey | OptionKey, "⌃⌥W", "w"),
        new(3, CaptureMode.FullScreen, KeyF, ControlKey | OptionKey, "⌃⌥F", "f"),
        new(4, CaptureMode.LastRegion, KeyL, ControlKey | OptionKey, "⌃⌥L", "l"),
    ];

    public static CaptureMode? ModeOf(uint id) => Defaults.FirstOrDefault(h => h.Id == id)?.Mode;

    public static MacHotkey For(CaptureMode mode) => Defaults.First(h => h.Mode == mode);
}
