using CaptureOk.Core.Selection;

namespace CaptureOk.Mac.Logic;

/// <summary>맥 가상 키 코드(NSEvent.keyCode, 자판 배치와 무관한 물리 키).</summary>
public static class MacKeyCodes
{
    public const ushort Left = 123, Right = 124, Down = 125, Up = 126;
    public const ushort Return = 36, KeypadEnter = 76, Escape = 53;
    public const ushort Delete = 51, ForwardDelete = 117;

    // kVK_ANSI_* (Events.h): 자판 배치·입력기(한글)와 상관없이 키의 자리로 글자를 찾는다.
    private static readonly Dictionary<ushort, char> Letters = new()
    {
        [0x00] = 'A', [0x01] = 'S', [0x02] = 'D', [0x03] = 'F', [0x04] = 'H', [0x05] = 'G', [0x06] = 'Z', [0x07] = 'X',
        [0x08] = 'C', [0x09] = 'V', [0x0B] = 'B', [0x0C] = 'Q', [0x0D] = 'W', [0x0E] = 'E', [0x0F] = 'R', [0x10] = 'Y',
        [0x11] = 'T', [0x1F] = 'O', [0x20] = 'U', [0x22] = 'I', [0x23] = 'P', [0x25] = 'L', [0x26] = 'J', [0x28] = 'K',
        [0x2D] = 'N', [0x2E] = 'M',
    };

    /// <summary>글자 키의 영문 대문자. 한글 입력 중에도 도구 단축키(V·P·R…)가 먹게 한다. 글자 키가 아니면 null.</summary>
    public static char? LetterOf(ushort keyCode) => Letters.TryGetValue(keyCode, out var c) ? c : null;

    public static SelectionKey? ToSelectionKey(ushort keyCode) => keyCode switch
    {
        Left => SelectionKey.Left,
        Right => SelectionKey.Right,
        Down => SelectionKey.Down,
        Up => SelectionKey.Up,
        Return or KeypadEnter => SelectionKey.Enter,
        Escape => SelectionKey.Escape,
        _ => null,
    };
}
