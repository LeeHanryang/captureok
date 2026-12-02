using CaptureOk.Core.Selection;
using CaptureOk.Core.Settings;

namespace CaptureOk.Mac.Logic;

/// <summary>영역·창을 고르는 화면의 조작 안내 (맥판에 있는 조작만).</summary>
public static class MacCaptureHint
{
    private const string Cancel = "Esc: 취소";

    public static string? For(CaptureMode mode, SelectionPhase phase, bool confirmOnRelease) => (mode, phase) switch
    {
        (CaptureMode.Window, _) => $"클릭: 창 고르기  ·  {Cancel}",
        (_, SelectionPhase.Hovering) => $"드래그: 범위 지정  ·  방향키: 1px 이동 (Shift: 10px)  ·  {Cancel}",
        (_, SelectionPhase.Dragging) => $"{(confirmOnRelease ? "놓으면 캡처" : "놓으면 범위 확정")}  ·  {Cancel}",
        (_, SelectionPhase.Selected) => $"Enter·더블클릭: 캡처  ·  방향키: 옮기기  ·  우클릭: 다시 고르기  ·  {Cancel}",
        _ => null,
    };
}
