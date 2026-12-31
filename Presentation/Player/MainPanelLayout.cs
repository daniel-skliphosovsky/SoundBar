namespace SoundBar.Presentation.Player;

internal static class MainPanelLayout
{
    public const int Width = 340;
    public const int Height = 432;
    public const int HorizontalMargin = 16;
    public const int HeaderTopOffset = 30;

    public const int OpenButtonSize = 30;
    public const int OpenButtonX = HorizontalMargin;
    public const int OpenSymbolSize = 15;

    public const int LibraryButtonSize = 30;
    public const int LibraryButtonX = OpenButtonX + OpenButtonSize + 4;
    public const int LibrarySymbolSize = 14;

    public const int OrderButtonSize = 28;
    public const int OrderButtonX = Width - HorizontalMargin - QuitButtonSize - 4 - OrderButtonSize;
    public const int OrderSymbolSize = 13;

    public const int SettingsButtonSize = 28;
    public const int SettingsButtonX = OrderButtonX - 4 - SettingsButtonSize;
    public const int SettingsSymbolSize = 13;

    public const int QuitButtonSize = 28;
    public const int QuitButtonX = Width - HorizontalMargin - QuitButtonSize;
    public const int QuitSymbolSize = 12;

    public const int PickerX = HorizontalMargin;
    public const int PickerHeight = 34;
    public const int PickerY = 341;
    public const int PickerWidth = Width - HorizontalMargin * 2;

    public const int ListInset = 8;
    public const int ListY = 8;
    public const int ListHeight = 318;

    public const int ExternalBarHeight = 124;
    public const int ExternalBarX = HorizontalMargin;
    public const int ExternalBarY = PickerY + PickerHeight + 6;
    public const int ExternalBarWidth = Width - HorizontalMargin * 2;
    public const int ExpandedHeight = Height + ExternalBarHeight;

    public static CGSize Size => new(Width, Height);
}
