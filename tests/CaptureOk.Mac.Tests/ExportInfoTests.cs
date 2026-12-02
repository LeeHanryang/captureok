using CaptureOk.Mac.Logic;

namespace CaptureOk.Mac.Tests;

public class ExportInfoTests
{
    [Fact(DisplayName = "png-dpi-follows-scale")]
    public void Dpi()
    {
        Assert.Equal(72, ExportInfo.PngDpi(1));
        Assert.Equal(144, ExportInfo.PngDpi(2));
    }

    [Fact(DisplayName = "unsaved-edits-need-confirm")]
    public void UnsavedConfirm()
    {
        var doc = new CaptureOk.Core.Editing.CaptureDocument(Guid.NewGuid(), 10, 10, DateTime.Now);
        Assert.False(ExportInfo.NeedsReplaceConfirm(doc)); // 찍기만 한 캡처는 묻지 않는다
        doc.Execute(new CaptureOk.Core.Editing.AddAnnotation(new CaptureOk.Core.Editing.NumberAnnotation(Guid.NewGuid(), new(1, 1), 1, 0xFFFF0000, 20)));
        Assert.True(ExportInfo.NeedsReplaceConfirm(doc));
        doc.MarkSaved();
        Assert.False(ExportInfo.NeedsReplaceConfirm(doc));
    }

    [Fact(DisplayName = "light-colors-get-dark-number-text")]
    public void LightColors()
    {
        Assert.True(ExportInfo.IsLight(0xFFFFFFFF));
        Assert.True(ExportInfo.IsLight(0xFFFFD400));
        Assert.False(ExportInfo.IsLight(0xFFFF0000));
        Assert.False(ExportInfo.IsLight(0xFF000000));
    }
}
