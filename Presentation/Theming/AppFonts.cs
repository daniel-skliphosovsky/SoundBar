namespace SoundBar.Presentation.Theming;

internal static class AppFonts
{
    public static readonly NSFont TrackTitle = System(17, NSFontWeight.Semibold);
    public static readonly NSFont TrackSubtitle = System(13, NSFontWeight.Regular);
    public static readonly NSFont NotchTitle = System(15, NSFontWeight.Semibold);
    public static readonly NSFont NotchSubtitle = System(12, NSFontWeight.Regular);
    public static readonly NSFont Time = MonospacedDigits(11);

    public static NSFont System(nfloat size, nfloat weight) =>
        NSFont.SystemFontOfSize(size, weight)!;

    public static NSFont MonospacedDigits(nfloat size) =>
        NSFont.MonospacedDigitSystemFontOfSize(size, NSFontWeight.Medium)!;
}
