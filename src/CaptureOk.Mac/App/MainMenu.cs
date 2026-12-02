using AppKit;
using ObjCRuntime;

namespace CaptureOk.Mac;

/// <summary>
/// 앱 메뉴 (편집 창이 열려 Dock에 보일 때 화면 위 메뉴 막대에 나온다). 명령은 응답 사슬로 보낸다:
/// 텍스트 입력 중에는 텍스트 뷰가, 아니면 편집 창이 받는다.
/// </summary>
internal static class MainMenu
{
    public static NSMenu Build()
    {
        var main = new NSMenu();

        var app = Submenu(main, "CaptureOK");
        app.AddItem(new NSMenuItem("CaptureOK 숨기기", new Selector("hide:"), "h"));
        app.AddItem(NSMenuItem.SeparatorItem);
        app.AddItem(new NSMenuItem("CaptureOK 종료", new Selector("terminate:"), "q"));

        var file = Submenu(main, "파일");
        file.AddItem(new NSMenuItem("저장…", new Selector("saveDocument:"), "s"));
        file.AddItem(new NSMenuItem("닫기", new Selector("performClose:"), "w"));

        var edit = Submenu(main, "편집");
        edit.AddItem(new NSMenuItem("실행 취소", new Selector("undo:"), "z"));
        edit.AddItem(new NSMenuItem("다시 실행", new Selector("redo:"), "Z"));
        edit.AddItem(NSMenuItem.SeparatorItem);
        edit.AddItem(new NSMenuItem("잘라내기", new Selector("cut:"), "x"));
        edit.AddItem(new NSMenuItem("복사", new Selector("copy:"), "c"));
        edit.AddItem(new NSMenuItem("붙여넣기", new Selector("paste:"), "v"));
        edit.AddItem(new NSMenuItem("모두 선택", new Selector("selectAll:"), "a"));
        edit.AddItem(NSMenuItem.SeparatorItem);
        edit.AddItem(new NSMenuItem("모두 지우기", new Selector("clearAnnotations:"), ""));

        var view = Submenu(main, "보기");
        view.AddItem(new NSMenuItem("확대", new Selector("zoomIn:"), "+"));
        view.AddItem(new NSMenuItem("축소", new Selector("zoomOut:"), "-"));
        view.AddItem(new NSMenuItem("실제 크기 (100%)", new Selector("actualSize:"), "0"));
        view.AddItem(new NSMenuItem("창에 맞추기", new Selector("zoomToFit:"), "9"));

        var window = Submenu(main, "윈도우");
        window.AddItem(new NSMenuItem("최소화", new Selector("performMiniaturize:"), "m"));
        NSApplication.SharedApplication.WindowsMenu = window;
        return main;
    }

    private static NSMenu Submenu(NSMenu main, string title)
    {
        var item = new NSMenuItem(title);
        var menu = new NSMenu(title);
        item.Submenu = menu;
        main.AddItem(item);
        return menu;
    }
}
