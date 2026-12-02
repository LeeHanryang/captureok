namespace CaptureOk.Mac.Logic;

/// <summary>
/// 화면이 여러 대일 때 영역 선택은 처음 누른 화면에서만 한다.
/// 드래그가 다른 화면으로 넘어가도 그 화면의 오버레이는 입력을 무시한다.
/// </summary>
public sealed class SelectionLock
{
    private uint? _owner;

    /// <summary>아무도 안 잡았으면 잡고 true, 같은 화면이면 true, 다른 화면이 잡았으면 false.</summary>
    public bool TryBegin(uint displayId)
    {
        if (_owner is { } owner) return owner == displayId;
        _owner = displayId;
        return true;
    }

    /// <summary>안 잡혔거나 그 화면이 잡았으면 true.</summary>
    public bool Accepts(uint displayId) => _owner is null || _owner == displayId;

    public void Reset() => _owner = null;
}
