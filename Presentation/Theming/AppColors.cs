namespace SoundBar.Presentation.Theming;

public static class AppColors
{
    private static readonly NSColor NormalNotchBackground = NSColor.Black;
    private static readonly NSColor NormalSurface = White(0.07f);
    private static readonly NSColor WinterSurface = Color(145, 205, 250, 0.055f);
    private static readonly NSColor NormalSurfaceHover = White(0.13f);
    private static readonly NSColor WinterSurfaceHover = Color(145, 205, 250, 0.11f);
    private static readonly NSColor NormalSurfacePressed = White(0.04f);
    private static readonly NSColor WinterSurfacePressed = Color(110, 175, 230, 0.085f);
    private static readonly NSColor NormalSurfaceDisabled = White(0.04f);
    private static readonly NSColor WinterSurfaceDisabled = Color(145, 205, 250, 0.028f);
    private static readonly NSColor NormalBorder = White(0.09f);
    private static readonly NSColor WinterBorder = Color(80, 140, 190, 0.35f);
    private static readonly NSColor NormalBorderStrong = White(0.16f);
    private static readonly NSColor WinterBorderStrong = Color(130, 200, 245, 0.5f);
    private static readonly NSColor NormalControlPrimary = Color(242, 242, 245);
    private static readonly NSColor WinterControlPrimary = Color(205, 235, 255);
    private static readonly NSColor NormalControlPrimaryHover = Color(255, 255, 255);
    private static readonly NSColor WinterControlPrimaryHover = Color(230, 246, 255);
    private static readonly NSColor NormalControlPrimaryPressed = Color(208, 208, 214);
    private static readonly NSColor WinterControlPrimaryPressed = Color(160, 210, 245);
    private static readonly NSColor NormalControlStroke = White(0.22f);
    private static readonly NSColor WinterControlStroke = Color(180, 222, 250, 0.55f);
    private static readonly NSColor NormalHighlight = Color(245, 245, 247);
    private static readonly NSColor WinterHighlight = Color(158, 220, 255);
    private static readonly NSColor NormalArtworkBackdropTop = Color(62, 62, 66);
    private static readonly NSColor WinterArtworkBackdropTop = Color(43, 73, 104);
    private static readonly NSColor NormalArtworkBackdropBottom = Color(34, 34, 37);
    private static readonly NSColor WinterArtworkBackdropBottom = Color(18, 38, 58);
    private static readonly NSColor NormalTrack = White(0.14f);
    private static readonly NSColor WinterTrack = Color(145, 205, 250, 0.12f);
    private static readonly NSColor NormalTrackDisabled = White(0.07f);
    private static readonly NSColor WinterTrackDisabled = Color(145, 205, 250, 0.045f);
    private static readonly NSColor NormalKnob = Color(245, 245, 247);
    private static readonly NSColor WinterKnob = Color(205, 238, 255);
    private static readonly NSColor NormalHoverBackground = White(0.09f);
    private static readonly NSColor WinterHoverBackground = Color(145, 205, 250, 0.07f);
    private static readonly NSColor NormalPressedBackground = White(0.05f);
    private static readonly NSColor WinterPressedBackground = Color(145, 205, 250, 0.05f);
    private static readonly NSColor NormalScrollbarTrack = White(0.06f);
    private static readonly NSColor WinterScrollbarTrack = Color(145, 205, 250, 0.08f);
    private static readonly NSColor NormalScrollbarThumb = White(0.28f);
    private static readonly NSColor WinterScrollbarThumb = Color(180, 225, 255, 0.38f);
    private static readonly NSColor NormalScrollbarThumbHover = White(0.46f);
    private static readonly NSColor WinterScrollbarThumbHover = Color(205, 235, 255, 0.62f);

    public static bool WinterMode { get; set; }

    public static NSColor NotchBackground => NormalNotchBackground;
    public static NSColor Surface => WinterMode ? WinterSurface : NormalSurface;
    public static NSColor SurfaceHover => WinterMode ? WinterSurfaceHover : NormalSurfaceHover;
    public static NSColor SurfacePressed => WinterMode ? WinterSurfacePressed : NormalSurfacePressed;
    public static NSColor SurfaceDisabled => WinterMode ? WinterSurfaceDisabled : NormalSurfaceDisabled;
    public static NSColor Border => WinterMode ? WinterBorder : NormalBorder;
    public static NSColor BorderStrong => WinterMode ? WinterBorderStrong : NormalBorderStrong;

    public static readonly NSColor TextPrimary = Color(245, 245, 247);
    public static readonly NSColor TextSecondary = Color(174, 174, 178);
    public static readonly NSColor TextDisabled = Color(120, 120, 124, 0.55f);
    public static readonly NSColor DarkGlyph = Color(24, 24, 26);

    public static NSColor ControlPrimary => WinterMode ? WinterControlPrimary : NormalControlPrimary;
    public static NSColor ControlPrimaryHover => WinterMode ? WinterControlPrimaryHover : NormalControlPrimaryHover;
    public static NSColor ControlPrimaryPressed => WinterMode ? WinterControlPrimaryPressed : NormalControlPrimaryPressed;
    public static NSColor ControlStroke => WinterMode ? WinterControlStroke : NormalControlStroke;
    public static readonly NSColor IconPrimary = WithAlpha(TextPrimary, 0.86f);
    public static NSColor Highlight => WinterMode ? WinterHighlight : NormalHighlight;
    public static readonly NSColor KnobStroke = WithAlpha(NSColor.Black, 0.28f);

    public static NSColor ArtworkBackdropTop => WinterMode ? WinterArtworkBackdropTop : NormalArtworkBackdropTop;
    public static NSColor ArtworkBackdropBottom => WinterMode ? WinterArtworkBackdropBottom : NormalArtworkBackdropBottom;
    public static NSColor Track => WinterMode ? WinterTrack : NormalTrack;
    public static NSColor TrackDisabled => WinterMode ? WinterTrackDisabled : NormalTrackDisabled;
    public static NSColor Knob => WinterMode ? WinterKnob : NormalKnob;
    public static NSColor HoverBackground => WinterMode ? WinterHoverBackground : NormalHoverBackground;
    public static NSColor PressedBackground => WinterMode ? WinterPressedBackground : NormalPressedBackground;
    public static NSColor ScrollbarTrack => WinterMode ? WinterScrollbarTrack : NormalScrollbarTrack;
    public static NSColor ScrollbarThumb => WinterMode ? WinterScrollbarThumb : NormalScrollbarThumb;
    public static NSColor ScrollbarThumbHover => WinterMode ? WinterScrollbarThumbHover : NormalScrollbarThumbHover;

    public static readonly NSColor Snow = Color(222, 240, 255);
    public static readonly NSColor WinterPanelTop = Color(145, 205, 250, 0.055f);
    public static readonly NSColor WinterPanelBottom = Color(105, 175, 230, 0.04f);

    public static NSColor Color(byte red, byte green, byte blue) =>
        Color(red, green, blue, 1f);

    public static NSColor Color(byte red, byte green, byte blue, nfloat alpha) =>
        NSColor.FromRgba(red / 255f, green / 255f, blue / 255f, alpha)!;

    public static NSColor White(nfloat alpha) =>
        NSColor.FromWhite(1f, alpha)!;

    public static NSColor WithAlpha(NSColor color, nfloat alpha) =>
        color.ColorWithAlphaComponent(alpha)!;
}
