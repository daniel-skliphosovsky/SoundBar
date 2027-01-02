using SoundBar.Domain.Playback;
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
    private readonly NSTextField _elapsedLabel;
    private readonly NSTextField _durationLabel;
    private readonly PlayerButton _previousTrackButton;
    private readonly PlayerButton _playButton;
    private readonly PlayerButton _nextTrackButton;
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

        _elapsedLabel = LabelFactory.Create(
            string.Empty,
            AppFonts.Time,
            AppColors.TextSecondary,
            NSTextAlignment.Left);
        _durationLabel = LabelFactory.Create(
            string.Empty,
            AppFonts.Time,
            AppColors.TextSecondary,
            NSTextAlignment.Right);

        _previousTrackButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.PreviousTrack,
            NotchLayout.TrackControlSymbolSize,
            UiText.PreviousTrack,
            new CGSize(NotchLayout.TrackControlSize, NotchLayout.TrackControlSize));
        _previousTrackButton.Pressed += () => PreviousTrackRequested?.Invoke();

        _playButton = new PlayerButton(
            PlayerButtonStyle.PrimaryCircle,
            AppSymbols.Play,
            NotchLayout.PlaySymbolSize,
            UiText.Play,
            new CGSize(NotchLayout.PlayButtonSize, NotchLayout.PlayButtonSize));
        _playButton.Pressed += () => TogglePlayPauseRequested?.Invoke();

        _nextTrackButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.NextTrack,
            NotchLayout.TrackControlSymbolSize,
            UiText.NextTrack,
            new CGSize(NotchLayout.TrackControlSize, NotchLayout.TrackControlSize));
        _nextTrackButton.Pressed += () => NextTrackRequested?.Invoke();

        CGSize optionSize = new(NotchLayout.OptionButtonSize, NotchLayout.OptionButtonSize);
        _effectTypeButton = new NotchOptionButton(isColorSwatch: false, optionSize);
        _effectTypeButton.Pressed += () => CycleEffectTypeRequested?.Invoke();
        _effectColorButton = new NotchOptionButton(isColorSwatch: true, optionSize);
        _effectColorButton.Pressed += () => CycleEffectColorRequested?.Invoke();

        AddSubview(_artworkView);
        AddSubview(_trackInfoView);
        AddSubview(_seekBar);
        AddSubview(_elapsedLabel);
        AddSubview(_durationLabel);
        AddSubview(_previousTrackButton);
        AddSubview(_playButton);
        AddSubview(_nextTrackButton);
        AddSubview(_effectTypeButton);
        AddSubview(_effectColorButton);
    }

    public event Action? TogglePlayPauseRequested;

    public event Action<double>? SeekRequested;

    public event Action? PreviousTrackRequested;

    public event Action? NextTrackRequested;

    public event Action? CycleEffectTypeRequested;

    public event Action? CycleEffectColorRequested;

    public void ApplyState(PlaybackState state)
    {
        PlayerDisplayState display = PlayerDisplayStateFactory.CreateNotch(state);
        _trackInfoView.Apply(display.Title, display.Subtitle);
        _seekBar.Hidden = !display.HasTrack;
        _elapsedLabel.Hidden = !display.HasTrack;
        _durationLabel.Hidden = !display.HasTrack;
        _seekBar.IsEnabled = display.IsActive;
        _seekBar.Progress = display.Progress;
        LabelFactory.SetText(_elapsedLabel, display.HasTrack ? display.ElapsedText : string.Empty);
        LabelFactory.SetText(_durationLabel, display.HasTrack ? display.DurationText : string.Empty);
        _playButton.Enabled = display.IsActive;
        _previousTrackButton.Enabled = state.HasPreviousTrack;
        _nextTrackButton.Enabled = state.HasNextTrack;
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
        nfloat controlsWidth = NotchLayout.TrackControlSize * 2
            + NotchLayout.PlayButtonSize
            + NotchLayout.ControlGap * 2;
        nfloat controlsX = bounds.Width - NotchLayout.ContentHorizontalPadding - controlsWidth;
        nfloat textX = NotchLayout.ContentHorizontalPadding
            + NotchLayout.ArtworkSize
            + NotchLayout.ArtworkTextGap;
        nfloat availableTextWidth = controlsX - NotchLayout.ControlsGap - textX;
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
        nfloat timeWidth = NotchLayout.TimeWidth;
        nfloat timeHeight = NotchLayout.SeekBarHeight;
        nfloat seekX = textX + timeWidth + NotchLayout.TimeGap;
        nfloat seekWidth = textWidth - (timeWidth + NotchLayout.TimeGap) * 2;
        if (seekWidth < 40)
            seekWidth = 40;

        _elapsedLabel.Frame = new CGRect(
            textX,
            NotchLayout.SeekBarY,
            timeWidth,
            timeHeight);
        _seekBar.Frame = new CGRect(
            seekX,
            NotchLayout.SeekBarY,
            seekWidth,
            NotchLayout.SeekBarHeight);
        _durationLabel.Frame = new CGRect(
            textX + textWidth - timeWidth,
            NotchLayout.SeekBarY,
            timeWidth,
            timeHeight);

        nfloat controlCenterY = NotchLayout.PlayButtonY + NotchLayout.PlayButtonSize / 2;
        nfloat x = controlsX;
        _previousTrackButton.Frame = new CGRect(
            x,
            controlCenterY - NotchLayout.TrackControlSize / 2,
            NotchLayout.TrackControlSize,
            NotchLayout.TrackControlSize);
        x += NotchLayout.TrackControlSize + NotchLayout.ControlGap;
        _playButton.Frame = new CGRect(
            x,
            NotchLayout.PlayButtonY,
            NotchLayout.PlayButtonSize,
            NotchLayout.PlayButtonSize);
        x += NotchLayout.PlayButtonSize + NotchLayout.ControlGap;
        _nextTrackButton.Frame = new CGRect(
            x,
            controlCenterY - NotchLayout.TrackControlSize / 2,
            NotchLayout.TrackControlSize,
            NotchLayout.TrackControlSize);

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
