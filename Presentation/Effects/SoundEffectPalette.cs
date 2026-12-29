namespace SoundBar.Presentation.Effects;

internal static class SoundEffectPalette
{
    private static readonly SoundEffectGradient White = new((245, 245, 247), (165, 172, 194));
    private static readonly SoundEffectGradient Cyan = new((0, 225, 255), (45, 115, 255));
    private static readonly SoundEffectGradient Violet = new((175, 120, 255), (255, 85, 205));
    private static readonly SoundEffectGradient Pink = new((255, 95, 180), (255, 150, 105));
    private static readonly SoundEffectGradient Orange = new((255, 190, 70), (255, 80, 60));
    private static readonly SoundEffectGradient Green = new((90, 245, 160), (0, 185, 220));
    private static readonly SoundEffectGradient Sunset = new(
        (255, 165, 70),
        (255, 75, 140),
        (145, 85, 255));
    private static readonly SoundEffectGradient Ocean = new(
        (0, 235, 220),
        (0, 125, 255),
        (115, 75, 255));

    public static SoundEffectGradient Resolve(SoundEffectColor color) => color switch
    {
        SoundEffectColor.Cyan => Cyan,
        SoundEffectColor.Violet => Violet,
        SoundEffectColor.Pink => Pink,
        SoundEffectColor.Orange => Orange,
        SoundEffectColor.Green => Green,
        SoundEffectColor.Sunset => Sunset,
        SoundEffectColor.Ocean => Ocean,
        _ => White
    };
}
