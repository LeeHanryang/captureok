using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public sealed class MacStateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "captureok-mac-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact(DisplayName = "state-roundtrip")]
    public void Roundtrip()
    {
        var store = new MacStateStore(Path.Combine(_dir, "sub", "mac-state.json"));
        store.Save(new MacState { LastRegionDisplayId = 7 });
        Assert.Equal(7u, store.Load().LastRegionDisplayId);
    }

    [Fact(DisplayName = "state-missing-file-gives-default")]
    public void Missing() => Assert.Null(new MacStateStore(Path.Combine(_dir, "none.json")).Load().LastRegionDisplayId);

    [Fact(DisplayName = "state-corrupt-file-gives-default")]
    public void Corrupt()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "mac-state.json");
        File.WriteAllText(path, "{{");
        Assert.Null(new MacStateStore(path).Load().LastRegionDisplayId);
    }
}
