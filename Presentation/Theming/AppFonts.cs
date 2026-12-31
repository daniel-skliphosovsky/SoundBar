namespace SoundBar.Presentation.Theming;

internal static class AppFonts
{
    public static readonly NSFont TrackTitle = System(17, NSFontWeight.Semibold);
    public static readonly NSFont TrackSubtitle = System(13, NSFontWeight.Regular);
    public static readonly NSFont NotchTitle = System(15, NSFontWeight.Semibold);
    public static readonly NSFont NotchSubtitle = System(12, NSFontWeight.Regular);
    public static readonly NSFont Time = MonospacedDigits(11);
    public static readonly NSFont SectionTitle = System(11, NSFontWeight.Semibold);
    public static readonly NSFont PlaylistRow = System(12, NSFontWeight.Medium);
    public static readonly NSFont PlaylistEmpty = System(12, NSFontWeight.Regular);
    public static readonly NSFont WindowTitle = System(16, NSFontWeight.Semibold);
    public static readonly NSFont WindowSubtitle = System(11, NSFontWeight.Regular);
    public static readonly NSFont ListTitle = System(13, NSFontWeight.Medium);
    public static readonly NSFont ListSubtitle = System(11, NSFontWeight.Regular);
    public static readonly NSFont ListSection = System(10, NSFontWeight.Semibold);
    public static readonly NSFont SidebarSection = System(10, NSFontWeight.Semibold);
    public static readonly NSFont SidebarItem = System(12.5f, NSFontWeight.Medium);
    public static readonly NSFont SidebarCount = MonospacedDigits(10.5f);
    public static readonly NSFont SettingsTitle = System(13, NSFontWeight.Semibold);
    public static readonly NSFont SettingsSubtitle = System(11, NSFontWeight.Regular);
    public static readonly NSFont SettingsItem = System(12.5f, NSFontWeight.Medium);
    public static readonly NSFont PickerTitle = System(14, NSFontWeight.Semibold);

    public static NSFont System(nfloat size, nfloat weight) =>
        NSFont.SystemFontOfSize(size, weight)!;

    public static NSFont MonospacedDigits(nfloat size) =>
        NSFont.MonospacedDigitSystemFontOfSize(size, NSFontWeight.Medium)!;
}
