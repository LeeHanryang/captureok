using AppKit;
using CoreGraphics;
using Foundation;

namespace CaptureOk.Mac.Editor;

/// <summary>
/// 편집 창. 메뉴의 명령(⌘S·⌘C·⌘Z·⇧⌘Z·확대·축소)은 응답 사슬로 여기까지 온다.
/// 텍스트를 입력하는 중에는 텍스트 뷰가 먼저 받으므로 ⌘C·⌘Z가 글자에 적용된다.
/// </summary>
internal sealed class EditorWindow : NSWindow
{
    private readonly EditorWindowController _controller;

    public EditorWindow(EditorWindowController controller, CGRect frame)
        : base(frame, NSWindowStyle.Titled | NSWindowStyle.Closable | NSWindowStyle.Miniaturizable | NSWindowStyle.Resizable, NSBackingStore.Buffered, false)
    {
        _controller = controller; // 닫아도 해제되지 않는다 (.NET 바인딩의 NSWindow 기본값)
    }

    [Export("saveDocument:")]
    public void SaveDocument(NSObject? sender) => _controller.Save();

    [Export("copy:")]
    public void CopyImage(NSObject? sender) => _controller.Copy();

    [Export("undo:")]
    public void UndoEdit(NSObject? sender) => _controller.Undo();

    [Export("redo:")]
    public void RedoEdit(NSObject? sender) => _controller.Redo();

    [Export("zoomIn:")]
    public void ZoomIn(NSObject? sender) => _controller.ZoomBy(+1);

    [Export("zoomOut:")]
    public void ZoomOut(NSObject? sender) => _controller.ZoomBy(-1);

    [Export("actualSize:")]
    public void ActualSize(NSObject? sender) => _controller.SetZoom(1.0);

    [Export("zoomToFit:")]
    public void ZoomToFit(NSObject? sender) => _controller.FitToWindow();

    [Export("clearAnnotations:")]
    public void ClearAnnotations(NSObject? sender) => _controller.ClearAll();

    /// <summary>⌘= 도 확대로 받는다 (자판에서 + 는 Shift가 필요해서).</summary>
    public override bool PerformKeyEquivalent(NSEvent? theEvent)
    {
        if (theEvent is null) return false;
        if (theEvent.ModifierFlags.HasFlag(NSEventModifierMask.CommandKeyMask) && theEvent.CharactersIgnoringModifiers == "=")
        {
            _controller.ZoomBy(+1);
            return true;
        }
        return base.PerformKeyEquivalent(theEvent);
    }

    public override void KeyDown(NSEvent? theEvent)
    {
        if (theEvent is null || _controller.HandleKey(theEvent)) return;
        base.KeyDown(theEvent);
    }
}

/// <summary>닫기 단추·⌘W는 창을 숨기기만 한다 (편집 내용은 남는다).</summary>
internal sealed class EditorWindowDelegate(EditorWindowController controller) : NSWindowDelegate
{
    public override bool WindowShouldClose(NSObject? sender)
    {
        controller.Hide();
        return false;
    }

    public override void DidChangeBackingProperties(NSNotification? notification) => controller.OnBackingChanged();
}
