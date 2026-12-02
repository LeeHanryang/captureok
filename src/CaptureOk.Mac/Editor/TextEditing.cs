using AppKit;
using CaptureOk.Core.Editing;
using CaptureOk.Core.Geometry;
using CaptureOk.Mac.Logic;
using CoreGraphics;
using static CaptureOk.Mac.ImageUtil;

namespace CaptureOk.Mac.Editor;

/// <summary>
/// 텍스트 도구의 입력 상자. 캔버스 위에 AppKit 텍스트 뷰를 띄워 한글 입력기가 그대로 되고,
/// 끝내면 텍스트 객체를 추가·교체·삭제한다. Return = 줄바꿈, Esc·⌘Return·캔버스 클릭 = 입력 완료.
/// </summary>
internal sealed class TextEditing(CanvasView canvas)
{
    private InputTextView? _box;
    private PointD _position;
    private TextAnnotation? _existing;
    private uint _color;
    private double _fontSize;

    public bool IsActive => _box is not null;

    public void Begin(PointD position, TextAnnotation? existing, uint color, double fontSize)
    {
        Finish();
        _position = existing?.Position ?? position;
        _existing = existing;
        _color = existing?.ColorArgb ?? color;
        _fontSize = existing?.FontSize ?? fontSize;
        canvas.HiddenId = existing?.Id;

        var box = new InputTextView(this);
        _box = box;
        canvas.AddSubview(box);
        box.Value = existing?.Text ?? "";
        ApplyLook();
        canvas.Window?.MakeFirstResponder(box);
        box.SelectedRange = new Foundation.NSRange((box.Value ?? "").Length, 0);
    }

    /// <summary>색·크기 옵션을 바꾸면 입력 중인 글자에도 적용한다.</summary>
    public void SetColor(uint argb)
    {
        _color = argb;
        ApplyLook();
    }

    public void SetFontSize(double size)
    {
        _fontSize = size;
        ApplyLook();
    }

    /// <summary>확대율이 바뀌면 위치·글자 크기를 다시 맞춘다.</summary>
    public void ApplyLook()
    {
        if (_box is not { } box) return;
        var origin = canvas.ToView(_position);
        var font = AnnotationDrawing.TextFont(_fontSize * canvas.Scale);
        box.Font = font;
        box.TextColor = Color(_color);
        box.InsertionPointColor = Color(_color | 0xFF000000);
        var lineHeight = Math.Ceiling(font.Ascender - font.Descender + font.Leading);
        box.MinSize = new CGSize(24, lineHeight);
        box.SetFrameOrigin(origin);
        box.SizeToFit();
    }

    /// <returns>입력 중이었으면 true.</returns>
    public bool Finish()
    {
        if (_box is not { } box) return false;
        _box = null; // 아래에서 초점이 바뀌며 다시 불려도 한 번만 처리
        var text = (box.Value ?? "").TrimEnd();
        box.RemoveFromSuperview();
        box.Dispose();
        canvas.HiddenId = null;
        canvas.Window?.MakeFirstResponder(canvas);

        var doc = canvas.Document;
        if (doc is null) return true;
        if (_existing is not null)
        {
            if (text.Length == 0)
                doc.Execute(new RemoveAnnotation(_existing.Id));
            else if (text != _existing.Text || _color != _existing.ColorArgb || _fontSize != _existing.FontSize)
                doc.Execute(new ReplaceAnnotation(Make(_existing.Id, text)));
        }
        else if (text.Length > 0)
        {
            doc.Execute(new AddAnnotation(Make(Guid.NewGuid(), text)));
        }
        _existing = null;
        return true;
    }

    private TextAnnotation Make(Guid id, string text)
    {
        var (width, height) = AnnotationDrawing.MeasureText(text, _fontSize);
        return new TextAnnotation(id, _position, text, _color, _fontSize, width, height);
    }

    /// <summary>테두리만 있는 투명한 입력 상자. 글자가 늘면 오른쪽·아래로 커진다.</summary>
    private sealed class InputTextView : NSTextView
    {
        private readonly TextEditing _owner;

        public InputTextView(TextEditing owner) : base(new CGRect(0, 0, 24, 24))
        {
            _owner = owner;
            DrawsBackground = false;
            RichText = false;
            AllowsUndo = true;
            HorizontallyResizable = true;
            VerticallyResizable = true;
            MaxSize = new CGSize(100000, 100000);
            TextContainerInset = CGSize.Empty;
            if (TextContainer is { } container)
            {
                container.LineFragmentPadding = 0; // 확정 후 그려지는 글자 위치와 맞춘다
                container.WidthTracksTextView = false;
                container.Size = new CGSize(100000, 100000);
            }
            AutomaticQuoteSubstitutionEnabled = false;
            AutomaticDashSubstitutionEnabled = false;
            AutomaticTextReplacementEnabled = false;
            AutomaticSpellingCorrectionEnabled = false;
            WantsLayer = true;
            if (Layer is { } layer)
            {
                layer.BorderWidth = 1;
                layer.BorderColor = CgColor(0xAA1E6FFF);
            }
        }

        public override void KeyDown(NSEvent? theEvent)
        {
            if (theEvent is null) return;
            var command = theEvent.ModifierFlags.HasFlag(NSEventModifierMask.CommandKeyMask);
            if (theEvent.KeyCode == MacKeyCodes.Escape || (command && theEvent.KeyCode is MacKeyCodes.Return or MacKeyCodes.KeypadEnter))
            {
                _owner.Finish();
                return;
            }
            base.KeyDown(theEvent);
        }

        public override void DidChangeText()
        {
            base.DidChangeText();
            SizeToFit();
        }
    }
}
