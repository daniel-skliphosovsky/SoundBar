using SoundBar.Application.Abstractions;
using SoundBar.Application.Library;
using SoundBar.Application.Models;
using SoundBar.Application.Playback;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Library;
using SoundBar.Presentation.Notch;
using SoundBar.Presentation.Player;
using SoundBar.Presentation.Services;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.StatusBar;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.App;

internal sealed class AppCoordinator : IDisposable
{
    private const string ExternalTrackPathPrefix = "external:";
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan AudioRefreshInterval = TimeSpan.FromSeconds(1.0 / 60.0);

    private readonly PlaybackController _playbackController;
    private readonly LibraryService _libraryService;
    private readonly IExternalMediaProvider _externalMediaProvider;
    private readonly ISystemVolumeProvider _systemVolumeProvider;
    private readonly WinterModeSettings _winterMode;
    private readonly MainPlayerView _mainView;
    private readonly LibraryWindowController _libraryWindowController;
    private readonly StatusBarController _statusBarController;
    private readonly NotchController? _notchController;
    private readonly AudioFilePicker _filePicker = new();
    private readonly ExternalAudioReactiveFrameSource _externalFrameSource = new();
    private readonly NSTimer _positionTimer;
    private readonly NSTimer? _audioTimer;
    private bool _externalControlsActive;
    private bool _localPlaybackEngaged;
    private bool _disposed;

    public AppCoordinator(
        PlaybackController playbackController,
        LibraryService libraryService,
        LibraryDisplaySettings displaySettings,
        IExternalMediaProvider externalMediaProvider,
        ISystemVolumeProvider systemVolumeProvider,
        WinterModeSettings winterMode,
        HotkeySettings hotkeys)
    {
        _playbackController = playbackController;
        _libraryService = libraryService;
        _externalMediaProvider = externalMediaProvider;
        _systemVolumeProvider = systemVolumeProvider;
        _winterMode = winterMode;
        _playbackController.StateChanged += OnPlaybackStateChanged;
        _playbackController.TrackCompleted += OnTrackCompleted;
        _libraryService.StateChanged += OnLibraryStateChanged;
        _externalMediaProvider.StateChanged += OnExternalMediaStateChanged;

        _notchController = NotchController.TryCreate();
        _notchController?.TogglePlayPauseRequested += TogglePlayPause;
        _notchController?.SeekRequested += SeekToFraction;
        _notchController?.PreviousTrackRequested += OnPreviousTrackRequested;
        _notchController?.NextTrackRequested += OnNextTrackRequested;
        _notchController?.ApplyWinterMode(winterMode.IsEnabled);

        _mainView = new MainPlayerView(displaySettings, winterMode, hotkeys);
        _mainView.OpenFileRequested += OnOpenFileRequested;
        _mainView.LibraryRequested += OnLibraryRequested;
        _mainView.PlayTracksRequested += OnMainPlayTracksRequested;
        _mainView.RatingChangeRequested += OnRatingChangeRequested;
        _mainView.QueueInsertRequested += OnQueueInsertRequested;
        _mainView.QueueRemoveRequested += OnQueueRemoveRequested;
        _mainView.PlaybackOrderToggleRequested += OnPlaybackOrderToggleRequested;
        _mainView.QuitRequested += Quit;
        _mainView.NowPlayingTogglePlayPauseRequested += TogglePlayPause;
        _mainView.NowPlayingPreviousRequested += OnPreviousTrackRequested;
        _mainView.NowPlayingNextRequested += OnNextTrackRequested;
        _mainView.NowPlayingSeekRequested += SeekToFraction;
        _mainView.VolumeChanged += OnVolumeChanged;
        _mainView.ExternalSkipBackwardRequested += OnExternalSkipBackwardRequested;
        _mainView.ExternalSkipForwardRequested += OnExternalSkipForwardRequested;
        _mainView.ExternalShuffleRequested += OnExternalShuffleRequested;
        _mainView.ExternalRepeatRequested += OnExternalRepeatRequested;
        _mainView.ExternalStopRequested += OnExternalStopRequested;
        _winterMode.Changed += OnWinterModeChanged;

        _libraryWindowController = new LibraryWindowController(libraryService);
        _libraryWindowController.PlayRequested += OnLibraryPlayRequested;
        _libraryWindowController.ApplyLibraryState(_libraryService.State);

        _statusBarController = new StatusBarController(_mainView);
        _statusBarController.PopoverWillShow += OnPopoverWillShow;
        _notchController?.Show();

        ApplyLibraryState();
        ApplyState();
        _positionTimer = CommonModeTimer.Create(
            PositionRefreshInterval,
            _ => OnPositionTick());
        _audioTimer = _notchController is not null
            ? CommonModeTimer.Create(
                AudioRefreshInterval,
                _ => UpdateNotchAudio())
            : null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _positionTimer.Invalidate();
        _audioTimer?.Invalidate();
        _playbackController.StateChanged -= OnPlaybackStateChanged;
        _playbackController.TrackCompleted -= OnTrackCompleted;
        _libraryService.StateChanged -= OnLibraryStateChanged;
        _externalMediaProvider.StateChanged -= OnExternalMediaStateChanged;
        _mainView.OpenFileRequested -= OnOpenFileRequested;
        _mainView.LibraryRequested -= OnLibraryRequested;
        _mainView.QuitRequested -= Quit;
        _mainView.PlayTracksRequested -= OnMainPlayTracksRequested;
        _mainView.RatingChangeRequested -= OnRatingChangeRequested;
        _mainView.QueueInsertRequested -= OnQueueInsertRequested;
        _mainView.QueueRemoveRequested -= OnQueueRemoveRequested;
        _mainView.PlaybackOrderToggleRequested -= OnPlaybackOrderToggleRequested;
        _mainView.NowPlayingTogglePlayPauseRequested -= TogglePlayPause;
        _mainView.NowPlayingPreviousRequested -= OnPreviousTrackRequested;
        _mainView.NowPlayingNextRequested -= OnNextTrackRequested;
        _mainView.NowPlayingSeekRequested -= SeekToFraction;
        _mainView.VolumeChanged -= OnVolumeChanged;
        _mainView.ExternalSkipBackwardRequested -= OnExternalSkipBackwardRequested;
        _mainView.ExternalSkipForwardRequested -= OnExternalSkipForwardRequested;
        _mainView.ExternalShuffleRequested -= OnExternalShuffleRequested;
        _mainView.ExternalRepeatRequested -= OnExternalRepeatRequested;
        _mainView.ExternalStopRequested -= OnExternalStopRequested;
        _winterMode.Changed -= OnWinterModeChanged;
        _libraryWindowController.PlayRequested -= OnLibraryPlayRequested;
        _libraryWindowController.Dispose();
        _statusBarController.PopoverWillShow -= OnPopoverWillShow;
        _notchController?.Dispose();
        _statusBarController.Dispose();
        _externalFrameSource.Dispose();
        _externalMediaProvider.Dispose();
        _playbackController.Dispose();
    }

    private void OnPositionTick()
    {
        _playbackController.RefreshPosition();
        _externalMediaProvider.Refresh();
    }

    private void OnOpenFileRequested()
    {
        bool wasPopoverOpen = _statusBarController.IsPopoverOpen;
        string[] filePaths = _filePicker.PickFiles();
        if (filePaths.Length == 0)
            return;

        _ = _playbackController.OpenFilesAsync(filePaths);

        if (wasPopoverOpen)
            _statusBarController.ShowPopover();
    }

    private void OnLibraryRequested()
    {
        CGRect anchorRect = _statusBarController.GetStatusItemScreenRect();
        _statusBarController.ClosePopover();
        _libraryWindowController.ShowNear(anchorRect);
    }

    private void OnLibraryPlayRequested(IReadOnlyList<Track> tracks, int index) =>
        _ = _playbackController.OpenTracksAsync(tracks, index);

    private void OnMainPlayTracksRequested(IReadOnlyList<Track> tracks, int index) =>
        _ = _playbackController.OpenTracksAsync(tracks, index);

    private void OnRatingChangeRequested(string trackPath, int rating) =>
        _libraryService.SetRating(trackPath, rating);

    private void OnQueueInsertRequested(Track track) =>
        _ = _playbackController.EnqueueTrackAsync(track);

    private void OnQueueRemoveRequested(string trackPath) =>
        _ = _playbackController.RemoveFromQueueAsync(trackPath);

    private void OnPlaybackOrderToggleRequested() =>
        _playbackController.TogglePlaybackOrder();

    private void OnPreviousTrackRequested()
    {
        if (_externalControlsActive)
        {
            _externalMediaProvider.Previous();
            return;
        }

        _ = _playbackController.PlayPreviousAsync();
    }

    private void OnNextTrackRequested()
    {
        if (_externalControlsActive)
        {
            _externalMediaProvider.Next();
            return;
        }

        _ = _playbackController.PlayNextAsync();
    }

    private void OnTrackCompleted(object? sender, EventArgs e)
    {
        if (_disposed)
            return;

        if (NSThread.Current.IsMainThread)
            AdvancePlaylist();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(AdvancePlaylist);
    }

    private void AdvancePlaylist()
    {
        if (_disposed)
            return;

        _ = _playbackController.PlayNextAfterCompletionAsync();
    }

    private void OnLibraryStateChanged(object? sender, EventArgs e)
    {
        if (_disposed)
            return;

        if (NSThread.Current.IsMainThread)
            ApplyLibraryState();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(ApplyLibraryState);
    }

    private void ApplyLibraryState()
    {
        if (_disposed)
            return;

        _libraryWindowController.ApplyLibraryState(_libraryService.State);
        _mainView.ApplyLibraryState(_libraryService.State);
    }

    private void OnWinterModeChanged(object? sender, EventArgs e)
    {
        if (_disposed)
            return;

        AppColors.WinterMode = _winterMode.IsEnabled;
        _mainView.ApplyWinterMode(_winterMode.IsEnabled);
        _libraryWindowController.ApplyTheme();
        _notchController?.ApplyWinterMode(_winterMode.IsEnabled);
    }

    private void OnPopoverWillShow()
    {
        if (_disposed)
            return;

        _mainView.CloseSettings();
        _mainView.ApplyLibraryState(_libraryService.State);
        _externalMediaProvider.Refresh();
        ApplyState();
    }

    private void TogglePlayPause()
    {
        if (_externalControlsActive)
        {
            _externalMediaProvider.TogglePlayPause();
            return;
        }

        _playbackController.TogglePlayPause();
    }

    private void SeekToFraction(double fraction)
    {
        if (_externalControlsActive)
        {
            _externalMediaProvider.SeekToFraction(fraction);
            return;
        }

        _playbackController.SeekToFraction(fraction);
    }

    private void Quit() => NSApplication.SharedApplication.Terminate(null);

    private void OnPlaybackStateChanged(object? sender, EventArgs e)
    {
        if (NSThread.Current.IsMainThread)
            ApplyState();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(ApplyState);
    }

    private void OnExternalMediaStateChanged(object? sender, EventArgs e)
    {
        if (NSThread.Current.IsMainThread)
            ApplyState();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(ApplyState);
    }

    private void OnVolumeChanged(float volume)
    {
        _systemVolumeProvider.Volume = volume;
        _mainView.ApplyVolume(volume);
    }

    private void UpdateNotchAudio()
    {
        if (_notchController is null)
            return;

        AudioReactiveFrame frame;
        if (_externalControlsActive)
        {
            ExternalMediaState externalState = _externalMediaProvider.State;
            if (externalState.IsActive && externalState.IsPlaying)
            {
                _externalFrameSource.SetActive(true);
                frame = _externalFrameSource.Update();
            }
            else
            {
                _externalFrameSource.SetActive(false);
                frame = AudioReactiveFrame.Silence;
            }
        }
        else
        {
            _externalFrameSource.SetActive(false);
            frame = _playbackController.AudioFrame;
        }

        _notchController.UpdateAudioFrame(frame, _systemVolumeProvider.Volume);
    }

    private void OnExternalSkipBackwardRequested() =>
        _externalMediaProvider.SkipBackward();

    private void OnExternalSkipForwardRequested() =>
        _externalMediaProvider.SkipForward();

    private void OnExternalShuffleRequested() =>
        _externalMediaProvider.ToggleShuffle();

    private void OnExternalRepeatRequested() =>
        _externalMediaProvider.ToggleRepeat();

    private void OnExternalStopRequested() =>
        _externalMediaProvider.Stop();

    private void ApplyState()
    {
        if (_disposed)
            return;

        PlaybackState localState = _playbackController.State;
        bool localEngaged = localState.Track is not null
            && localState.Status is PlaybackStatus.Playing or PlaybackStatus.Loading;
        if (localEngaged != _localPlaybackEngaged)
        {
            _localPlaybackEngaged = localEngaged;
            _externalMediaProvider.SetLocalPlaybackActive(localEngaged);
        }

        ExternalMediaState externalState = _externalMediaProvider.State;
        _externalControlsActive = externalState.IsActive && !localEngaged;
        PlaybackState displayState = _externalControlsActive
            ? CreateExternalPlaybackState(externalState)
            : localState;

        _mainView.ApplyPlaybackState(localState);
        _mainView.ApplyExternalMediaState(
            _externalControlsActive ? externalState : ExternalMediaState.Empty,
            _systemVolumeProvider.Volume);
        _libraryWindowController.ApplyPlaybackState(localState);
        _notchController?.ApplyState(displayState);
    }

    private static PlaybackState CreateExternalPlaybackState(ExternalMediaState external)
    {
        string applicationName = UiText.FormatExternalSource(external.ApplicationName);
        Track track = new(
            $"{ExternalTrackPathPrefix}{external.BundleIdentifier ?? applicationName}",
            UiText.FormatExternalTitle(external),
            UiText.FormatExternalSubtitle(external),
            applicationName,
            external.Duration,
            external.Artwork);

        return new PlaybackState(
            track,
            external.IsPlaying ? PlaybackStatus.Playing : PlaybackStatus.Paused,
            external.Position)
        {
            CanGoPrevious = external.CanGoPrevious,
            CanGoNext = external.CanGoNext
        };
    }
}
