using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(SeekBarView))]
internal sealed class SeekBarView : NSView
{
    private static readonly nfloat TrackHeight = 4;
    private static readonly nfloat KnobRadius = 5;
    private static readonly nfloat KnobHoverRadius = 6;
    private static readonly nfloat SideInset = 6;

    private NSTrackingArea? _trackingArea;
    private bool _hovered;
    private bool _dragging;
    private double _dragProgress;
    private double _progress;
    private bool _isEnabled;

    public SeekBarView(CGRect frame, string? accessibilityLabel = null)
        : base(frame)
    {
        ((NSView)this).AccessibilityLabel = accessibilityLabel ?? UiText.Seek;
    }

    public event Action<double>? SeekRequested;

    public double Progress
    {
        get => _progress;
        set
        {
            double clamped = Math.Clamp(value, 0, 1);
            if (Math.Abs(_progress - clamped) < 0.0001)
                return;

            _progress = clamped;
            NeedsDisplay = true;
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
                return;

            _isEnabled = value;
            if (!value)
                _dragging = false;

            NeedsDisplay = true;
        }
    }

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();

        if (_trackingArea is not null)
            RemoveTrackingArea(_trackingArea);

        _trackingArea = new NSTrackingArea(
            Bounds,
            NSTrackingAreaOptions.MouseEnteredAndExited | NSTrackingAreaOptions.ActiveAlways | NSTrackingAreaOptions.InVisibleRect,
            this,
            null);
        AddTrackingArea(_trackingArea);
    }

    public override void MouseEntered(NSEvent theEvent)
    {
        _hovered = true;
        NeedsDisplay = true;
    }

    public override void MouseExited(NSEvent theEvent)
    {
        _hovered = false;
        NeedsDisplay = true;
    }

    public override void MouseDown(NSEvent theEvent)
    {
        if (!_isEnabled)
            return;

        _dragging = true;
        UpdateDragProgress(theEvent);
    }

    public override void MouseDragged(NSEvent theEvent)
    {
        if (!_dragging)
            return;

        UpdateDragProgress(theEvent);
    }

    public override void MouseUp(NSEvent theEvent)
    {
        if (!_dragging)
            return;

        UpdateDragProgress(theEvent);
        _dragging = false;
        double finalProgress = _dragProgress;
        NeedsDisplay = true;
        SeekRequested?.Invoke(finalProgress);
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect bounds = Bounds;
        nfloat progress = (nfloat)Math.Clamp(_dragging ? _dragProgress : _progress, 0, 1);
        double trackWidth = Math.Max(0, bounds.Width - SideInset * 2);
        CGRect trackRect = new CGRect(
            SideInset,
            (bounds.Height - TrackHeight) / 2,
            trackWidth,
            TrackHeight);

        NSBezierPath trackPath = NSBezierPath.FromRoundedRect(
            trackRect,
            TrackHeight / 2,
            TrackHeight / 2);
        (IsEnabled ? AppColors.Track : AppColors.TrackDisabled).SetFill();
        trackPath.Fill();

        if (progress > 0)
        {
            CGRect fillRect = new CGRect(
                trackRect.X,
                trackRect.Y,
                trackRect.Width * progress,
                trackRect.Height);
            NSBezierPath fillPath = NSBezierPath.FromRoundedRect(
                fillRect,
                TrackHeight / 2,
                TrackHeight / 2);
            AppColors.Highlight.SetFill();
            fillPath.Fill();
        }

        if (!IsEnabled)
            return;

        nfloat knobRadius = _hovered || _dragging ? KnobHoverRadius : KnobRadius;
        nfloat knobCenterX = trackRect.X + trackRect.Width * progress;
        nfloat knobCenterY = bounds.Height / 2;
        CGRect knobRect = new CGRect(
            knobCenterX - knobRadius,
            knobCenterY - knobRadius,
            knobRadius * 2,
            knobRadius * 2);

        NSBezierPath knobPath = NSBezierPath.FromOvalInRect(knobRect);
        AppColors.Knob.SetFill();
        knobPath.Fill();
        AppColors.KnobStroke.SetStroke();
        knobPath.LineWidth = 1;
        knobPath.Stroke();
    }

    private void UpdateDragProgress(NSEvent theEvent)
    {
        CGPoint location = ConvertPointFromView(theEvent.LocationInWindow, null);
        double trackWidth = Math.Max(1, Bounds.Width - SideInset * 2);
        double progress = (location.X - SideInset) / trackWidth;
        _dragProgress = Math.Clamp(progress, 0, 1);
        NeedsDisplay = true;
    }
}
