using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

internal static class PlayerButtonRenderer
{
    private static readonly nfloat HoverCornerRadius = 9;
    private static readonly nfloat CircleInset = 1f;
    private static readonly nfloat PrimaryCircleInset = 1.5f;
    private static readonly nfloat StrokeWidth = 1;

    public static void Draw(
        CGRect bounds,
        PlayerButtonStyle style,
        string symbolName,
        nfloat symbolSize,
        bool enabled,
        bool hovered,
        bool pressed)
    {
        bool isHovered = enabled && hovered;
        bool isPressed = enabled && pressed;

        switch (style)
        {
            case PlayerButtonStyle.Plain:
                DrawPlain(bounds, symbolName, symbolSize, isHovered, isPressed, enabled);
                break;

            case PlayerButtonStyle.Circle:
                DrawCircle(bounds, symbolName, symbolSize, isHovered, isPressed, enabled);
                break;

            case PlayerButtonStyle.PrimaryCircle:
                DrawPrimaryCircle(bounds, symbolName, symbolSize, isHovered, isPressed, enabled);
                break;

            case PlayerButtonStyle.FilledCircle:
                DrawFilledCircle(bounds, symbolName, symbolSize, isHovered, isPressed, enabled);
                break;
        }
    }

    private static void DrawPlain(
        CGRect bounds,
        string symbolName,
        nfloat symbolSize,
        bool hovered,
        bool pressed,
        bool enabled)
    {
        if (hovered)
        {
            (pressed ? AppColors.PressedBackground : AppColors.HoverBackground).SetFill();
            NSBezierPath.FromRoundedRect(bounds, HoverCornerRadius, HoverCornerRadius).Fill();
        }

        NSColor tint = enabled ? AppColors.TextSecondary : AppColors.TextDisabled;
        if (hovered)
            tint = AppColors.TextPrimary;

        DrawSymbol(bounds, symbolName, symbolSize, tint);
    }

    private static void DrawCircle(
        CGRect bounds,
        string symbolName,
        nfloat symbolSize,
        bool hovered,
        bool pressed,
        bool enabled)
    {
        CGRect rect = InsetCircle(bounds, CircleInset);
        NSBezierPath path = NSBezierPath.FromOvalInRect(rect);

        NSColor fill = !enabled
            ? AppColors.SurfaceDisabled
            : pressed
                ? AppColors.SurfacePressed
                : hovered
                    ? AppColors.SurfaceHover
                    : AppColors.Surface;
        fill.SetFill();
        path.Fill();

        (enabled ? AppColors.Border : AppColors.SurfaceDisabled).SetStroke();
        path.LineWidth = StrokeWidth;
        path.Stroke();

        NSColor tint = enabled
            ? (hovered ? AppColors.TextPrimary : AppColors.IconPrimary)
            : AppColors.TextDisabled;
        DrawSymbol(bounds, symbolName, symbolSize, tint);
    }

    private static void DrawPrimaryCircle(
        CGRect bounds,
        string symbolName,
        nfloat symbolSize,
        bool hovered,
        bool pressed,
        bool enabled)
    {
        CGRect rect = InsetCircle(bounds, PrimaryCircleInset);
        NSBezierPath path = NSBezierPath.FromOvalInRect(rect);

        if (enabled)
        {
            DrawPrimarySurface(path, hovered, pressed);
            AppColors.ControlStroke.SetStroke();
            path.LineWidth = StrokeWidth;
            path.Stroke();
        }
        else
        {
            AppColors.SurfaceDisabled.SetFill();
            path.Fill();
            AppColors.SurfaceDisabled.SetStroke();
            path.LineWidth = StrokeWidth;
            path.Stroke();
        }

        NSColor tint = enabled ? AppColors.DarkGlyph : AppColors.TextDisabled;
        DrawSymbol(bounds, symbolName, symbolSize, tint);
    }

    private static void DrawFilledCircle(
        CGRect bounds,
        string symbolName,
        nfloat symbolSize,
        bool hovered,
        bool pressed,
        bool enabled)
    {
        CGRect rect = InsetCircle(bounds, CircleInset);
        NSBezierPath path = NSBezierPath.FromOvalInRect(rect);
        NSColor fill = !enabled
            ? AppColors.SurfaceDisabled
            : pressed
                ? AppColors.White(0.12f)
                : hovered
                    ? AppColors.White(0.28f)
                    : AppColors.White(0.2f);
        fill.SetFill();
        path.Fill();

        NSColor tint = enabled ? AppColors.TextPrimary : AppColors.TextDisabled;
        DrawSymbol(bounds, symbolName, symbolSize, tint);
    }

    private static void DrawPrimarySurface(
        NSBezierPath path,
        bool hovered,
        bool pressed)
    {
        NSColor fill = pressed
            ? AppColors.ControlPrimaryPressed
            : hovered
                ? AppColors.ControlPrimaryHover
                : AppColors.ControlPrimary;
        fill.SetFill();
        path.Fill();
    }

    private static void DrawSymbol(
        CGRect bounds,
        string symbolName,
        nfloat symbolSize,
        NSColor tint)
    {
        NSImage? image = IconFactory.CreateTintedSymbol(
            symbolName,
            symbolSize,
            NSFontWeight.Semibold,
            tint);
        if (image is null)
            return;

        CGRect iconRect = new(
            (bounds.Width - symbolSize) / 2,
            (bounds.Height - symbolSize) / 2,
            symbolSize,
            symbolSize);
        image.Draw(iconRect);
    }

    private static CGRect InsetCircle(CGRect bounds, nfloat inset) =>
        new(
            inset,
            inset,
            bounds.Width - inset * 2,
            bounds.Height - inset * 2);
}
