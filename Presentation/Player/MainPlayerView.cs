using SoundBar.Domain.Playback;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(MainPlayerView))]
internal sealed class MainPlayerView : NSView
{
    private static readonly TimeSpan SkipInterval = TimeSpan.FromSeconds(10);

    private readonly NSVisualEffectView _glassEffect;
    private readonly PlayerButton _quitButton;
    private readonly ArtworkView _artworkView;
    private readonly TrackInfoView _trackInfoView;
    private readonly SeekBarView _seekBar;
    private readonly NSTextField _elapsedLabel;
    private readonly NSTextField _durationLabel;
    private readonly PlayerButton _skipBackButton;
    private readonly PlayerButton _playButton;
    private readonly PlayerButton _skipForwardButton;
    private readonly PlayerButton _openButton;

    public MainPlayerView()
        : base(new CGRect(0, 0, MainPanelLayout.Width, MainPanelLayout.Height))
    {
        _glassEffect = new NSVisualEffectView
        {
            Frame = Bounds,
            Material = NSVisualEffectMaterial.Popover,
            BlendingMode = NSVisualEffectBlendingMode.BehindWindow,
            State = NSVisualEffectState.Active,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua),
            AutoresizingMask = NSViewResizingMask.WidthSizable | NSViewResizingMask.HeightSizable
        };

        _quitButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.Power,
            MainPanelLayout.QuitSymbolSize,
            UiText.Quit,
            new CGSize(MainPanelLayout.QuitButtonSize, MainPanelLayout.QuitButtonSize));
        _quitButton.Pressed += () => QuitRequested?.Invoke();

        _artworkView = new ArtworkView(new CGRect(
            MainPanelLayout.ArtworkX,
            MainPanelLayout.ArtworkY,
            MainPanelLayout.ArtworkSize,
            MainPanelLayout.ArtworkSize));

        _trackInfoView = new TrackInfoView(
            MainPanelLayout.TitleHeight,
            MainPanelLayout.ArtistHeight,
            MainPanelLayout.TitleY - MainPanelLayout.ArtistY - MainPanelLayout.ArtistHeight,
            AppFonts.TrackTitle,
            AppFonts.TrackSubtitle,
            NSTextAlignment.Center);

        _seekBar = new SeekBarView(new CGRect(
            MainPanelLayout.SeekX,
            MainPanelLayout.SeekY,
            MainPanelLayout.SeekWidth,
            MainPanelLayout.SeekHeight));
        _seekBar.SeekRequested += fraction => SeekRequested?.Invoke(fraction);

        _elapsedLabel = LabelFactory.Create(
            UiText.FormatTime(TimeSpan.Zero),
            AppFonts.Time,
            AppColors.TextSecondary,
            NSTextAlignment.Left);
        _durationLabel = LabelFactory.Create(
            UiText.FormatTime(TimeSpan.Zero),
            AppFonts.Time,
            AppColors.TextSecondary,
            NSTextAlignment.Right);

        _skipBackButton = new PlayerButton(
            PlayerButtonStyle.Circle,
            AppSymbols.SkipBack,
            MainPanelLayout.SkipSymbolSize,
            UiText.SkipBack,
            new CGSize(MainPanelLayout.SkipButtonSize, MainPanelLayout.SkipButtonSize));
        _skipBackButton.Pressed += () => SkipRequested?.Invoke(-SkipInterval);

        _playButton = new PlayerButton(
            PlayerButtonStyle.PrimaryCircle,
            AppSymbols.Play,
            MainPanelLayout.PlaySymbolSize,
            UiText.Play,
            new CGSize(MainPanelLayout.PlayButtonSize, MainPanelLayout.PlayButtonSize));
        _playButton.Pressed += () => TogglePlayPauseRequested?.Invoke();

        _skipForwardButton = new PlayerButton(
            PlayerButtonStyle.Circle,
            AppSymbols.SkipForward,
            MainPanelLayout.SkipSymbolSize,
            UiText.SkipForward,
            new CGSize(MainPanelLayout.SkipButtonSize, MainPanelLayout.SkipButtonSize));
        _skipForwardButton.Pressed += () => SkipRequested?.Invoke(SkipInterval);

        _openButton = new PlayerButton(
            PlayerButtonStyle.Circle,
            AppSymbols.Folder,
            MainPanelLayout.OpenSymbolSize,
            UiText.OpenFile,
            new CGSize(MainPanelLayout.OpenButtonSize, MainPanelLayout.OpenButtonSize));
        _openButton.Pressed += () => OpenFileRequested?.Invoke();

        AddSubview(_glassEffect);
        AddSubview(_quitButton);
        AddSubview(_artworkView);
        AddSubview(_trackInfoView);
        AddSubview(_seekBar);
        AddSubview(_elapsedLabel);
        AddSubview(_durationLabel);
        AddSubview(_skipBackButton);
        AddSubview(_playButton);
        AddSubview(_skipForwardButton);
        AddSubview(_openButton);

        ApplyState(PlaybackState.Empty);
    }

    public event Action? OpenFileRequested;

    public event Action? TogglePlayPauseRequested;

    public event Action<double>? SeekRequested;

    public event Action<TimeSpan>? SkipRequested;

    public event Action? QuitRequested;

    public void ApplyState(PlaybackState state) =>
        ApplyDisplayState(PlayerDisplayStateFactory.CreateMain(state));

    public override void Layout()
    {
        base.Layout();

        _glassEffect.Frame = Bounds;

        _quitButton.Frame = new CGRect(
            MainPanelLayout.QuitButtonX,
            MainPanelLayout.QuitButtonY,
            MainPanelLayout.QuitButtonSize,
            MainPanelLayout.QuitButtonSize);
        _openButton.Frame = new CGRect(
            MainPanelLayout.OpenButtonX,
            MainPanelLayout.OpenButtonY,
            MainPanelLayout.OpenButtonSize,
            MainPanelLayout.OpenButtonSize);

        _artworkView.Frame = new CGRect(
            MainPanelLayout.ArtworkX,
            MainPanelLayout.ArtworkY,
            MainPanelLayout.ArtworkSize,
            MainPanelLayout.ArtworkSize);
        _trackInfoView.Frame = new CGRect(
            MainPanelLayout.HorizontalMargin,
            MainPanelLayout.ArtistY,
            MainPanelLayout.Width - MainPanelLayout.HorizontalMargin * 2,
            MainPanelLayout.TitleY + MainPanelLayout.TitleHeight - MainPanelLayout.ArtistY);

        _seekBar.Frame = new CGRect(
            MainPanelLayout.SeekX,
            MainPanelLayout.SeekY,
            MainPanelLayout.SeekWidth,
            MainPanelLayout.SeekHeight);
        _elapsedLabel.Frame = new CGRect(
            MainPanelLayout.HorizontalMargin,
            MainPanelLayout.TimesY,
            MainPanelLayout.TimesWidth,
            MainPanelLayout.TimesHeight);
        _durationLabel.Frame = new CGRect(
            MainPanelLayout.Width - MainPanelLayout.HorizontalMargin - MainPanelLayout.TimesWidth,
            MainPanelLayout.TimesY,
            MainPanelLayout.TimesWidth,
            MainPanelLayout.TimesHeight);

        _skipBackButton.Frame = new CGRect(
            MainPanelLayout.SkipBackX,
            MainPanelLayout.SkipButtonY,
            MainPanelLayout.SkipButtonSize,
            MainPanelLayout.SkipButtonSize);
        _playButton.Frame = new CGRect(
            MainPanelLayout.PlayButtonX,
            MainPanelLayout.PlayButtonY,
            MainPanelLayout.PlayButtonSize,
            MainPanelLayout.PlayButtonSize);
        _skipForwardButton.Frame = new CGRect(
            MainPanelLayout.SkipForwardX,
            MainPanelLayout.SkipButtonY,
            MainPanelLayout.SkipButtonSize,
            MainPanelLayout.SkipButtonSize);
    }

    private void ApplyDisplayState(PlayerDisplayState display)
    {
        _trackInfoView.Apply(display.Title, display.Subtitle);
        LabelFactory.SetText(_elapsedLabel, display.ElapsedText);
        LabelFactory.SetText(_durationLabel, display.DurationText);

        _seekBar.IsEnabled = display.IsActive;
        _seekBar.Progress = display.Progress;

        _playButton.Enabled = display.IsActive;
        _skipBackButton.Enabled = display.IsActive;
        _skipForwardButton.Enabled = display.IsActive;

        _playButton.SetSymbol(
            display.IsPlaying ? AppSymbols.Pause : AppSymbols.Play,
            display.IsPlaying ? UiText.Pause : UiText.Play);
        _artworkView.Apply(display.Artwork, display.HasTrack);
    }
}
