using CaptureOk.Core.Selection;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class MacKeyCodesTests
{
    [Fact(DisplayName = "key-codes-map-to-selection-keys")]
    public void Maps()
    {
        Assert.Equal(SelectionKey.Left, MacKeyCodes.ToSelectionKey(123));
        Assert.Equal(SelectionKey.Right, MacKeyCodes.ToSelectionKey(124));
        Assert.Equal(SelectionKey.Down, MacKeyCodes.ToSelectionKey(125));
        Assert.Equal(SelectionKey.Up, MacKeyCodes.ToSelectionKey(126));
        Assert.Equal(SelectionKey.Enter, MacKeyCodes.ToSelectionKey(36));
        Assert.Equal(SelectionKey.Enter, MacKeyCodes.ToSelectionKey(76));
        Assert.Equal(SelectionKey.Escape, MacKeyCodes.ToSelectionKey(53));
    }

    [Fact(DisplayName = "unknown-key-code-is-null")]
    public void Unknown() => Assert.Null(MacKeyCodes.ToSelectionKey(0));
}

public class MacLetterKeysTests
{
    [Fact(DisplayName = "letter-of-physical-key-ignores-input-source")]
    public void Letters()
    {
        Assert.Equal('V', MacKeyCodes.LetterOf(9));
        Assert.Equal('P', MacKeyCodes.LetterOf(35));
        Assert.Equal('H', MacKeyCodes.LetterOf(4));
        Assert.Equal('R', MacKeyCodes.LetterOf(15));
        Assert.Equal('E', MacKeyCodes.LetterOf(14));
        Assert.Equal('L', MacKeyCodes.LetterOf(37));
        Assert.Equal('A', MacKeyCodes.LetterOf(0));
        Assert.Equal('T', MacKeyCodes.LetterOf(17));
        Assert.Equal('N', MacKeyCodes.LetterOf(45));
        Assert.Equal('M', MacKeyCodes.LetterOf(46));
        Assert.Equal('B', MacKeyCodes.LetterOf(11));
        Assert.Equal('C', MacKeyCodes.LetterOf(8));
        Assert.Equal('X', MacKeyCodes.LetterOf(7));
        Assert.Null(MacKeyCodes.LetterOf(MacKeyCodes.Escape));
    }

    [Fact(DisplayName = "every-tool-shortcut-has-a-physical-key")]
    public void EveryTool()
    {
        var letters = Enumerable.Range(0, 128).Select(k => MacKeyCodes.LetterOf((ushort)k)).Where(c => c is not null).ToHashSet();
        foreach (var tool in CaptureOk.Core.Editing.EditorTools.Order)
            Assert.Contains(CaptureOk.Core.Editing.EditorTools.ShortcutOf(tool), letters);
    }
}
