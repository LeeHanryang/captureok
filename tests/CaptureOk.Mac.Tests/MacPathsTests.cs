using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class MacPathsTests
{
    [Fact(DisplayName = "settings-file-under-application-support")]
    public void SettingsFile() =>
        Assert.Equal(Path.Combine("/Users/a", "Library", "Application Support", "CaptureOK", "settings.json"),
                     MacPaths.SettingsFile("/Users/a"));

    [Fact(DisplayName = "state-file-next-to-settings")]
    public void StateFile() =>
        Assert.Equal(Path.Combine("/Users/a", "Library", "Application Support", "CaptureOK", "mac-state.json"),
                     MacPaths.StateFile("/Users/a"));
}
