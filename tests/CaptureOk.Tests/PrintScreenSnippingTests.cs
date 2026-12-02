using CaptureOk.Hotkeys;
using Microsoft.Win32;

namespace CaptureOk.Tests;

/// <summary>실제 Windows 설정 대신 HKCU 아래 임시 키에서 확인한다.</summary>
public sealed class PrintScreenSnippingTests : IDisposable
{
    private readonly string _root = $@"Software\CaptureOk.Tests\{Guid.NewGuid():N}";
    private string Keyboard => _root + @"\Keyboard";
    private string Backup => _root + @"\App";

    private PrintScreenSnipping Sut() => new(Registry.CurrentUser, Keyboard, Backup);

    private void SetWindowsValue(int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Keyboard);
        key.SetValue(PrintScreenSnipping.ValueName, value, RegistryValueKind.DWord);
    }

    private object? Read(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(name);
    }

    [Fact(DisplayName = "missing-value-counts-as-enabled")]
    public void MissingValueCountsAsEnabled() => Assert.True(Sut().IsEnabled);

    [Fact(DisplayName = "zero-is-disabled")]
    public void ZeroIsDisabled()
    {
        SetWindowsValue(0);
        Assert.False(Sut().IsEnabled);
    }

    [Fact(DisplayName = "disable-writes-zero-and-remembers-previous-value")]
    public void DisableWritesZeroAndRemembersPreviousValue()
    {
        SetWindowsValue(1);
        Sut().Disable();
        Assert.Equal(0, Read(Keyboard, PrintScreenSnipping.ValueName));
        Assert.Equal("1", Read(Backup, PrintScreenSnipping.BackupName));
    }

    [Fact(DisplayName = "disable-remembers-missing-value")]
    public void DisableRemembersMissingValue()
    {
        Sut().Disable();
        Assert.False(Sut().IsEnabled);
        Assert.Equal("none", Read(Backup, PrintScreenSnipping.BackupName));
    }

    [Fact(DisplayName = "disable-keeps-first-backup")]
    public void DisableKeepsFirstBackup()
    {
        Sut().Disable(); // 원래 값 없음
        SetWindowsValue(1); // 사용자가 Windows 설정에서 다시 켬
        Sut().Disable();
        Assert.Equal("none", Read(Backup, PrintScreenSnipping.BackupName));
    }

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
}
