using ObjCRuntime;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Library;

[Register(nameof(LibraryTextButton))]
internal sealed class LibraryTextButton : NSButton
{
    private static readonly nfloat CornerRadius = 8;
    private static readonly nfloat SymbolSize = 10;
    private static readonly nfloat TextHeight = 16;

    private readonly nfloat _symbolReserve;
    private NSTrackingArea? _trackingArea;
    private bool _hovered;
    private bool _pressed;

    public LibraryTextButton(
        string symbolName,
        string title,
        string accessibilityLabel,
        CGSize size)
        : base(new CGRect(CGPoint.Empty, size))
    {
        SymbolName = symbolName;
        ButtonTitle = title;
        _symbolReserve = 22;

        Bordered = false;
        Title = string.Empty;
        Image = null;
        WantsLayer = false;
        FocusRingType = NSFocusRingType.None;
        Target = this;
        Action = new Selector(nameof(OnPressed));
        ((NSView)this).AccessibilityLabel = accessibilityLabel;
        ToolTip = accessibilityLabel;
    }

    public string SymbolName { get; }

    public string ButtonTitle { get; }

    public event Action? Pressed;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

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
        if (!Enabled)
            return;

        _pressed = true;
        NeedsDisplay = true;
        base.MouseDown(theEvent);
        _pressed = false;
        NeedsDisplay = true;
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect rect = new(0.5f, 0.5f, Bounds.Width - 1, Bounds.Height - 1);
        NSColor fill = !Enabled
            ? AppColors.SurfaceDisabled
            : _pressed
                ? AppColors.SurfacePressed
                : _hovered
                    ? AppColors.SurfaceHover
                    : AppColors.Surface;
        LibraryDraw.DrawRoundedRect(
            rect,
            CornerRadius,
            fill,
            Enabled ? AppColors.Border : AppColors.Border);

        NSColor tint = Enabled
            ? (_hovered ? AppColors.TextPrimary : AppColors.TextSecondary)
            : AppColors.TextDisabled;
        CGRect symbolRect = new(10, 0, SymbolSize, Bounds.Height);
        LibraryDraw.DrawSymbol(SymbolName, symbolRect, SymbolSize, tint);
        LibraryDraw.DrawText(
            ButtonTitle,
            new CGRect(10 + _symbolReserve - SymbolSize / 2, (Bounds.Height - TextHeight) / 2, Bounds.Width - _symbolReserve - 10, TextHeight),
            AppFonts.SettingsItem,
            tint);
    }

    [Export(nameof(OnPressed))]
    private void OnPressed()
    {
        if (Enabled)
            Pressed?.Invoke();
    }
}
