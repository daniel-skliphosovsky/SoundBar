namespace SoundBar.Presentation.Theming;

public static class AppColors
{
    public static readonly NSColor NotchBackground = NSColor.Black;
    public static readonly NSColor Surface = White(0.07f);
    public static readonly NSColor SurfaceHover = White(0.13f);
    public static readonly NSColor SurfacePressed = White(0.04f);
    public static readonly NSColor SurfaceDisabled = White(0.04f);
    public static readonly NSColor Border = White(0.09f);
    public static readonly NSColor BorderStrong = White(0.16f);

    public static readonly NSColor TextPrimary = Color(245, 245, 247);
    public static readonly NSColor TextSecondary = Color(174, 174, 178);
    public static readonly NSColor TextDisabled = Color(120, 120, 124, 0.55f);
    public static readonly NSColor DarkGlyph = Color(24, 24, 26);

    public static readonly NSColor ControlPrimary = Color(242, 242, 245);
    public static readonly NSColor ControlPrimaryHover = Color(255, 255, 255);
    public static readonly NSColor ControlPrimaryPressed = Color(208, 208, 214);
    public static readonly NSColor ControlStroke = White(0.22f);
    public static readonly NSColor IconPrimary = WithAlpha(TextPrimary, 0.86f);
    public static readonly NSColor Highlight = Color(245, 245, 247);
    public static readonly NSColor KnobStroke = WithAlpha(NSColor.Black, 0.28f);

    public static readonly NSColor ArtworkBackdropTop = Color(62, 62, 66);
    public static readonly NSColor ArtworkBackdropBottom = Color(34, 34, 37);
    public static readonly NSColor Track = White(0.14f);
    public static readonly NSColor TrackDisabled = White(0.07f);
    public static readonly NSColor Knob = Color(245, 245, 247);
    public static readonly NSColor HoverBackground = White(0.09f);
    public static readonly NSColor PressedBackground = White(0.05f);

    public static NSColor Color(byte red, byte green, byte blue) =>
        Color(red, green, blue, 1f);

    public static NSColor Color(byte red, byte green, byte blue, nfloat alpha) =>
        NSColor.FromRgba(red / 255f, green / 255f, blue / 255f, alpha)!;

    public static NSColor White(nfloat alpha) =>
        NSColor.FromWhite(1f, alpha)!;

    public static NSColor WithAlpha(NSColor color, nfloat alpha) =>
        color.ColorWithAlphaComponent(alpha)!;
}
