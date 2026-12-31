using ObjCRuntime;

namespace SoundBar.Presentation.Player;

internal enum PlayerButtonStyle
{
    Plain,
    Circle,
    PrimaryCircle,
    FilledCircle
}

[Register(nameof(PlayerButton))]
internal sealed class PlayerButton : NSButton
{
    private readonly PlayerButtonStyle _style;
    private string _symbolName;
    private readonly nfloat _symbolSize;
    private NSTrackingArea? _trackingArea;
    private bool _hovered;
    private bool _pressed;

    public PlayerButton(
        PlayerButtonStyle style,
        string symbolName,
        nfloat symbolSize,
        string accessibilityLabel,
        CGSize size)
        : base(new CGRect(CGPoint.Empty, size))
    {
        _style = style;
        _symbolName = symbolName;
        _symbolSize = symbolSize;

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

    public event Action? Pressed;

    public void SetSymbol(string symbolName, string? accessibilityLabel = null)
    {
        if (_symbolName == symbolName && accessibilityLabel is null)
            return;

        _symbolName = symbolName;
        if (accessibilityLabel is not null)
        {
            ((NSView)this).AccessibilityLabel = accessibilityLabel;
            ToolTip = accessibilityLabel;
        }

        NeedsDisplay = true;
    }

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

    public override void DrawRect(CGRect dirtyRect) =>
        PlayerButtonRenderer.Draw(
            Bounds,
            _style,
            _symbolName,
            _symbolSize,
            Enabled,
            _hovered,
            _pressed);

    [Export(nameof(OnPressed))]
    private void OnPressed()
    {
        if (Enabled)
            Pressed?.Invoke();
    }
}
