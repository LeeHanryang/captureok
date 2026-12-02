using AppKit;
using CaptureOk.Core.Editing;
using CaptureOk.Core.Geometry;
using CoreGraphics;
using Foundation;
using static CaptureOk.Mac.ImageUtil;

namespace CaptureOk.Mac.Editor;

/// <summary>
/// 캡처 원본과 편집 객체를 그리고 그리기·선택·이동·지우개·자르기 입력을 받는다 (Windows판 편집 캔버스와 같은 동작).
/// 보이는 영역(View)은 평소 문서의 자른 영역, 자르기 도구일 때는 원본 전체다.
/// 뷰 좌표(포인트, 왼쪽 위 원점) ↔ 원본 픽셀: 원본 = 포인트 ÷ Scale + View 원점 (Scale = 확대율 ÷ 화면 배율).
/// </summary>
internal sealed class CanvasView : NSView
{
    private const double HitTolerancePt = 4;
    private const double GripTolerancePt = 7;
    private const double GripSizePt = 8;
    private const double MinPointSpacing = 0.5;
    private static readonly NSColor SelectionColor = Color(0xFF1E6FFF);
    private static readonly NSColor CropDim = Color(0x88000000);
    private static readonly NSColor LabelBack = Color(0xCC202020);

    private CaptureDocument? _document;
    private EditorImage? _image;
    private bool _drawing;
    private PointD _start;
    private StrokeBuilder? _stroke;
    private Annotation? _preview;
    private bool _moving;
    private PointD _moveFrom;
    private PointD _moveOffset;
    private Guid? _hiddenId;
    private EditorTool _tool = EditorTools.Default;
    private RectD _lastView;
    private bool _shift, _ctrl;
    private PointD _lastPoint;

    // 지우개 드래그: 지나가며 지운 객체는 바로 숨기고, 놓을 때 한 번에 지운다 (실행 취소 한 번)
    private bool _erasing;
    private HashSet<Guid> _erased = [];
    private PointD _lastErase;

    // 자르기
    private RectD? _pendingCrop;
    private bool _croppingDrag;
    private CropGrip _cropGrip;
    private RectD _cropStart;

    // 모자이크·블러 드래그 미리보기: 계산은 뒤에서, 가장 최근 영역만
    private (CGImage Image, CGRect Area, bool Owned)? _effectPreview;
    private bool _previewRunning;
    private EffectJob? _queuedJob;
    private EffectJob? _latestJob;
    private int _previewGeneration;
    private NSTrackingArea? _tracking;

    public CanvasView() : base(new CGRect(0, 0, 100, 100))
    {
    }

    public override bool IsFlipped => true;

    public override bool AcceptsFirstResponder() => true;

    public override bool AcceptsFirstMouse(NSEvent? theEvent) => true;

    /// <summary>현재 문서와 그 원본. 바꾸면 진행 중인 입력은 버린다.</summary>
    public void SetDocument(CaptureDocument? document, EditorImage? image)
    {
        CancelInProgress();
        if (_document is not null) _document.Changed -= OnDocumentChanged;
        _document = document;
        _image = image;
        _pendingCrop = _tool == EditorTool.Crop ? CurrentCropOrWhole() : null;
        if (_document is not null) _document.Changed += OnDocumentChanged;
        SelectedId = null;
        NeedsDisplay = true;
        RaiseViewChangedIfNeeded(force: true);
    }

    public CaptureDocument? Document => _document;

    public EditorTool Tool
    {
        get => _tool;
        set
        {
            if (_tool == value) return;
            _tool = value;
            _pendingCrop = _tool == EditorTool.Crop ? CurrentCropOrWhole() : null;
            RaiseViewChangedIfNeeded(force: false);
            NeedsDisplay = true;
        }
    }

    public StrokeStyle PenStyle { get; set; } = new(0xFFFF0000, 3, false);
    public bool Filled { get; set; }
    public double NumberDiameter { get; set; } = DrawingOptions.DefaultNumberDiameter;
    public int MosaicBlock { get; set; } = DrawingOptions.DefaultMosaicBlock;
    public int BlurRadius { get; set; } = DrawingOptions.DefaultBlurRadius;

    /// <summary>원본 픽셀 1개가 화면에서 차지하는 포인트 (확대율 ÷ 화면 배율).</summary>
    public double Scale { get; set; } = 1;

    /// <summary>확대율 (100% = 1). 확대해서 볼 때만 픽셀을 또렷하게(보간 없이) 그린다.</summary>
    public double Zoom { get; set; } = 1;

    public RectD View => _document is null ? default : _tool == EditorTool.Crop ? WholeImage : _document.ViewRect;

    public Guid? SelectedId { get; private set; }

    /// <summary>다시 편집 중인 텍스트처럼 그리지 않을 객체.</summary>
    public Guid? HiddenId
    {
        get => _hiddenId;
        set
        {
            _hiddenId = value;
            NeedsDisplay = true;
        }
    }

    /// <summary>텍스트 도구로 클릭했거나 텍스트 객체를 더블클릭함 (위치, 다시 편집할 기존 객체).</summary>
    public event Action<PointD, TextAnnotation?>? TextEditRequested;

    /// <summary>캔버스를 누르기 전에 진행 중인 텍스트 입력을 끝낸다. 끝낸 입력이 있었으면 true (이번 클릭은 그걸로 끝).</summary>
    public Func<bool>? FinishTextEdit { get; set; }

    public event Action<string>? StatusRequested;

    /// <summary>보이는 영역(크기·원점)이 바뀜 — 창이 캔버스 크기를 다시 맞춘다.</summary>
    public event Action? ViewChanged;

    /// <summary>키 입력. 처리했으면 true.</summary>
    public Func<NSEvent, bool>? KeyPressed { get; set; }

    /// <summary>⌘+스크롤로 확대율을 단계만큼 바꿀 때 (+ 확대, − 축소).</summary>
    public event Action<int>? ZoomStepRequested;

    /// <summary>트랙패드 핀치 (배율 변화량).</summary>
    public event Action<double>? PinchRequested;

    private readonly CaptureOk.Mac.Logic.ScrollZoom _scrollZoom = new();

    public PointD ToImage(CGPoint pt) => new(pt.X / Scale + View.X, pt.Y / Scale + View.Y);

    public CGPoint ToView(PointD px) => new((px.X - View.X) * Scale, (px.Y - View.Y) * Scale);

    private RectD WholeImage => _document is null ? default : new RectD(0, 0, _document.ImageWidth, _document.ImageHeight);

    private RectD? CurrentCropOrWhole() => _document is null ? null : _document.CropRect ?? WholeImage;

    /// <summary>진행 중인 드래그·이동·지우기를 버린다 (도구·문서 전환, 실행 취소 전).</summary>
    public void CancelInProgress()
    {
        _drawing = false;
        _moving = false;
        _erasing = false;
        _erased = [];
        if (_croppingDrag)
        {
            _croppingDrag = false;
            _pendingCrop = _cropStart;
        }
        _preview = null;
        _stroke = null;
        ResetEffectPreview();
        NeedsDisplay = true;
    }

    public void DeleteSelected()
    {
        if (_document is null || SelectedId is not { } id || _document.Find(id) is null) return;
        _document.Execute(new RemoveAnnotation(id));
        SelectedId = null;
    }

    public void ClearSelection()
    {
        SelectedId = null;
        NeedsDisplay = true;
    }

    /// <summary>자르기 도구에서 Enter: 고른 영역으로 자른다. 고른 영역이 없으면 false. 바뀐 게 없으면 편집으로 남기지 않는다.</summary>
    public bool ApplyPendingCrop()
    {
        if (_document is null || _pendingCrop is not { } crop) return false;
        CancelInProgress();
        var target = CropEditing.Normalize(crop, _document.ImageWidth, _document.ImageHeight);
        RectD? next = target is null || target == WholeImage ? null : target;
        _pendingCrop = null;
        if (next != _document.CropRect) _document.Execute(new SetCrop(next));
        _pendingCrop = null;
        return true;
    }

    public void CancelPendingCrop()
    {
        CancelInProgress();
        _pendingCrop = null;
        NeedsDisplay = true;
    }

    // ---- 커서 ----

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();
        if (_tracking is not null) RemoveTrackingArea(_tracking);
        _tracking = new NSTrackingArea(Bounds,
            NSTrackingAreaOptions.MouseMoved | NSTrackingAreaOptions.ActiveInKeyWindow | NSTrackingAreaOptions.InVisibleRect | NSTrackingAreaOptions.CursorUpdate,
            this, null);
        AddTrackingArea(_tracking);
    }

    public override void CursorUpdate(NSEvent? theEvent) => CursorFor(null).Set();

    private NSCursor CursorFor(PointD? p)
    {
        if (_tool == EditorTool.Crop && _document is not null && p is { } point)
        {
            return CropEditing.HitGrip(_pendingCrop ?? WholeImage, point, GripTolerancePt / Scale, _document.ImageWidth, _document.ImageHeight) switch
            {
                CropGrip.Move => NSCursor.OpenHandCursor,
                CropGrip.Left or CropGrip.Right => NSCursor.ResizeLeftRightCursor,
                CropGrip.Top or CropGrip.Bottom => NSCursor.ResizeUpDownCursor,
                _ => NSCursor.CrosshairCursor,
            };
        }
        return EditorTools.CursorOf(_tool) switch
        {
            ToolCursor.Arrow => NSCursor.ArrowCursor,
            ToolCursor.Text => NSCursor.IBeamCursor,
            _ => NSCursor.CrosshairCursor,
        };
    }

    // ---- 입력 ----

    private CGPoint Local(NSEvent e) => ConvertPointFromView(e.LocationInWindow, null);

    private void ReadModifiers(NSEvent e)
    {
        var flags = e.ModifierFlags;
        _shift = flags.HasFlag(NSEventModifierMask.ShiftKeyMask);
        // Windows판의 Ctrl(원하는 각도의 직선)은 맥에서 Control이나 Command
        _ctrl = flags.HasFlag(NSEventModifierMask.ControlKeyMask) || flags.HasFlag(NSEventModifierMask.CommandKeyMask);
    }

    public override void KeyDown(NSEvent? theEvent)
    {
        if (theEvent is null) return;
        if (KeyPressed?.Invoke(theEvent) != true) base.KeyDown(theEvent);
    }

    public override void FlagsChanged(NSEvent? theEvent)
    {
        if (theEvent is null) return;
        base.FlagsChanged(theEvent);
        ReadModifiers(theEvent);
        if (_drawing) UpdatePreview(_lastPoint); // 그리는 중에 Shift를 누르거나 떼면 바로 반영
    }

    public override void ScrollWheel(NSEvent? theEvent)
    {
        if (theEvent is null) return;
        if (theEvent.ModifierFlags.HasFlag(NSEventModifierMask.CommandKeyMask))
        {
            var steps = _scrollZoom.Add(theEvent.ScrollingDeltaY, theEvent.HasPreciseScrollingDeltas, theEvent.MomentumPhase != NSEventPhase.None);
            if (steps != 0) ZoomStepRequested?.Invoke(steps);
            return;
        }
        base.ScrollWheel(theEvent);
    }

    public override void MagnifyWithEvent(NSEvent? theEvent)
    {
        if (theEvent is not null) PinchRequested?.Invoke(theEvent.Magnification);
    }

    public override void MouseMoved(NSEvent? theEvent)
    {
        if (theEvent is null || _document is null) return;
        CursorFor(ToImage(Local(theEvent))).Set();
    }

    public override void MouseDown(NSEvent? theEvent)
    {
        if (theEvent is null || _document is null) return;
        Window?.MakeFirstResponder(this);
        if (FinishTextEdit?.Invoke() == true) return;
        ReadModifiers(theEvent);

        var p = ToImage(Local(theEvent));
        var tolerance = HitTolerancePt / Scale;

        switch (Tool)
        {
            case EditorTool.Select:
                var hit = HitTester.Hit(_document.Annotations, p, tolerance);
                SelectedId = hit?.Id;
                if (hit is TextAnnotation text && theEvent.ClickCount >= 2)
                {
                    TextEditRequested?.Invoke(text.Position, text);
                }
                else if (hit is not null)
                {
                    _moving = true;
                    _moveFrom = p;
                    _moveOffset = default;
                }
                NeedsDisplay = true;
                return;

            case EditorTool.Eraser:
                _erasing = true;
                _erased = [];
                _lastErase = p;
                EraseAlong(p, p, includeEffects: true);
                return;

            case EditorTool.Number:
                _document.Execute(new AddAnnotation(new NumberAnnotation(Guid.NewGuid(), p, ShapeSnapping.NextNumber(_document.Annotations),
                    PenStyle.ColorArgb, NumberDiameter)));
                return;

            case EditorTool.Text:
                TextEditRequested?.Invoke(p, null);
                return;

            case EditorTool.Crop:
                // 테두리·모서리를 누르면 그 변을, 안쪽은 영역 이동, 바깥은 새로 고르기
                _cropStart = _pendingCrop ?? WholeImage;
                _cropGrip = CropEditing.HitGrip(_cropStart, p, GripTolerancePt / Scale, _document.ImageWidth, _document.ImageHeight);
                _start = _cropGrip == CropGrip.None ? ClampToImage(p) : p;
                _croppingDrag = true;
                return;
        }

        _drawing = true;
        _start = p;
        _stroke = new StrokeBuilder(p, MinPointSpacing);
        _previewGeneration++;
        UpdatePreview(p);
    }

    public override void MouseDragged(NSEvent? theEvent)
    {
        if (theEvent is null || _document is null) return;
        ReadModifiers(theEvent);
        var p = ToImage(Local(theEvent));
        if (_moving)
        {
            _moveOffset = new PointD(p.X - _moveFrom.X, p.Y - _moveFrom.Y);
            NeedsDisplay = true;
            return;
        }
        if (_erasing)
        {
            EraseTo(p);
            return;
        }
        if (_croppingDrag)
        {
            UpdateCrop(p);
            return;
        }
        if (_drawing) UpdatePreview(p);
    }

    public override void MouseUp(NSEvent? theEvent)
    {
        if (theEvent is null || _document is null) return;
        ReadModifiers(theEvent);
        var p = ToImage(Local(theEvent));
        if (_drawing) UpdatePreview(p);
        if (_croppingDrag) UpdateCrop(p);
        if (_erasing) EraseTo(p);
        FinishInProgress();
    }

    private void FinishInProgress()
    {
        if (_document is null) return;
        if (_croppingDrag)
        {
            _croppingDrag = false;
            _pendingCrop ??= _cropStart; // 클릭만 했으면 고른 영역을 그대로 둔다
            StatusRequested?.Invoke(CropStatus());
            NeedsDisplay = true;
            return;
        }
        if (_erasing)
        {
            _erasing = false;
            var erased = _erased;
            _erased = [];
            if (erased.Count > 0) _document.Execute(new RemoveAnnotations(erased));
            NeedsDisplay = true;
            return;
        }
        if (_moving)
        {
            _moving = false;
            if (SelectedId is { } id && (_moveOffset.X != 0 || _moveOffset.Y != 0))
                _document.Execute(EditCommands.Move(_document, id, _moveOffset.X, _moveOffset.Y));
            _moveOffset = default;
            NeedsDisplay = true;
            return;
        }
        if (!_drawing) return;
        var finished = _preview;
        _drawing = false;
        _preview = null;
        ResetEffectPreview();
        if (finished is StrokeAnnotation stroke) finished = stroke with { Points = _stroke!.Points.ToArray() }; // 그리는 동안은 목록을 그대로 썼다
        _stroke = null;
        if (finished is not null && !IsTooSmall(finished)) _document.Execute(new AddAnnotation(finished));
        NeedsDisplay = true;
    }

    /// <summary>지우개를 이전 위치에서 p까지 끈다. 같은 점은 다시 보지 않는다.</summary>
    private void EraseTo(PointD p)
    {
        if (p == _lastErase) return;
        EraseAlong(_lastErase, p, includeEffects: false);
        _lastErase = p;
    }

    /// <summary>닿은 객체를 숨긴다. 모자이크·블러는 누른 자리에서만 지운다 (문지르다 가려 둔 정보가 드러나지 않게).</summary>
    private void EraseAlong(PointD from, PointD to, bool includeEffects)
    {
        if (_document is null) return;
        var hits = HitTester.HitAlong(_document.Annotations, from, to, HitTolerancePt / Scale, _erased,
            includeEffects ? null : a => a is not (MosaicAnnotation or BlurAnnotation));
        if (hits.Count == 0) return;
        foreach (var a in hits) _erased.Add(a.Id);
        NeedsDisplay = true;
    }

    private void UpdateCrop(PointD p)
    {
        if (_document is null) return;
        int w = _document.ImageWidth, h = _document.ImageHeight;
        var raw = _cropGrip == CropGrip.None
            ? RectD.FromPoints(_start, ClampToImage(p))
            : CropEditing.Drag(_cropStart, _cropGrip, p.X - _start.X, p.Y - _start.Y, w, h);
        _pendingCrop = CropEditing.Normalize(raw, w, h);
        StatusRequested?.Invoke(CropStatus());
        NeedsDisplay = true;
    }

    private string CropStatus() => _pendingCrop is { } r ? $"자를 영역 {r.Width:0} × {r.Height:0} — Enter로 적용, Esc로 취소" : "";

    private void UpdatePreview(PointD p)
    {
        _lastPoint = p;
        var id = _preview?.Id ?? Guid.NewGuid();
        var before = _preview?.Bounds;
        switch (Tool)
        {
            case EditorTool.Pen or EditorTool.Highlighter:
                if (!_stroke!.Add(p, _shift, _ctrl)) return;
                // 펜·형광펜에는 점선을 쓰지 않는다. 그리는 동안은 복사하지 않고 같은 목록을 넘긴다.
                _preview = new StrokeAnnotation(id, _stroke.Points, PenStyle with { Dashed = false }, Highlighter: Tool == EditorTool.Highlighter);
                break;
            case EditorTool.Rectangle or EditorTool.Ellipse:
                var end = _shift ? ShapeSnapping.SnapSquare(_start, p) : p;
                _preview = new ShapeAnnotation(id, Tool == EditorTool.Rectangle ? ShapeKind.Rectangle : ShapeKind.Ellipse,
                    RectD.FromPoints(_start, end), PenStyle, Filled);
                break;
            case EditorTool.Line or EditorTool.Arrow:
                _preview = new LineAnnotation(id, _start, _shift ? ShapeSnapping.Snap45(_start, p) : p, PenStyle, Arrow: Tool == EditorTool.Arrow);
                break;
            case EditorTool.Mosaic:
                _preview = new MosaicAnnotation(id, ClampRect(RectD.FromPoints(_start, p)), MosaicBlock);
                RequestEffectPreview(_preview);
                break;
            case EditorTool.Blur:
                _preview = new BlurAnnotation(id, ClampRect(RectD.FromPoints(_start, p)), BlurRadius);
                RequestEffectPreview(_preview);
                break;
        }
        InvalidateImageRect(before is { } b && _preview is not null ? b.Union(_preview.Bounds) : _preview?.Bounds);
    }

    /// <summary>원본 픽셀 영역만 다시 그린다 (큰 캡처에서 그리는 동안 화면 전체를 다시 그리지 않게).</summary>
    private void InvalidateImageRect(RectD? r)
    {
        if (r is not { } rect)
        {
            NeedsDisplay = true;
            return;
        }
        var margin = 4 / Scale + 2; // 굵기 반올림·안티에일리어싱 여유
        var a = ToView(new PointD(rect.X - margin, rect.Y - margin));
        var b = ToView(new PointD(rect.Right + margin, rect.Bottom + margin));
        SetNeedsDisplayInRect(new CGRect(a.X, a.Y, b.X - a.X, b.Y - a.Y));
    }

    // ---- 모자이크·블러 미리보기 ----

    private void RequestEffectPreview(Annotation annotation)
    {
        if (_image?.Effects is not { } cache || cache.Prepare(annotation) is not { } job) return;
        if (job == _latestJob) return;
        _latestJob = job;
        if (_previewRunning)
        {
            _queuedJob = job;
            return;
        }
        StartPreview(cache, job);
    }

    private async void StartPreview(EffectCache cache, EffectJob job)
    {
        _previewRunning = true;
        var generation = _previewGeneration;
        byte[]? pixels = null;
        try
        {
            pixels = await Task.Run(() => cache.Run(job));
        }
        catch (Exception ex)
        {
            AppLog.Write($"효과 미리보기 실패: {ex.Message}");
        }
        InvokeOnMainThread(() =>
        {
            _previewRunning = false;
            if (pixels is not null && _drawing && generation == _previewGeneration && ReferenceEquals(cache, _image?.Effects))
            {
                // 미리보기 이미지는 캐시에 넣지 않고 따로 갖는다 (캐시가 밀어내며 해제한 이미지를 그리지 않게).
                var (image, area) = cache.Finish(job, pixels, remember: false);
                SetEffectPreview((image, area, true));
                NeedsDisplay = true;
            }
            if (_queuedJob is { } next && _image?.Effects is { } current)
            {
                _queuedJob = null;
                StartPreview(current, next);
            }
        });
    }

    private void SetEffectPreview((CGImage Image, CGRect Area, bool Owned)? preview)
    {
        if (_effectPreview is { Owned: true } old) old.Image.Dispose();
        _effectPreview = preview;
    }

    private void ResetEffectPreview()
    {
        _previewGeneration++;
        SetEffectPreview(null);
        _queuedJob = null;
        _latestJob = null;
    }

    /// <summary>실수로 클릭만 한 도형·선·효과는 만들지 않는다 (펜 점 하나는 점으로 남긴다).</summary>
    private static bool IsTooSmall(Annotation a) => a switch
    {
        ShapeAnnotation s => s.Rect.Width < 1 && s.Rect.Height < 1,
        LineAnnotation l => Math.Abs(l.End.X - l.Start.X) < 1 && Math.Abs(l.End.Y - l.Start.Y) < 1,
        MosaicAnnotation or BlurAnnotation => a.Bounds.Width < 1 || a.Bounds.Height < 1,
        _ => false,
    };

    private PointD ClampToImage(PointD p) => _document is null
        ? p
        : new PointD(Math.Clamp(p.X, 0, _document.ImageWidth), Math.Clamp(p.Y, 0, _document.ImageHeight));

    private RectD ClampRect(RectD r) => _document is null ? r : r.ClampTo(_document.ImageWidth, _document.ImageHeight);

    // ---- 그리기 ----

    private void OnDocumentChanged()
    {
        // 자르기 도구에서 실행 취소·다시 실행하면 표시 중인 영역도 문서의 자른 영역을 따라간다.
        if (_tool == EditorTool.Crop && !_croppingDrag) _pendingCrop = CurrentCropOrWhole();
        NeedsDisplay = true;
        RaiseViewChangedIfNeeded(force: false);
    }

    private void RaiseViewChangedIfNeeded(bool force)
    {
        var view = View;
        if (!force && view == _lastView) return;
        _lastView = view;
        ViewChanged?.Invoke();
    }

    private static CGRect R(RectD r) => new(r.X, r.Y, r.Width, r.Height);

    public override void DrawRect(CGRect dirtyRect)
    {
        var ctx = NSGraphicsContext.CurrentContext?.CGContext;
        if (ctx is null || _document is null || _image is null) return;

        var view = View;
        ctx.SaveState();
        ctx.ClipToRect(Bounds);
        ctx.ScaleCTM(N(Scale), N(Scale));
        ctx.TranslateCTM(N(-view.X), N(-view.Y));
        // 확대해서 볼 때는 픽셀이 또렷하게, 줄여서 볼 때는 글자가 깨지지 않게 부드럽게
        ctx.InterpolationQuality = Zoom >= 1 ? CGInterpolationQuality.None : CGInterpolationQuality.High;
        DrawImageFlipped(ctx, new CGRect(0, 0, _image.Width, _image.Height), _image.Image);

        foreach (var a in _document.Annotations)
        {
            if (a.Id == _hiddenId || _erased.Contains(a.Id) || (_moving && a.Id == SelectedId)) continue;
            AnnotationDrawing.Draw(ctx, a, _image.Effects);
        }
        if (_moving && SelectedId is { } movingId && _document.Find(movingId) is { } moving)
            AnnotationDrawing.DrawMoving(ctx, moving, _moveOffset.X, _moveOffset.Y, _image.Effects);

        var thin = 1 / Scale;
        if (_preview is MosaicAnnotation or BlurAnnotation)
        {
            var rect = R(_preview.Bounds);
            if (_effectPreview is { } fx)
            {
                // 계산이 조금 늦어 이전 영역의 결과일 수 있으니 지금 영역 안만 보여 준다.
                ctx.SaveState();
                ctx.ClipToRect(rect);
                DrawImageFlipped(ctx, fx.Area, fx.Image);
                ctx.RestoreState();
            }
            StrokeDashed(ctx, rect, SelectionColor, thin);
        }
        else if (_preview is not null)
        {
            AnnotationDrawing.Draw(ctx, _preview, _image.Effects);
        }

        if (SelectedId is { } id && _document.Find(id) is { } selected)
        {
            var b = (_moving ? selected.Offset(_moveOffset.X, _moveOffset.Y) : selected).Bounds.Inflate(3 / Scale);
            StrokeDashed(ctx, R(b), SelectionColor, thin);
        }

        var crop = Tool == EditorTool.Crop ? _pendingCrop : null;
        if (crop is { } c)
        {
            ctx.AddRect(new CGRect(0, 0, _document.ImageWidth, _document.ImageHeight));
            ctx.AddRect(R(c));
            ctx.SetFillColor(CropDim.CGColor);
            ctx.EOFillPath();
            StrokeDashed(ctx, R(c), NSColor.White, thin);
        }
        ctx.RestoreState();

        // 손잡이·크기 표시는 화면 크기(포인트)로 그린다.
        if (crop is { } g) DrawCropGrips(ctx, g);
    }

    private static void StrokeDashed(CGContext ctx, CGRect rect, NSColor color, double width)
    {
        ctx.SaveState();
        ctx.SetStrokeColor(color.CGColor);
        ctx.SetLineWidth(N(width));
        ctx.SetLineDash(0, [N(width * 4), N(width * 3)]);
        ctx.StrokeRect(rect);
        ctx.RestoreState();
    }

    private void DrawCropGrips(CGContext ctx, RectD crop)
    {
        var topLeft = ToView(new PointD(crop.X, crop.Y));
        var bottomRight = ToView(new PointD(crop.Right, crop.Bottom));
        double l = topLeft.X, t = topLeft.Y, r = bottomRight.X, b = bottomRight.Y;
        double cx = (l + r) / 2, cy = (t + b) / 2;
        var half = GripSizePt / 2;
        ctx.SaveState();
        ctx.SetLineWidth(1);
        foreach (var (x, y) in new[] { (l, t), (cx, t), (r, t), (r, cy), (r, b), (cx, b), (l, b), (l, cy) })
        {
            var box = new CGRect(x - half, y - half, GripSizePt, GripSizePt);
            ctx.SetFillColor(NSColor.White.CGColor);
            ctx.FillRect(box);
            ctx.SetStrokeColor(Color(0xFF202020).CGColor);
            ctx.StrokeRect(box);
        }
        ctx.RestoreState();

        using var label = new NSAttributedString($"{crop.Width:0} × {crop.Height:0}",
            new NSStringAttributes { Font = NSFont.SystemFontOfSize(12), ForegroundColor = NSColor.White });
        var size = label.Size;
        var labelY = t - size.Height - 8 >= 0 ? t - size.Height - 8 : t + 8; // 위에 자리가 없으면 안쪽에
        var boxRect = new CGRect(l + 6, labelY, size.Width + 10, size.Height + 2);
        LabelBack.SetFill();
        NSBezierPath.FromRoundedRect(boxRect, 3, 3).Fill();
        label.DrawAtPoint(new CGPoint(boxRect.X + 5, boxRect.Y + 1));
    }
}
