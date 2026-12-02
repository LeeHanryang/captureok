using AppKit;
using CaptureOk.Core.Editing;
using CaptureOk.Core.Files;
using CaptureOk.Mac.Capture;
using CaptureOk.Mac.Logic;
using CoreGraphics;
using Foundation;
using static CaptureOk.Mac.ImageUtil;

namespace CaptureOk.Mac.Editor;

/// <summary>
/// 캡처 결과·편집 창. 앱에 하나만 있고 새 캡처가 오면 그 이미지로 바뀐다 (저장 안 한 편집이 있으면 먼저 묻는다).
/// 창이 열려 있는 동안만 Dock·⌘Tab에 보인다. 닫기는 숨기기만 한다.
/// </summary>
internal sealed class EditorWindowController
{
    private const double DefaultWidth = 1240, DefaultHeight = 820; // 포인트, Windows판과 같은 기본 크기
    private const double FitRoom = 24 + 4; // 캔버스 둘레 여백 + 스크롤 막대가 생기지 않을 여유
    private const double StageMargin = 12;

    /// <summary>도구 막대 묶음 (Windows판과 같은 순서·구분).</summary>
    private static readonly EditorTool[][] Groups =
    [
        [EditorTool.Select],
        [EditorTool.Pen, EditorTool.Highlighter],
        [EditorTool.Rectangle, EditorTool.Ellipse, EditorTool.Line, EditorTool.Arrow],
        [EditorTool.Text, EditorTool.Number],
        [EditorTool.Mosaic, EditorTool.Blur, EditorTool.Crop, EditorTool.Eraser],
    ];

    /// <summary>도구 아이콘 (macOS 기본 SF Symbols).</summary>
    private static readonly Dictionary<EditorTool, string> Symbols = new()
    {
        [EditorTool.Select] = "cursorarrow",
        [EditorTool.Pen] = "pencil",
        [EditorTool.Highlighter] = "highlighter",
        [EditorTool.Rectangle] = "rectangle",
        [EditorTool.Ellipse] = "circle",
        [EditorTool.Line] = "line.diagonal",
        [EditorTool.Arrow] = "arrow.up.right",
        [EditorTool.Text] = "textformat",
        [EditorTool.Number] = "1.circle",
        [EditorTool.Mosaic] = "square.grid.3x3",
        [EditorTool.Blur] = "drop",
        [EditorTool.Crop] = "crop",
        [EditorTool.Eraser] = "eraser",
    };

    private readonly EditorWindow _window;
    private readonly CanvasView _canvas = new();
    private readonly TextEditing _text;
    private readonly StageView _stage = new();
    private readonly NSScrollView _scroll = new();
    private readonly NSTextField _empty = NSTextField.CreateLabel("캡처가 없습니다");
    private readonly NSTextField _statusLeft = NSTextField.CreateLabel("");
    private readonly NSTextField _statusRight = NSTextField.CreateLabel("");
    private readonly List<(NSSegmentedControl Control, EditorTool[] Tools)> _toolControls = [];
    private readonly NSButton _zoomButton;
    private readonly NSButton _undo, _redo, _clear, _copy, _save;
    private readonly NSPopUpButton _colorBox = Popup("색");
    private readonly NSPopUpButton _widthBox = Popup("굵기");
    private readonly NSPopUpButton _fontBox = Popup("글자 크기");
    private readonly NSPopUpButton _numberBox = Popup("번호 크기");
    private readonly NSPopUpButton _mosaicBox = Popup("모자이크 크기");
    private readonly NSPopUpButton _blurBox = Popup("블러 세기");
    private readonly NSButton _dashBox, _fillBox;
    private NSObject? _colorObserver;

    private CaptureDocument? _doc;
    private EditorImage? _image;
    private double _zoom = 1.0;
    private bool _fitToWindow = true;
    private bool _placed;
    private uint _color;
    private int _width;
    private EditorTool _currentTool = EditorTools.Default;

    public EditorWindowController()
    {
        _window = new EditorWindow(this, new CGRect(0, 0, DefaultWidth, DefaultHeight))
        {
            Title = "CaptureOK",
            MinSize = new CGSize(640, 420),
        };
        _window.Delegate = new EditorWindowDelegate(this);
        _text = new TextEditing(_canvas);

        _undo = IconButton("arrow.uturn.backward", "실행 취소 (⌘Z)", Undo);
        _redo = IconButton("arrow.uturn.forward", "다시 실행 (⇧⌘Z)", Redo);
        _clear = IconButton("trash", "모두 지우기", ClearAll);
        _zoomButton = NSButton.CreateButton("100%", FitToWindow);
        _zoomButton.Bordered = false;
        _zoomButton.ToolTip = "클릭하면 창에 맞춤 · ⌘+스크롤·핀치로 확대·축소 · ⌘0은 100%";
        _copy = NSButton.CreateButton("복사", Copy);
        _copy.ToolTip = "복사 (⌘C)";
        _save = NSButton.CreateButton("저장", Save);
        _save.ToolTip = "저장 (⌘S)";
        _dashBox = NSButton.CreateCheckbox("점선", () => ApplyStyle(remember: false));
        _fillBox = NSButton.CreateCheckbox("채우기", () => _canvas.Filled = _fillBox!.State == NSCellStateValue.On);

        BuildLayout();
        BuildOptions();

        _canvas.TextEditRequested += (pos, existing) => _text.Begin(pos, existing, _color, SelectedFontSize());
        _canvas.FinishTextEdit = _text.Finish;
        _canvas.StatusRequested += message => _statusRight.StringValue = message;
        _canvas.ViewChanged += () =>
        {
            UpdateImageSize();
            OnDocumentChanged();
        };
        _canvas.KeyPressed = HandleKey;
        _canvas.ZoomStepRequested += ZoomBy;
        _canvas.PinchRequested += magnification =>
        {
            if (_doc is null) return;
            _fitToWindow = false;
            _zoom = EditorZoom.Scale(_zoom, magnification);
            UpdateImageSize();
        };

        _scroll.ContentView.PostsFrameChangedNotifications = true;
        NSNotificationCenter.DefaultCenter.AddObserver(NSView.FrameChangedNotification, _ => OnClipResized(), _scroll.ContentView);
        Display(null, null);
    }

    public bool IsVisible => _window.IsVisible;

    /// <summary>새 캡처: 보여 주고 창을 맨 앞으로. 처음 한 번만 찍은 화면 가운데에 두고, 100%로 보이게 창을 키운다.</summary>
    public void Show(CaptureResult result)
    {
        if (_doc is { } current && ExportInfo.NeedsReplaceConfirm(current))
        {
            BringToFront();
            if (!Alerts.Ask("저장하지 않은 편집이 있습니다",
                    "지금 편집 중인 캡처를 저장하거나 복사하지 않았습니다.\n새 캡처로 바꾸면 지금 편집은 사라지고, 취소하면 새 캡처를 버립니다.",
                    "새 캡처로 바꾸기", "취소"))
                return;
        }
        Display(new CaptureDocument(Guid.NewGuid(), result.Width, result.Height, DateTime.Now), new EditorImage(result));
        if (!_placed)
        {
            _placed = true;
            PlaceOn(DisplayList.ScreenOf(result.DisplayId) ?? NSScreen.MainScreen);
        }
        BringToFront();
        GrowToShowFullSize();
    }

    /// <summary>메뉴 막대의 "편집 창 열기": 지금 캡처(없으면 빈 화면)를 보여 준다.</summary>
    public void ShowCurrent()
    {
        if (!_placed)
        {
            _placed = true;
            PlaceOn(NSScreen.MainScreen);
        }
        BringToFront();
    }

    public void Hide()
    {
        _text.Finish();
        _canvas.CancelInProgress();
        _window.OrderOut(_window);
        AppActivation.ShowInDock(false);
        NSApplication.SharedApplication.Hide(NSApplication.SharedApplication); // 원래 앞에 있던 앱으로 초점을 돌려준다
    }

    private void BringToFront()
    {
        AppActivation.ShowInDock(true);
        if (_window.IsMiniaturized) _window.Deminiaturize(_window);
        _window.MakeKeyAndOrderFront(_window);
        AppActivation.Activate();
        _window.MakeFirstResponder(_canvas);
    }

    /// <summary>문서를 바꿔 보여 준다. 진행 중인 텍스트 입력·드래그는 이전 문서에서 끝내거나 버린다.</summary>
    private void Display(CaptureDocument? doc, EditorImage? image)
    {
        _text.Finish();
        _canvas.CancelInProgress();
        if (_doc is not null) _doc.Changed -= OnDocumentChanged;
        var oldImage = _image;
        _doc = doc;
        _image = image;
        if (_doc is not null) _doc.Changed += OnDocumentChanged;
        _canvas.SetDocument(doc, image);
        oldImage?.Dispose();
        var empty = doc is null;
        _canvas.Hidden = empty;
        _empty.Hidden = !empty;
        _fitToWindow = true;
        UpdateImageSize();
        _scroll.ContentView.ScrollToPoint(new CGPoint(0, 0)); // 맨 위부터
        _scroll.ReflectScrolledClipView(_scroll.ContentView);
        OnDocumentChanged();
        _statusRight.StringValue = "";
    }

    // ---- 화면 구성 ----

    private static NSImage? Symbol(string name, string description) => NSImage.GetSystemSymbol(name, description);

    private static NSButton IconButton(string symbol, string toolTip, Action action)
    {
        var button = Symbol(symbol, toolTip) is { } image ? NSButton.CreateButton(image, action) : NSButton.CreateButton(toolTip, action);
        button.ToolTip = toolTip;
        return button;
    }

    private static NSPopUpButton Popup(string toolTip) => new(new CGRect(0, 0, 90, 26), false) { ToolTip = toolTip };

    private static NSStackView Row(double spacing) => new()
    {
        Orientation = NSUserInterfaceLayoutOrientation.Horizontal,
        Spacing = N(spacing),
        Alignment = NSLayoutAttribute.CenterY,
        TranslatesAutoresizingMaskIntoConstraints = false,
    };

    private void BuildLayout()
    {
        var root = new NSView(new CGRect(0, 0, DefaultWidth, DefaultHeight));
        _window.ContentView = root;

        var toolbar = Row(8);
        foreach (var group in Groups)
        {
            var control = new NSSegmentedControl
            {
                SegmentCount = group.Length,
                TrackingMode = NSSegmentSwitchTracking.SelectOne,
            };
            for (var i = 0; i < group.Length; i++)
            {
                var tool = group[i];
                var tip = $"{EditorTools.NameOf(tool)} ({EditorTools.ShortcutOf(tool)})";
                if (Symbol(Symbols[tool], tip) is { } image) control.SetImage(image, i);
                else control.SetLabel(EditorTools.NameOf(tool), i);
                control.SetToolTip(tip, i);
                control.SetWidth(34, i);
            }
            var tools = group;
            control.Activated += (_, _) =>
            {
                var index = (int)control.SelectedSegment;
                if (index >= 0 && index < tools.Length) SelectTool(tools[index]);
            };
            _toolControls.Add((control, group));
            toolbar.AddArrangedSubview(control);
        }
        var spacer = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        spacer.SetContentHuggingPriorityForOrientation(1, NSLayoutConstraintOrientation.Horizontal);
        toolbar.AddArrangedSubview(spacer);
        foreach (var v in new NSView[] { _clear, _undo, _redo, _zoomButton, _copy, _save }) toolbar.AddArrangedSubview(v);

        var options = Row(6);
        foreach (var v in new NSView[] { _colorBox, _widthBox, _dashBox, _fillBox, _fontBox, _numberBox, _mosaicBox, _blurBox }) options.AddArrangedSubview(v);

        _scroll.TranslatesAutoresizingMaskIntoConstraints = false;
        _scroll.HasVerticalScroller = true;
        _scroll.HasHorizontalScroller = true;
        _scroll.AutohidesScrollers = true;
        _scroll.DrawsBackground = true;
        _scroll.BackgroundColor = NSColor.WindowBackground;
        _scroll.DocumentView = _stage;
        _stage.AddSubview(_canvas);

        _empty.TranslatesAutoresizingMaskIntoConstraints = false;
        _empty.TextColor = NSColor.SecondaryLabel;

        var status = Row(12);
        _statusLeft.TextColor = NSColor.SecondaryLabel;
        _statusLeft.LineBreakMode = NSLineBreakMode.TruncatingTail;
        _statusLeft.SetContentCompressionResistancePriority(1, NSLayoutConstraintOrientation.Horizontal);
        _statusRight.LineBreakMode = NSLineBreakMode.TruncatingTail;
        var statusSpacer = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        statusSpacer.SetContentHuggingPriorityForOrientation(1, NSLayoutConstraintOrientation.Horizontal);
        status.AddArrangedSubview(_statusLeft);
        status.AddArrangedSubview(statusSpacer);
        status.AddArrangedSubview(_statusRight);

        foreach (var v in new NSView[] { toolbar, options, _scroll, _empty, status }) root.AddSubview(v);
        NSLayoutConstraint.ActivateConstraints(
        [
            toolbar.TopAnchor.ConstraintEqualTo(root.TopAnchor, 10),
            toolbar.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor, 12),
            toolbar.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor, -12),
            options.TopAnchor.ConstraintEqualTo(toolbar.BottomAnchor, 8),
            options.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor, 12),
            options.TrailingAnchor.ConstraintLessThanOrEqualTo(root.TrailingAnchor, -12),
            _scroll.TopAnchor.ConstraintEqualTo(options.BottomAnchor, 8),
            _scroll.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor),
            _scroll.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor),
            _scroll.BottomAnchor.ConstraintEqualTo(status.TopAnchor, -6),
            status.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor, 12),
            status.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor, -12),
            status.BottomAnchor.ConstraintEqualTo(root.BottomAnchor, -6),
            _empty.CenterXAnchor.ConstraintEqualTo(_scroll.CenterXAnchor),
            _empty.CenterYAnchor.ConstraintEqualTo(_scroll.CenterYAnchor),
        ]);
    }

    private void BuildOptions()
    {
        var settings = SettingsAccess.Load();
        _color = settings.PenColorArgb | 0xFF000000;
        _width = DrawingOptions.Widths.OrderBy(w => Math.Abs(w - settings.PenWidth)).First();

        foreach (var (name, argb) in DrawingOptions.Palette)
        {
            _colorBox.AddItem(name);
            if (_colorBox.LastItem is { } item) item.Image = Swatch(argb);
        }
        _colorBox.AddItem("사용자 지정…");
        SelectColorItem();
        _colorBox.Activated += (_, _) =>
        {
            var index = (int)_colorBox.IndexOfSelectedItem;
            if (index >= 0 && index < DrawingOptions.Palette.Count) SetColor(DrawingOptions.Palette[index].Argb);
            else PickCustomColor();
        };

        foreach (var w in DrawingOptions.Widths) _widthBox.AddItem($"{w}px");
        _widthBox.SelectItem(DrawingOptions.Widths.ToList().IndexOf(_width));
        _widthBox.Activated += (_, _) =>
        {
            var index = (int)_widthBox.IndexOfSelectedItem;
            if (index < 0) return;
            _width = DrawingOptions.Widths[index];
            ApplyStyle(remember: true);
        };

        foreach (var size in DrawingOptions.FontSizes) _fontBox.AddItem($"글자 {size}");
        _fontBox.SelectItem(DrawingOptions.FontSizes.ToList().IndexOf(DrawingOptions.DefaultFontSize));
        _fontBox.Activated += (_, _) => _text.SetFontSize(SelectedFontSize());

        foreach (var d in DrawingOptions.NumberDiameters) _numberBox.AddItem($"번호 {d}");
        _numberBox.SelectItem(DrawingOptions.NumberDiameters.ToList().IndexOf(DrawingOptions.DefaultNumberDiameter));
        _numberBox.Activated += (_, _) => _canvas.NumberDiameter = DrawingOptions.NumberDiameters[Math.Max(0, (int)_numberBox.IndexOfSelectedItem)];

        foreach (var b in DrawingOptions.MosaicBlockSizes) _mosaicBox.AddItem($"칸 {b}px");
        _mosaicBox.SelectItem(DrawingOptions.MosaicBlockSizes.ToList().IndexOf(DrawingOptions.DefaultMosaicBlock));
        _mosaicBox.Activated += (_, _) => _canvas.MosaicBlock = DrawingOptions.MosaicBlockSizes[Math.Max(0, (int)_mosaicBox.IndexOfSelectedItem)];

        foreach (var (name, _) in DrawingOptions.BlurStrengths) _blurBox.AddItem($"세기 {name}");
        _blurBox.SelectItem(DrawingOptions.BlurStrengths.ToList().FindIndex(s => s.Radius == DrawingOptions.DefaultBlurRadius));
        _blurBox.Activated += (_, _) => _canvas.BlurRadius = DrawingOptions.BlurStrengths[Math.Max(0, (int)_blurBox.IndexOfSelectedItem)].Radius;

        ApplyStyle(remember: false);
        SelectTool(EditorTools.Default);
    }

    private static NSImage Swatch(uint argb) => NSImage.ImageWithSize(new CGSize(14, 14), false, rect =>
    {
        var path = NSBezierPath.FromOvalInRect(new CGRect(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2));
        Color(argb).SetFill();
        path.Fill();
        NSColor.Gray.SetStroke();
        path.LineWidth = 1;
        path.Stroke();
        return true;
    });

    private void SelectColorItem()
    {
        var index = DrawingOptions.Palette.Select(p => p.Argb).ToList().IndexOf(_color);
        var custom = DrawingOptions.Palette.Count;
        if (_colorBox.ItemAtIndex(custom) is { } customItem) customItem.Image = index < 0 ? Swatch(_color) : null;
        _colorBox.SelectItem(index < 0 ? custom : index);
    }

    private void PickCustomColor()
    {
        var panel = NSColorPanel.SharedColorPanel;
        panel.ShowsAlpha = false;
        panel.Color = Color(_color);
        _colorObserver ??= NSNotificationCenter.DefaultCenter.AddObserver(new NSString("NSColorPanelColorDidChangeNotification"), _ =>
        {
            if (panel.Color.UsingColorSpace(NSColorSpace.SRGBColorSpace) is not { } c) return;
            static uint Byte(double v) => (uint)Math.Clamp(Math.Round(v * 255), 0, 255);
            SetColor(0xFF000000 | Byte(c.RedComponent) << 16 | Byte(c.GreenComponent) << 8 | Byte(c.BlueComponent));
        }, panel);
        panel.OrderFront(panel);
        SelectColorItem();
    }

    private void SetColor(uint argb)
    {
        _color = argb;
        _text.SetColor(argb);
        SelectColorItem();
        ApplyStyle(remember: true);
    }

    private void ApplyStyle(bool remember)
    {
        _canvas.PenStyle = new StrokeStyle(_color, _width, _dashBox.State == NSCellStateValue.On);
        if (!remember) return;
        var (color, width) = (_color, _width);
        SettingsAccess.Update(s =>
        {
            s.PenColorArgb = color;
            s.PenWidth = width;
        });
    }

    private double SelectedFontSize() => DrawingOptions.FontSizes[Math.Max(0, (int)_fontBox.IndexOfSelectedItem)];

    private void SelectTool(EditorTool tool)
    {
        _text.Finish();
        _canvas.CancelInProgress();
        if (tool != EditorTool.Select) _canvas.ClearSelection();
        _currentTool = tool;
        _canvas.Tool = tool;
        foreach (var (control, tools) in _toolControls) control.SelectedSegment = Array.IndexOf(tools, tool);
        _window.InvalidateCursorRectsForView(_canvas);
        _statusLeft.StringValue = EditorTools.HelpOf(tool);
        _statusRight.StringValue = "";
        UpdateOptionsVisibility();
    }

    private void UpdateOptionsVisibility()
    {
        var t = _currentTool;
        _fillBox.Hidden = t is not (EditorTool.Rectangle or EditorTool.Ellipse);
        // 점선은 도형·직선·화살표만 (펜·형광펜 옵션은 색·굵기)
        _dashBox.Hidden = t is not (EditorTool.Rectangle or EditorTool.Ellipse or EditorTool.Line or EditorTool.Arrow);
        var effectOrCrop = t is EditorTool.Mosaic or EditorTool.Blur or EditorTool.Crop;
        _colorBox.Hidden = effectOrCrop;
        _widthBox.Hidden = t is EditorTool.Text or EditorTool.Number || effectOrCrop;
        _fontBox.Hidden = t != EditorTool.Text;
        _numberBox.Hidden = t != EditorTool.Number;
        _mosaicBox.Hidden = t != EditorTool.Mosaic;
        _blurBox.Hidden = t != EditorTool.Blur;
    }

    private void OnDocumentChanged()
    {
        var hasDoc = _doc is not null;
        _copy.Enabled = _save.Enabled = _clear.Enabled = hasDoc;
        _undo.Enabled = _doc?.CanUndo == true;
        _redo.Enabled = _doc?.CanRedo == true;
        _window.Title = _doc is null ? "CaptureOK" : $"CaptureOK — {_doc.ViewWidth} × {_doc.ViewHeight}";
    }

    // ---- 편집 명령 ----

    public void Undo()
    {
        _text.Finish();
        _canvas.CancelInProgress();
        _doc?.Undo();
    }

    public void Redo()
    {
        _text.Finish();
        _canvas.CancelInProgress();
        _doc?.Redo();
    }

    public void ClearAll()
    {
        _text.Finish();
        _canvas.CancelInProgress();
        if (_doc is { Annotations.Count: > 0 } doc)
        {
            doc.Execute(new ClearAnnotations());
            _canvas.ClearSelection();
        }
    }

    /// <summary>캔버스·창으로 들어온 키. 처리했으면 true.</summary>
    public bool HandleKey(NSEvent e)
    {
        if (_text.IsActive) return false;
        var code = e.KeyCode;
        var modifiers = e.ModifierFlags & (NSEventModifierMask.ShiftKeyMask | NSEventModifierMask.ControlKeyMask
            | NSEventModifierMask.AlternateKeyMask | NSEventModifierMask.CommandKeyMask);

        // 자르기 도구: Return은 적용하고 선택 도구로, Esc는 고른 영역만 버린다 (창은 숨기지 않음).
        if (_currentTool == EditorTool.Crop && modifiers == 0)
        {
            if (code is MacKeyCodes.Return or MacKeyCodes.KeypadEnter)
            {
                if (_canvas.ApplyPendingCrop()) SelectTool(EditorTool.Select);
                return true;
            }
            if (code == MacKeyCodes.Escape)
            {
                _canvas.CancelPendingCrop();
                SelectTool(EditorTool.Select);
                return true;
            }
        }
        if (modifiers.HasFlag(NSEventModifierMask.CommandKeyMask)) return false; // 메뉴 단축키
        switch (code)
        {
            case MacKeyCodes.Escape:
                Hide();
                return true;
            case MacKeyCodes.Delete or MacKeyCodes.ForwardDelete:
                _canvas.DeleteSelected();
                return true;
        }
        if (modifiers == 0 && MacKeyCodes.LetterOf(code) is { } letter && EditorTools.TryFromShortcut(letter, out var tool))
        {
            SelectTool(tool);
            return true;
        }
        return false;
    }

    // ---- 확대 ----

    private double Backing => _window.BackingScaleFactor;

    private void UpdateImageSize()
    {
        if (_doc is null || _image is null)
        {
            LayoutStage();
            return;
        }
        var view = _canvas.View;
        var viewWidth = Math.Max(1, Math.Round(view.Width));
        var viewHeight = Math.Max(1, Math.Round(view.Height));
        if (_fitToWindow)
        {
            var clip = _scroll.ContentSize;
            _zoom = EditorZoom.Fit(viewWidth, viewHeight, Backing, clip.Width - FitRoom, clip.Height - FitRoom);
        }
        _canvas.Scale = EditorZoom.PointsPerPixel(_zoom, Backing);
        _canvas.Zoom = _zoom;
        _canvas.SetFrameSize(new CGSize(viewWidth * _canvas.Scale, viewHeight * _canvas.Scale));
        LayoutStage();
        _canvas.NeedsDisplay = true;
        _text.ApplyLook();
        _zoomButton.Title = $"{Math.Round(_zoom * 100)}%";
    }

    /// <summary>캔버스를 스크롤 영역 가운데에 두고, 넘치면 스크롤되게 무대 크기를 맞춘다.</summary>
    private void LayoutStage()
    {
        var clip = _scroll.ContentSize;
        var canvas = _canvas.Hidden ? CGSize.Empty : _canvas.Frame.Size;
        var width = Math.Max(canvas.Width + StageMargin * 2, clip.Width);
        var height = Math.Max(canvas.Height + StageMargin * 2, clip.Height);
        _stage.SetFrameSize(new CGSize(width, height));
        _canvas.SetFrameOrigin(new CGPoint(Math.Floor((width - canvas.Width) / 2), Math.Floor((height - canvas.Height) / 2)));
    }

    private void OnClipResized()
    {
        if (_fitToWindow) UpdateImageSize();
        else LayoutStage();
    }

    public void OnBackingChanged() => UpdateImageSize();

    public void SetZoom(double zoom)
    {
        if (_doc is null) return;
        _fitToWindow = false;
        _zoom = Math.Clamp(Math.Round(zoom, 2), EditorZoom.Min, EditorZoom.Max);
        UpdateImageSize();
    }

    /// <param name="steps">+ 확대, − 축소 (한 단계 10%).</param>
    public void ZoomBy(int steps)
    {
        if (_doc is null || steps == 0) return;
        _fitToWindow = false;
        for (var i = 0; i < Math.Abs(steps); i++) _zoom = EditorZoom.Step(_zoom, Math.Sign(steps));
        UpdateImageSize();
    }

    public void FitToWindow()
    {
        _fitToWindow = true;
        UpdateImageSize();
    }

    // ---- 배치 ----

    /// <summary>찍은 화면의 작업 영역 가운데에 기본 크기로 둔다 (화면보다 크면 90%로).</summary>
    private void PlaceOn(NSScreen? screen)
    {
        if (screen is null) return;
        var visible = screen.VisibleFrame;
        var width = Math.Min(DefaultWidth, visible.Width * 0.9);
        var height = Math.Min(DefaultHeight, visible.Height * 0.9);
        _window.SetFrame(new CGRect(visible.X + (visible.Width - width) / 2, visible.Y + (visible.Height - height) / 2, width, height), true);
    }

    /// <summary>캡처가 100%로 다 보이도록 창을 키운다 (화면 작업 영역 안에서만, 줄이지는 않음). 위쪽 가장자리는 그대로 둔다.</summary>
    private void GrowToShowFullSize()
    {
        if (_doc is null || _window.Screen is not { } screen) return;
        _window.ContentView?.LayoutSubtreeIfNeeded();
        var frame = _window.Frame;
        var clip = _scroll.ContentSize;
        var chromeWidth = frame.Width - clip.Width;
        var chromeHeight = frame.Height - clip.Height;
        var view = _canvas.View;
        var neededWidth = Math.Ceiling(Math.Round(view.Width) / Backing + FitRoom + chromeWidth);
        var neededHeight = Math.Ceiling(Math.Round(view.Height) / Backing + FitRoom + chromeHeight);
        var visible = screen.VisibleFrame;
        var (width, height) = ZoomMath.GrowToFit(frame.Width, frame.Height, neededWidth, neededHeight, visible.Width, visible.Height);
        if (width == frame.Width && height == frame.Height)
        {
            FitToWindow();
            return;
        }
        // AppKit 좌표는 왼쪽 아래 원점: 위쪽 가장자리 = Y + Height
        var x = Math.Clamp(frame.X, visible.X, Math.Max(visible.X, visible.X + visible.Width - width));
        var y = Math.Clamp(frame.Y + frame.Height - height, visible.Y, Math.Max(visible.Y, visible.Y + visible.Height - height));
        _window.SetFrame(new CGRect(x, y, width, height), true);
        FitToWindow();
    }

    // ---- 저장·복사 ----

    /// <summary>자르기 도구에서 영역만 고르고 Return 없이 저장·복사하면, 고른 영역으로 잘라서 내보낸다.</summary>
    private void CommitPendingCrop()
    {
        if (_currentTool == EditorTool.Crop && _canvas.ApplyPendingCrop()) SelectTool(EditorTool.Select);
    }

    public void Copy()
    {
        if (_doc is not { } doc || _image is not { } image) return;
        _text.Finish();
        CommitPendingCrop();
        try
        {
            using var flat = ImageExport.Flatten(doc, image);
            if (!ImageExport.CopyToClipboard(flat, image.Scale))
            {
                _statusRight.StringValue = "클립보드에 복사하지 못했습니다";
                return;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException)
        {
            AppLog.Write($"복사 실패: {ex.Message}");
            _statusRight.StringValue = "클립보드에 복사하지 못했습니다";
            return;
        }
        doc.MarkSaved();
        _statusRight.StringValue = "클립보드에 복사됨";
    }

    public void Save()
    {
        if (_doc is not { } doc || _image is not { } image) return;
        _text.Finish();
        CommitPendingCrop();

        var settings = SettingsAccess.Load();
        var folder = settings.SaveFolder;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write($"저장 폴더를 만들지 못함: {ex.Message}");
            folder = Path.Combine(SettingsAccess.Home, "Pictures");
        }
        var suggested = Path.GetFileName(FileNamer.Next(folder, settings.FileNameTemplate, DateTime.Now, ".png", File.Exists));

        var panel = NSSavePanel.SavePanel;
        panel.DirectoryUrl = NSUrl.FromFilename(folder);
        panel.NameFieldStringValue = suggested;
        panel.CanCreateDirectories = true;
        panel.ExtensionHidden = false;
        panel.AllowedContentTypes = [UniformTypeIdentifiers.UTTypes.Png]; // "a.jpg"를 "a.jpg.png"로 만들지 않게
        if (panel.RunModal() != 1 || panel.Url?.Path is not { } chosen) return;
        var path = chosen.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? chosen : chosen + ".png";

        try
        {
            using var flat = ImageExport.Flatten(doc, image);
            using var png = ImageExport.ToPng(flat, image.Scale);
            File.WriteAllBytes(path, png.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Write($"저장 실패: {ex.Message}");
            _statusRight.StringValue = $"저장하지 못했습니다: {ex.Message}";
            return;
        }
        var savedFolder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(savedFolder)) SettingsAccess.Update(s => s.SaveFolder = savedFolder);
        doc.MarkSaved();
        _statusRight.StringValue = $"저장됨: {Path.GetFileName(path)}";
    }

    /// <summary>캔버스를 담는 무대 (왼쪽 위 원점).</summary>
    private sealed class StageView : NSView
    {
        public override bool IsFlipped => true;
    }
}
