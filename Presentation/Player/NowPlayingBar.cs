using SoundBar.Domain.Playback;
using SoundBar.Presentation.Library;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Player;

[Register(nameof(NowPlayingBar))]
internal sealed class NowPlayingBar : NSView
{
    private static readonly nfloat PanelRadius = 12;
    private static readonly nfloat SidePadding = 12;
    private static readonly nfloat SourceTop = 105;
    private static readonly nfloat SourceHeight = 12;
    private static readonly nfloat TitleTop = 84;
    private static readonly nfloat TitleHeight = 17;
    private static readonly nfloat SubtitleTop = 67;
    private static readonly nfloat SubtitleHeight = 14;
    private static readonly nfloat SeekY = 41;
    private static readonly nfloat SeekHeight = 16;
    private static readonly nfloat TimeWidth = 32;
    private static readonly nfloat SeekGap = 4;
    private static readonly nfloat ControlsY = 8;
    private static readonly nfloat SmallControlSize = 24;
    private static readonly nfloat PlayButtonSize = 30;
    private static readonly nfloat MoreButtonSize = 22;

    private readonly PlayerButton _previousButton;
    private readonly PlayerButton _playButton;
    private readonly PlayerButton _nextButton;
    private readonly PlayerButton _moreButton;
    private readonly SeekBarView _seekBar;
    private readonly SeekBarView _volumeBar;
    private readonly NSTextField _sourceLabel;
    private readonly NSTextField _titleLabel;
    private readonly NSTextField _subtitleLabel;
    private readonly NSTextField _elapsedLabel;
    private readonly NSTextField _durationLabel;

    private ExternalMediaState _externalState = ExternalMediaState.Empty;
    private bool _isExternal;

    public NowPlayingBar(CGRect frame)
        : base(frame)
    {
        _sourceLabel = LabelFactory.Create(
            string.Empty,
            AppFonts.ListSubtitle,
            AppColors.TextSecondary,
            NSTextAlignment.Left);
        _titleLabel = LabelFactory.Create(
            UiText.EmptyTitle,
            AppFonts.ListTitle,
            AppColors.TextPrimary,
            NSTextAlignment.Left);
        _subtitleLabel = LabelFactory.Create(
            UiText.EmptySubtitle,
            AppFonts.ListSubtitle,
            AppColors.TextSecondary,
            NSTextAlignment.Left);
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

        _previousButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.PreviousTrack,
            11,
            UiText.PreviousTrack,
            new CGSize(SmallControlSize, SmallControlSize));
        _previousButton.Pressed += () => PreviousRequested?.Invoke();

        _playButton = new PlayerButton(
            PlayerButtonStyle.PrimaryCircle,
            AppSymbols.Play,
            15,
            UiText.Play,
            new CGSize(PlayButtonSize, PlayButtonSize));
        _playButton.Pressed += () => TogglePlayPauseRequested?.Invoke();

        _nextButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.NextTrack,
            11,
            UiText.NextTrack,
            new CGSize(SmallControlSize, SmallControlSize));
        _nextButton.Pressed += () => NextRequested?.Invoke();

        _moreButton = new PlayerButton(
            PlayerButtonStyle.Plain,
            AppSymbols.More,
            12,
            UiText.ExternalMore,
            new CGSize(MoreButtonSize, MoreButtonSize));
        _moreButton.Pressed += OnMorePressed;

        _seekBar = new SeekBarView(CGRect.Empty);
        _seekBar.SeekRequested += fraction => SeekRequested?.Invoke(fraction);

        _volumeBar = new SeekBarView(CGRect.Empty, UiText.Volume);
        _volumeBar.Progress = 1;
        _volumeBar.SeekRequested += fraction => VolumeChanged?.Invoke((float)fraction);

        AddSubview(_sourceLabel);
        AddSubview(_titleLabel);
        AddSubview(_subtitleLabel);
        AddSubview(_elapsedLabel);
        AddSubview(_durationLabel);
        AddSubview(_seekBar);
        AddSubview(_volumeBar);
        AddSubview(_previousButton);
        AddSubview(_playButton);
        AddSubview(_nextButton);
        AddSubview(_moreButton);
    }

    public event Action? TogglePlayPauseRequested;

    public event Action? PreviousRequested;

    public event Action? NextRequested;

    public event Action<double>? SeekRequested;

    public event Action<float>? VolumeChanged;

    public event Action? SkipBackwardRequested;

    public event Action? SkipForwardRequested;

    public event Action? ShuffleRequested;

    public event Action? RepeatRequested;

    public event Action? StopRequested;

    public void ApplyLocal(PlaybackState state, float volume)
    {
        _isExternal = false;
        SetMoreButtonVisible(false);

        PlayerDisplayState display = PlayerDisplayStateFactory.CreateMain(state);
        LabelFactory.SetText(_sourceLabel, UiText.FormatLocalSourceLine());
        LabelFactory.SetText(_titleLabel, display.Title);
        LabelFactory.SetText(_subtitleLabel, display.Subtitle);
        LabelFactory.SetText(
            _elapsedLabel,
            display.HasTrack ? display.ElapsedText : string.Empty);
        LabelFactory.SetText(
            _durationLabel,
            display.HasTrack ? display.DurationText : string.Empty);

        bool hasDuration = display.HasTrack && state.Track?.Duration > TimeSpan.Zero;
        SetTimelineVisible(display.HasTrack);
        _seekBar.IsEnabled = hasDuration;
        _seekBar.Progress = display.Progress;
        _volumeBar.IsEnabled = true;
        _volumeBar.Progress = volume;

        _playButton.Enabled = display.IsActive;
        _playButton.SetSymbol(
            display.IsPlaying ? AppSymbols.Pause : AppSymbols.Play,
            display.IsPlaying ? UiText.Pause : UiText.Play);
        _previousButton.Enabled = state.HasPreviousTrack;
        _nextButton.Enabled = state.HasNextTrack;

        NeedsDisplay = true;
    }

    public void ApplyExternal(ExternalMediaState state, float volume)
    {
        _isExternal = true;
        _externalState = state;
        SetMoreButtonVisible(true);

        LabelFactory.SetText(_sourceLabel, UiText.FormatExternalSourceLine(state));
        LabelFactory.SetText(_titleLabel, UiText.FormatExternalTitle(state));
        LabelFactory.SetText(_subtitleLabel, UiText.FormatExternalSubtitle(state));

        bool hasDuration = state.Duration > TimeSpan.Zero;
        SetTimelineVisible(state.IsActive);
        LabelFactory.SetText(
            _elapsedLabel,
            hasDuration ? UiText.FormatTime(state.Position) : string.Empty);
        LabelFactory.SetText(
            _durationLabel,
            hasDuration ? UiText.FormatTime(state.Duration) : string.Empty);

        _seekBar.IsEnabled = state.CanSeek;
        _seekBar.Progress = state.Progress;
        _volumeBar.IsEnabled = state.IsActive;
        _volumeBar.Progress = volume;

        _playButton.Enabled = state.IsActive;
        _playButton.SetSymbol(
            state.IsPlaying ? AppSymbols.Pause : AppSymbols.Play,
            state.IsPlaying ? UiText.Pause : UiText.Play);
        _previousButton.Enabled = state.CanGoPrevious;
        _nextButton.Enabled = state.CanGoNext;

        NeedsDisplay = true;
    }

    public void ApplyVolume(float volume)
    {
        _volumeBar.Progress = volume;
    }

    private void SetMoreButtonVisible(bool visible)
    {
        if (_moreButton.Hidden == !visible)
            return;

        _moreButton.Hidden = !visible;
        NeedsLayout = true;
    }

    private void SetTimelineVisible(bool visible)
    {
        if (_seekBar.Hidden == !visible)
            return;

        _seekBar.Hidden = !visible;
        _elapsedLabel.Hidden = !visible;
        _durationLabel.Hidden = !visible;
    }

    public override void Layout()
    {
        base.Layout();

        CGRect bounds = Bounds;
        nfloat contentWidth = bounds.Width - SidePadding * 2;
        nfloat sourceWidth = _moreButton.Hidden
            ? contentWidth
            : contentWidth - MoreButtonSize - 4;

        _sourceLabel.Frame = new CGRect(
            SidePadding,
            SourceTop,
            sourceWidth,
            SourceHeight);
        _moreButton.Frame = new CGRect(
            bounds.Width - SidePadding - MoreButtonSize,
            SourceTop - 5,
            MoreButtonSize,
            MoreButtonSize);
        _titleLabel.Frame = new CGRect(
            SidePadding,
            TitleTop,
            contentWidth,
            TitleHeight);
        _subtitleLabel.Frame = new CGRect(
            SidePadding,
            SubtitleTop,
            contentWidth,
            SubtitleHeight);

        _elapsedLabel.Frame = new CGRect(
            SidePadding,
            SeekY,
            TimeWidth,
            SeekHeight);
        _durationLabel.Frame = new CGRect(
            bounds.Width - SidePadding - TimeWidth,
            SeekY,
            TimeWidth,
            SeekHeight);
        nfloat seekX = SidePadding + TimeWidth + SeekGap;
        nfloat seekWidth = bounds.Width - SidePadding * 2 - TimeWidth * 2 - SeekGap * 2;
        _seekBar.Frame = new CGRect(seekX, SeekY - 1, seekWidth, SeekHeight + 2);

        _previousButton.Frame = new CGRect(
            SidePadding,
            ControlsY + (PlayButtonSize - SmallControlSize) / 2,
            SmallControlSize,
            SmallControlSize);
        _playButton.Frame = new CGRect(
            SidePadding + SmallControlSize + 4,
            ControlsY,
            PlayButtonSize,
            PlayButtonSize);
        _nextButton.Frame = new CGRect(
            SidePadding + SmallControlSize + 4 + PlayButtonSize + 4,
            ControlsY + (PlayButtonSize - SmallControlSize) / 2,
            SmallControlSize,
            SmallControlSize);

        nfloat volumeX = SidePadding + SmallControlSize * 2 + PlayButtonSize + 26;
        _volumeBar.Frame = new CGRect(
            volumeX,
            ControlsY + 1,
            bounds.Width - SidePadding - volumeX,
            PlayButtonSize - 2);
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect panelRect = new(1, 1, Bounds.Width - 2, Bounds.Height - 2);
        LibraryDraw.DrawRoundedRect(
            panelRect,
            PanelRadius,
            AppColors.Surface,
            AppColors.Border);

        LibraryDraw.DrawSymbol(
            AppSymbols.Volume,
            new CGRect(SidePadding + 88, ControlsY + 8, 16, 16),
            12,
            AppColors.TextSecondary);
    }

    private void OnMorePressed()
    {
        if (!_isExternal)
            return;

        NSMenu menu = new()
        {
            AutoEnablesItems = false
        };

        AddMenuItem(menu, UiText.PreviousTrack, _externalState.CanGoPrevious, () => PreviousRequested?.Invoke());
        AddMenuItem(menu, UiText.NextTrack, _externalState.CanGoNext, () => NextRequested?.Invoke());
        menu.AddItem(NSMenuItem.SeparatorItem);
        AddMenuItem(menu, UiText.SkipBackward, _externalState.IsActive, () => SkipBackwardRequested?.Invoke());
        AddMenuItem(menu, UiText.SkipForward, _externalState.IsActive, () => SkipForwardRequested?.Invoke());
        menu.AddItem(NSMenuItem.SeparatorItem);
        AddMenuItem(
            menu,
            UiText.Shuffle,
            _externalState.IsActive,
            () => ShuffleRequested?.Invoke(),
            _externalState.ShuffleEnabled);
        AddMenuItem(
            menu,
            UiText.Repeat,
            _externalState.IsActive,
            () => RepeatRequested?.Invoke(),
            _externalState.RepeatEnabled);
        menu.AddItem(NSMenuItem.SeparatorItem);
        AddMenuItem(menu, UiText.StopExternalPlayback, _externalState.IsActive, () => StopRequested?.Invoke());

        menu.PopUpMenu(null, new CGPoint(0, _moreButton.Bounds.Height), _moreButton);
    }

    private static void AddMenuItem(
        NSMenu menu,
        string title,
        bool enabled,
        Action action,
        bool checkedState = false)
    {
        menu.AddItem(new NSMenuItem(title, (_, _) => action())
        {
            Enabled = enabled,
            State = checkedState ? NSCellStateValue.On : NSCellStateValue.Off
        });
    }
}
