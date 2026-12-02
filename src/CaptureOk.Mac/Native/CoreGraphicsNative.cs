using System.Runtime.InteropServices;
using CoreGraphics;

namespace CaptureOk.Mac.Native;

/// <summary>.NET macOS 바인딩에 없는 CoreGraphics 함수 (Apple 공개 헤더 CGDisplayConfiguration.h·CGRemoteOperation.h·CGWindow.h).</summary>
internal static class CoreGraphicsNative
{
    private const string Lib = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    /// <summary>화면 기록 권한이 있는지 (묻지 않는다). macOS 10.15+.</summary>
    [DllImport(Lib)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool CGPreflightScreenCaptureAccess();

    /// <summary>권한을 요청한다 (앱을 설정 목록에 올리고 처음 한 번 시스템 확인 창을 띄운다). 바로 돌아온다.</summary>
    [DllImport(Lib)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool CGRequestScreenCaptureAccess();

    /// <summary>마우스 커서를 전역 CG 좌표(포인트)로 옮긴다. 이벤트는 만들지 않는다.</summary>
    [DllImport(Lib)]
    public static extern int CGWarpMouseCursorPosition(CGPoint newCursorPosition);

    /// <summary>옮긴 뒤 마우스가 잠깐 멈추는 것을 없앤다 (boolean_t).</summary>
    [DllImport(Lib)]
    public static extern int CGAssociateMouseAndMouseCursorPosition(int connected);

    public const uint WindowListOptionOnScreenOnly = 1 << 0;
    public const uint WindowListExcludeDesktopElements = 1 << 4;

    /// <summary>화면의 창 정보 배열(CFArrayRef, 앞→뒤 순서). 호출자가 해제한다.</summary>
    [DllImport(Lib)]
    public static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeToWindow);
}
