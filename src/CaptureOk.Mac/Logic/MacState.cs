using System.Text.Json;
using System.Text.Json.Serialization;

namespace CaptureOk.Mac.Logic;

/// <summary>맥에서만 쓰는 상태. Core 설정 파일과 따로 둔다 (Core를 바꾸지 않으려고).</summary>
public sealed class MacState
{
    /// <summary>마지막 영역(설정의 LastRegion, 그 화면의 픽셀)을 고른 화면.</summary>
    public uint? LastRegionDisplayId { get; set; }
}

/// <summary>소스 생성 JSON (맥 앱의 트리밍에서도 안전하게).</summary>
[JsonSerializable(typeof(MacState))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal sealed partial class MacStateJson : JsonSerializerContext;

public sealed class MacStateStore(string path)
{

    /// <summary>파일이 없거나 깨졌으면 새 상태.</summary>
    public MacState Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), MacStateJson.Default.MacState) ?? new MacState() : new MacState();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new MacState();
        }
    }

    public void Save(MacState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, MacStateJson.Default.MacState));
        File.Move(temp, path, overwrite: true);
    }
}
