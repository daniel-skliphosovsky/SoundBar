using SoundBar.Presentation.Library;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(PlaylistPickerView))]
internal sealed class PlaylistPickerView : NSView
{
    private static readonly nfloat CornerRadius = 8;
    private static readonly nfloat SidePadding = 10;
    private static readonly nfloat ChevronSize = 12;

    private string _title = UiText.AllTracks;
    private NSTrackingArea? _trackingArea;
    private bool _hovered;
    private bool _pressed;

    public PlaylistPickerView(CGRect frame)
        : base(frame)
    {
        ((NSView)this).AccessibilityLabel = UiText.Playlist;
    }

    public event Action<CGPoint>? Clicked;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public void Apply(string title)
    {
        if (_title == title)
            return;

        _title = title;
        ((NSView)this).AccessibilityLabel = $"{UiText.Playlist}: {title}";
        NeedsDisplay = true;
    }

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();

        if (_trackingArea is not null)
            RemoveTrackingArea(_trackingArea);

        _trackingArea = new NSTrackingArea(
            Bounds,
            NSTrackingAreaOptions.MouseEnteredAndExited
                | NSTrackingAreaOptions.ActiveAlways
                | NSTrackingAreaOptions.InVisibleRect,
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
        _pressed = false;
        NeedsDisplay = true;
    }

    public override void MouseDown(NSEvent theEvent)
    {
        _pressed = true;
        NeedsDisplay = true;
        CGPoint point = ConvertPointFromView(theEvent.LocationInWindow, null);
        Clicked?.Invoke(point);
        _pressed = false;
        NeedsDisplay = true;
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect rect = new(0.5f, 0.5f, Bounds.Width - 1, Bounds.Height - 1);
        NSColor fill = _pressed
            ? AppColors.SurfacePressed
            : _hovered
                ? AppColors.SurfaceHover
                : AppColors.Surface;
        LibraryDraw.DrawRoundedRect(
            rect,
            CornerRadius,
            fill,
            _hovered ? AppColors.BorderStrong : AppColors.Border);

        nfloat chevronArea = SidePadding + ChevronSize + 8;
        LibraryDraw.DrawText(
            _title,
            new CGRect(SidePadding, 0, Bounds.Width - chevronArea - SidePadding, Bounds.Height),
            AppFonts.PickerTitle,
            _hovered ? AppColors.TextPrimary : AppColors.TextSecondary);

        LibraryDraw.DrawSymbol(
            AppSymbols.ChevronDown,
            new CGRect(Bounds.Width - SidePadding - ChevronSize - 2, 0, ChevronSize + 4, Bounds.Height),
            ChevronSize,
            _hovered ? AppColors.TextPrimary : AppColors.TextSecondary);
    }
}
