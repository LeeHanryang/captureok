using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class SelectionLockTests
{
    [Fact(DisplayName = "selection-lock-first-display-wins")]
    public void FirstWins()
    {
        var l = new SelectionLock();
        Assert.True(l.Accepts(2));
        Assert.True(l.TryBegin(1));
        Assert.True(l.TryBegin(1));
        Assert.False(l.TryBegin(2));
        Assert.False(l.Accepts(2));
        Assert.True(l.Accepts(1));
    }

    [Fact(DisplayName = "selection-lock-reset-frees")]
    public void ResetFrees()
    {
        var l = new SelectionLock();
        l.TryBegin(1);
        l.Reset();
        Assert.True(l.TryBegin(2));
    }
}
