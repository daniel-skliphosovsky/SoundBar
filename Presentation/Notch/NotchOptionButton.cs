using ObjCRuntime;
using SoundBar.Presentation.Effects;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Notch;

[Register(nameof(NotchOptionButton))]
internal sealed class NotchOptionButton : NSButton
{
    private static readonly nfloat SwatchRadius = 5.5f;
    private static readonly nfloat SymbolPointSize = 11;
    private static readonly nfloat DisabledFillAlpha = 0.04f;
    private static readonly nfloat DisabledStrokeAlpha = 0.08f;
    private static readonly nfloat DisabledContentAlpha = 0.3f;

    private readonly bool _isColorSwatch;
    private string _symbolName = string.Empty;
    private SoundEffectGradient? _swatchGradient;
    private NSTrackingArea? _trackingArea;
    private bool _hovered;
    private bool _pressed;

    public NotchOptionButton(bool isColorSwatch, CGSize size)
        : base(new CGRect(CGPoint.Empty, size))
    {
        _isColorSwatch = isColorSwatch;
        Bordered = false;
        Title = string.Empty;
        Image = null;
        WantsLayer = false;
        FocusRingType = NSFocusRingType.None;
        Target = this;
        Action = new Selector(nameof(OnPressed));
    }

    public event Action? Pressed;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public void SetSymbol(string symbolName, string accessibleLabel)
    {
        _symbolName = symbolName;
        UpdateAccessibility(accessibleLabel);
    }

    public void SetGradient(SoundEffectGradient gradient, string accessibleLabel)
    {
        _swatchGradient = gradient;
        UpdateAccessibility(accessibleLabel);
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
        bool enabled = Enabled;
        bool hovered = enabled && _hovered;
        bool pressed = enabled && _pressed;
        CGRect bounds = new(0.5f, 0.5f, Bounds.Width - 1, Bounds.Height - 1);
        NSBezierPath circle = NSBezierPath.FromOvalInRect(bounds);

        NSColor fill = !enabled
            ? AppColors.White(DisabledFillAlpha)
            : pressed
                ? AppColors.White(0.22f)
                : hovered
                    ? AppColors.White(0.15f)
                    : AppColors.White(0.07f);
        fill.SetFill();
        circle.Fill();

        (enabled ? AppColors.White(0.14f) : AppColors.White(DisabledStrokeAlpha)).SetStroke();
        circle.LineWidth = 0.8f;
        circle.Stroke();

        if (_isColorSwatch)
        {
            DrawSwatch(enabled);
            return;
        }

        NSColor symbolColor = enabled ? AppColors.TextPrimary : AppColors.TextDisabled;
        NSImage? symbol = IconFactory.CreateTintedSymbol(
            _symbolName,
            SymbolPointSize,
            NSFontWeight.Semibold,
            symbolColor);
        if (symbol is null)
            return;

        nfloat glyphSize = SymbolPointSize + 4;
        symbol.Draw(new CGRect(
            (Bounds.Width - glyphSize) / 2,
            (Bounds.Height - glyphSize) / 2,
            glyphSize,
            glyphSize));
    }

    private void DrawSwatch(bool enabled)
    {
        nfloat centerX = Bounds.Width / 2;
        nfloat centerY = Bounds.Height / 2;
        CGRect swatchRect = new(
            centerX - SwatchRadius,
            centerY - SwatchRadius,
            SwatchRadius * 2,
            SwatchRadius * 2);
        NSBezierPath swatchPath = NSBezierPath.FromOvalInRect(swatchRect);
        NSGraphicsContext? swatchContext = NSGraphicsContext.CurrentContext;
        swatchContext?.SaveGraphicsState();
        swatchPath.AddClip();
        _swatchGradient?.Gradient.DrawInRect(swatchRect, 0);

        if (!enabled)
        {
            AppColors.White(DisabledContentAlpha).SetFill();
            swatchPath.Fill();
        }

        swatchContext?.RestoreGraphicsState();

        AppColors.White(enabled ? 0.28f : 0.12f).SetStroke();
        swatchPath.LineWidth = 1;
        swatchPath.Stroke();
    }

    private void UpdateAccessibility(string accessibleLabel)
    {
        ((NSView)this).AccessibilityLabel = accessibleLabel;
        ToolTip = accessibleLabel;
        NeedsDisplay = true;
    }

    [Export(nameof(OnPressed))]
    private void OnPressed()
    {
        if (Enabled)
            Pressed?.Invoke();
    }
}
