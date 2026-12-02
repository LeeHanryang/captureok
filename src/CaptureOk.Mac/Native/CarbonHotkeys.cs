using System.Runtime.InteropServices;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Native;

/// <summary>
/// 전역 단축키. Carbon RegisterEventHotKey는 손쉬운 사용 권한이 필요 없다 (Apple 공개 헤더 CarbonEvents.h).
/// 다른 앱과 겹쳐도 성공으로 돌아오는 경우가 있어 모든 충돌을 알 수는 없다.
/// </summary>
internal sealed unsafe class CarbonHotkeys : IDisposable
{
    private const string Lib = "/System/Library/Frameworks/Carbon.framework/Carbon";
    private const uint KEventClassKeyboard = 0x6B657962; // 'keyb'
    private const uint KEventHotKeyPressed = 5;
    private const uint KEventParamDirectObject = 0x2D2D2D2D; // '----'
    private const uint TypeEventHotKeyID = 0x686B6964; // 'hkid'
    private const uint Signature = 0x434F4B43; // 'COKC' — 이 앱의 단축키 표시

    [StructLayout(LayoutKind.Sequential)]
    private struct EventTypeSpec
    {
        public uint EventClass;
        public uint EventKind;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EventHotKeyID
    {
        public uint Signature;
        public uint Id;
    }

    [DllImport(Lib)]
    private static extern IntPtr GetApplicationEventTarget();

    [DllImport(Lib)]
    private static extern int InstallEventHandler(IntPtr target, IntPtr handler, uint numTypes, EventTypeSpec* list, IntPtr userData, out IntPtr handlerRef);

    [DllImport(Lib)]
    private static extern int RemoveEventHandler(IntPtr handlerRef);

    [DllImport(Lib)]
    private static extern int RegisterEventHotKey(uint keyCode, uint modifiers, EventHotKeyID id, IntPtr target, uint options, out IntPtr hotKeyRef);

    [DllImport(Lib)]
    private static extern int UnregisterEventHotKey(IntPtr hotKeyRef);

    [DllImport(Lib)]
    private static extern int GetEventParameter(IntPtr theEvent, uint name, uint desiredType, IntPtr actualType, nuint bufferSize, IntPtr actualSize, EventHotKeyID* data);

    private static Action<uint>? _pressed;
    private readonly List<IntPtr> _refs = [];
    private IntPtr _handler;

    public CarbonHotkeys(Action<uint> pressed)
    {
        _pressed = pressed;
        var spec = new EventTypeSpec { EventClass = KEventClassKeyboard, EventKind = KEventHotKeyPressed };
        var status = InstallEventHandler(GetApplicationEventTarget(), (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, int>)&OnEvent, 1, &spec, IntPtr.Zero, out _handler);
        if (status != 0) AppLog.Write($"단축키 처리기 설치 실패: {status}");
    }

    /// <returns>등록에 실패한 단축키.</returns>
    public List<MacHotkey> RegisterAll(IEnumerable<MacHotkey> hotkeys)
    {
        var failed = new List<MacHotkey>();
        foreach (var h in hotkeys)
        {
            var status = RegisterEventHotKey(h.KeyCode, h.Modifiers, new EventHotKeyID { Signature = Signature, Id = h.Id }, GetApplicationEventTarget(), 0, out var hotKeyRef);
            if (status == 0 && hotKeyRef != IntPtr.Zero)
            {
                _refs.Add(hotKeyRef);
            }
            else
            {
                AppLog.Write($"단축키 {h.Display} 등록 실패: {status}");
                failed.Add(h);
            }
        }
        return failed;
    }

    [UnmanagedCallersOnly]
    private static int OnEvent(IntPtr nextHandler, IntPtr theEvent, IntPtr userData)
    {
        try
        {
            EventHotKeyID id;
            if (GetEventParameter(theEvent, KEventParamDirectObject, TypeEventHotKeyID, IntPtr.Zero, (nuint)sizeof(EventHotKeyID), IntPtr.Zero, &id) == 0
                && id.Signature == Signature)
            {
                _pressed?.Invoke(id.Id);
                return 0; // noErr: 처리함
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"단축키 처리 중 오류: {ex}");
        }
        return -9874; // eventNotHandledErr
    }

    public void Dispose()
    {
        foreach (var r in _refs) UnregisterEventHotKey(r);
        _refs.Clear();
        if (_handler != IntPtr.Zero) RemoveEventHandler(_handler);
        _handler = IntPtr.Zero;
        _pressed = null;
    }
}
