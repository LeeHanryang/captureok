using AppKit;
using CoreGraphics;

namespace CaptureOk.Mac.Capture;

/// <summary>
/// 화면 하나를 덮는 테두리 없는 창. 앱을 활성화하지 않고도 키 입력을 받는 패널이라,
/// 단축키로 캡처를 시작해 다른 앱이 앞에 있어도 Esc·방향키가 먹는다.
/// </summary>
internal sealed class OverlayPanel : NSPanel
{
    public OverlayPanel(CGRect frame)
        : base(frame, NSWindowStyle.Borderless | NSWindowStyle.NonactivatingPanel, NSBackingStore.Buffered, false)
    {
        Level = NSWindowLevel.ScreenSaver; // 메뉴 막대·Dock 위
        CollectionBehavior = NSWindowCollectionBehavior.CanJoinAllSpaces | NSWindowCollectionBehavior.FullScreenAuxiliary
            | NSWindowCollectionBehavior.Stationary | NSWindowCollectionBehavior.IgnoresCycle;
        IsOpaque = true;
        BackgroundColor = NSColor.Black;
        HasShadow = false;
        HidesOnDeactivate = false;
        SetFrame(frame, false);
    }

    public override bool CanBecomeKeyWindow => true;

    public override bool CanBecomeMainWindow => false;

    /// <summary>저장 창 같은 모달 창이 떠 있어도 입력을 받는다 (화면이 덮인 채 갇히지 않게).</summary>
    public override bool WorksWhenModal => true;
}
