namespace SoundBar.Presentation.Player;

internal static class MainPanelLayout
{
    public const int Width = 340;
    public const int Height = 420;
    public const int HorizontalMargin = 22;

    public const int HeaderCenterY = Height - 34;

    public const int OpenButtonSize = 30;
    public const int OpenButtonX = HorizontalMargin;
    public const int OpenButtonY = HeaderCenterY - OpenButtonSize / 2;
    public const int OpenSymbolSize = 15;

    public const int QuitButtonSize = 28;
    public const int QuitButtonX = Width - HorizontalMargin - QuitButtonSize;
    public const int QuitButtonY = HeaderCenterY - QuitButtonSize / 2;
    public const int QuitSymbolSize = 12;

    public const int ArtworkSize = 140;
    public const int ArtworkX = (Width - ArtworkSize) / 2;
    public const int ArtworkY = 218;

    public const int TitleY = 180;
    public const int TitleHeight = 24;
    public const int ArtistY = 158;
    public const int ArtistHeight = 18;

    public const int SeekX = HorizontalMargin;
    public const int SeekY = 128;
    public const int SeekWidth = Width - HorizontalMargin * 2;
    public const int SeekHeight = 18;

    public const int TimesY = 106;
    public const int TimesHeight = 14;
    public const int TimesWidth = 100;

    public const int PlayButtonSize = 56;
    public const int PlayButtonX = (Width - PlayButtonSize) / 2;
    public const int PlayButtonY = 34;
    public const int PlaySymbolSize = 21;

    public const int SkipButtonSize = 36;
    public const int SkipButtonY = 44;
    public const int SkipBackX = 88;
    public const int SkipForwardX = 216;
    public const int SkipSymbolSize = 16;

    public static CGSize Size => new(Width, Height);
}
