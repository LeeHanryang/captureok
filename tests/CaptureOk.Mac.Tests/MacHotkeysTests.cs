using CaptureOk.Core.Settings;
using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class MacHotkeysTests
{
    [Fact(DisplayName = "defaults-are-control-option-letters")]
    public void Defaults()
    {
        var ctrlOpt = MacHotkeys.ControlKey | MacHotkeys.OptionKey;
        Assert.Equal(
            [(CaptureMode.Region, 15u, ctrlOpt), (CaptureMode.Window, 13u, ctrlOpt), (CaptureMode.FullScreen, 3u, ctrlOpt), (CaptureMode.LastRegion, 37u, ctrlOpt)],
            MacHotkeys.Defaults.Select(h => (h.Mode, h.KeyCode, h.Modifiers)).ToArray());
    }

    [Fact(DisplayName = "carbon-modifier-values")]
    public void ModifierValues()
    {
        Assert.Equal(0x100u, MacHotkeys.CommandKey);
        Assert.Equal(0x200u, MacHotkeys.ShiftKey);
        Assert.Equal(0x800u, MacHotkeys.OptionKey);
        Assert.Equal(0x1000u, MacHotkeys.ControlKey);
    }

    [Fact(DisplayName = "display-and-menu-key")]
    public void Display()
    {
        var region = MacHotkeys.Defaults[0];
        Assert.Equal("⌃⌥R", region.Display);
        Assert.Equal("r", region.MenuKey);
        Assert.Equal(1u, region.Id);
        Assert.Equal([1u, 2u, 3u, 4u], MacHotkeys.Defaults.Select(h => h.Id).ToArray());
    }

    [Fact(DisplayName = "find-by-id")]
    public void FindById()
    {
        Assert.Equal(CaptureMode.FullScreen, MacHotkeys.ModeOf(3));
        Assert.Null(MacHotkeys.ModeOf(99));
    }
}
