using CaptureOk.Core.Selection;
using CaptureOk.Core.Settings;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class MacCaptureHintTests
{
    [Fact(DisplayName = "region-hovering-hint")]
    public void RegionHover() =>
        Assert.Equal("드래그: 범위 지정  ·  방향키: 1px 이동 (Shift: 10px)  ·  Esc: 취소",
            MacCaptureHint.For(CaptureMode.Region, SelectionPhase.Hovering, confirmOnRelease: true));

    [Fact(DisplayName = "region-dragging-hint-follows-confirm-setting")]
    public void Dragging()
    {
        Assert.Equal("놓으면 캡처  ·  Esc: 취소", MacCaptureHint.For(CaptureMode.Region, SelectionPhase.Dragging, true));
        Assert.Equal("놓으면 범위 확정  ·  Esc: 취소", MacCaptureHint.For(CaptureMode.Region, SelectionPhase.Dragging, false));
    }

    [Fact(DisplayName = "region-selected-hint")]
    public void Selected() =>
        Assert.Equal("Enter·더블클릭: 캡처  ·  방향키: 옮기기  ·  우클릭: 다시 고르기  ·  Esc: 취소",
            MacCaptureHint.For(CaptureMode.Region, SelectionPhase.Selected, false));

    [Fact(DisplayName = "window-hint")]
    public void Window() =>
        Assert.Equal("클릭: 창 고르기  ·  Esc: 취소", MacCaptureHint.For(CaptureMode.Window, SelectionPhase.Hovering, true));
}
