using CaptureOk.Core.Editing;

namespace CaptureOk.Mac.Logic;

/// <summary>내보내기·편집 창의 작은 판단들.</summary>
public static class ExportInfo
{
    /// <summary>PNG에 넣을 DPI: 맥 미리보기에서 찍은 크기로 열리게 72 × 화면 배율.</summary>
    public static double PngDpi(double scale) => 72 * scale;

    /// <summary>새 캡처로 바꾸기 전에 물어볼지: 편집한 내용(객체·자르기)이 있고 그 뒤로 저장·복사하지 않았을 때.</summary>
    public static bool NeedsReplaceConfirm(CaptureDocument doc) =>
        doc.IsDirty && (doc.Annotations.Count > 0 || doc.CropRect is not null);

    /// <summary>흰색·노랑처럼 밝은 색 (그 위의 번호는 검은 글자).</summary>
    public static bool IsLight(uint argb)
    {
        double r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
        return r * 0.299 + g * 0.587 + b * 0.114 > 186;
    }
}
