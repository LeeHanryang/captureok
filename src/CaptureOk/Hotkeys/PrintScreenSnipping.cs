using Microsoft.Win32;

namespace CaptureOk.Hotkeys;

/// <summary>
/// Windows 설정 "Print Screen 키를 사용하여 화면 캡처 열기". 켜져 있으면 PrtSc를 Windows 캡처 도구가 먼저 가져간다.
/// 끌 때 원래 값을 남겨 두고, 제거 프로그램이 그 값으로 되돌린다 (installer/CaptureOk.iss).
/// </summary>
internal sealed class PrintScreenSnipping(RegistryKey root, string keyboardPath, string backupPath)
{
    public const string ValueName = "PrintScreenKeyForSnippingEnabled";
    public const string BackupName = "PrintScreenSnippingBefore"; // "0"·"1" 또는 값이 없었으면 "none"

    public static PrintScreenSnipping Current { get; } = new(Registry.CurrentUser, @"Control Panel\Keyboard", @"Software\CaptureOk");

    /// <summary>Windows 11 기본값은 켜짐이라, 값이 없으면 켜진 것으로 본다.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = root.OpenSubKey(keyboardPath);
            return key?.GetValue(ValueName) is not int value || value != 0;
        }
    }

    /// <summary>끈다. 바로 적용되지 않으면 로그아웃했다가 다시 로그인해야 한다.</summary>
    public void Disable()
    {
        using var keyboard = root.CreateSubKey(keyboardPath);
        using var backup = root.CreateSubKey(backupPath);
        if (backup.GetValue(BackupName) is null) // 처음 끄기 전의 값만 남긴다
            backup.SetValue(BackupName, keyboard.GetValue(ValueName) is int value ? value.ToString() : "none");
        keyboard.SetValue(ValueName, 0, RegistryValueKind.DWord);
    }
}
