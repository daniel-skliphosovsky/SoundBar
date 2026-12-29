using SoundBar.Presentation.Effects;
using SoundBar.Presentation.Player;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Notch;

internal sealed class NotchContentView : NSView
{
    private static readonly nfloat MinimumTextWidth = 40;

    private readonly ArtworkView _artworkView;
    private readonly TrackInfoView _trackInfoView;
    private readonly SeekBarView _seekBar;
    private readonly PlayerButton _playButton;
    private readonly NotchOptionButton _effectTypeButton;
    private readonly NotchOptionButton _effectColorButton;

    public NotchContentView()
        : base(CGRect.Empty)
    {
        _artworkView = new ArtworkView(CGRect.Empty);

        _trackInfoView = new TrackInfoView(
            NotchLayout.TitleHeight,
            NotchLayout.ArtistHeight,
            NotchLayout.TitleY - NotchLayout.ArtistY - NotchLayout.ArtistHeight,
            AppFonts.NotchTitle,
            AppFonts.NotchSubtitle,
            NSTextAlignment.Left);

        _seekBar = new SeekBarView(CGRect.Empty);
        _seekBar.SeekRequested += fraction => SeekRequested?.Invoke(fraction);

        _playButton = new PlayerButton(
            PlayerButtonStyle.PrimaryCircle,
            AppSymbols.Play,
            NotchLayout.PlaySymbolSize,
            UiText.Play,
            new CGSize(NotchLayout.PlayButtonSize, NotchLayout.PlayButtonSize));
        _playButton.Pressed += () => TogglePlayPauseRequested?.Invoke();

        CGSize optionSize = new(NotchLayout.OptionButtonSize, NotchLayout.OptionButtonSize);
        _effectTypeButton = new NotchOptionButton(isColorSwatch: false, optionSize);
        _effectTypeButton.Pressed += () => CycleEffectTypeRequested?.Invoke();
        _effectColorButton = new NotchOptionButton(isColorSwatch: true, optionSize);
        _effectColorButton.Pressed += () => CycleEffectColorRequested?.Invoke();

        AddSubview(_artworkView);
        AddSubview(_trackInfoView);
        AddSubview(_seekBar);
        AddSubview(_playButton);
        AddSubview(_effectTypeButton);
        AddSubview(_effectColorButton);
    }

    public event Action? TogglePlayPauseRequested;

    public event Action<double>? SeekRequested;

    public event Action? CycleEffectTypeRequested;

    public event Action? CycleEffectColorRequested;

    public void ApplyState(PlayerDisplayState display)
    {
        _trackInfoView.Apply(display.Title, display.Subtitle);
        _seekBar.IsEnabled = display.IsActive;
        _seekBar.Progress = display.Progress;
        _playButton.Enabled = display.IsActive;
        _playButton.SetSymbol(
            display.IsPlaying ? AppSymbols.Pause : AppSymbols.Play,
            display.IsPlaying ? UiText.Pause : UiText.Play);
        _artworkView.Apply(display.Artwork, display.HasTrack);
    }

    public void ApplyEffectSettings(SoundEffectSettings settings)
    {
        _effectTypeButton.SetSymbol(settings.TypeSymbol, settings.TypeDescription);
        _effectColorButton.SetGradient(settings.Gradient, settings.ColorDescription);
        _effectColorButton.Enabled = settings.Type != SoundEffectType.Off;
    }

    public override void Layout()
    {
        base.Layout();

        CGRect bounds = Bounds;
        nfloat playX = bounds.Width - NotchLayout.ContentHorizontalPadding - NotchLayout.PlayButtonSize;
        nfloat textX = NotchLayout.ContentHorizontalPadding + NotchLayout.ArtworkSize + NotchLayout.ArtworkTextGap;
        nfloat availableTextWidth = playX - NotchLayout.ControlsGap - textX;
        nfloat textWidth = availableTextWidth < MinimumTextWidth
            ? MinimumTextWidth
            : availableTextWidth;

        _artworkView.Frame = new CGRect(
            NotchLayout.ContentHorizontalPadding,
            NotchLayout.ContentBottomPadding,
            NotchLayout.ArtworkSize,
            NotchLayout.ArtworkSize);
        _trackInfoView.Frame = new CGRect(
            textX,
            NotchLayout.ArtistY,
            textWidth,
            NotchLayout.TitleY + NotchLayout.TitleHeight - NotchLayout.ArtistY);
        _seekBar.Frame = new CGRect(
            textX,
            NotchLayout.SeekBarY,
            textWidth,
            NotchLayout.SeekBarHeight);
        _playButton.Frame = new CGRect(
            playX,
            NotchLayout.PlayButtonY,
            NotchLayout.PlayButtonSize,
            NotchLayout.PlayButtonSize);

        nfloat optionsWidth = NotchLayout.OptionButtonSize * 2 + NotchLayout.OptionGap;
        nfloat optionsX = (bounds.Width - optionsWidth) / 2;
        _effectTypeButton.Frame = new CGRect(
            optionsX,
            NotchLayout.OptionButtonY,
            NotchLayout.OptionButtonSize,
            NotchLayout.OptionButtonSize);
        _effectColorButton.Frame = new CGRect(
            optionsX + NotchLayout.OptionButtonSize + NotchLayout.OptionGap,
            NotchLayout.OptionButtonY,
            NotchLayout.OptionButtonSize,
            NotchLayout.OptionButtonSize);
    }
}
