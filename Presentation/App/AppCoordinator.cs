using SoundBar.Application.Abstractions;
using SoundBar.Application.Library;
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
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan AudioRefreshInterval = TimeSpan.FromSeconds(1.0 / 60.0);

    private readonly PlaybackController _playbackController;
    private readonly LibraryService _libraryService;
    private readonly ISystemVolumeProvider _systemVolumeProvider;
    private readonly WinterModeSettings _winterMode;
    private readonly HotkeySettings _hotkeys;
    private readonly MainPlayerView _mainView;
    private readonly LibraryWindowController _libraryWindowController;
    private readonly StatusBarController _statusBarController;
    private readonly NotchController? _notchController;
    private readonly AudioFilePicker _filePicker = new();
    private readonly NSTimer _positionTimer;
    private readonly NSTimer? _audioTimer;
    private bool _disposed;

    public AppCoordinator(
        PlaybackController playbackController,
        LibraryService libraryService,
        LibraryDisplaySettings displaySettings,
        ISystemVolumeProvider systemVolumeProvider,
        WinterModeSettings winterMode,
        HotkeySettings hotkeys)
    {
        _playbackController = playbackController;
        _libraryService = libraryService;
        _systemVolumeProvider = systemVolumeProvider;
        _winterMode = winterMode;
        _hotkeys = hotkeys;
        _playbackController.StateChanged += OnPlaybackStateChanged;
        _playbackController.TrackCompleted += OnTrackCompleted;
        _libraryService.StateChanged += OnLibraryStateChanged;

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
        _winterMode.Changed += OnWinterModeChanged;

        _libraryWindowController = new LibraryWindowController(libraryService);
        _libraryWindowController.PlayRequested += OnLibraryPlayRequested;
        _libraryWindowController.ApplyLibraryState(_libraryService.State);

        _statusBarController = new StatusBarController(_mainView);
        _statusBarController.PopoverWillShow += OnPopoverWillShow;
        _notchController?.Show();

        ApplyLibraryState();
        ApplyState();
        _ = _libraryService.InitializeAsync();
        _positionTimer = CommonModeTimer.Create(
            PositionRefreshInterval,
            _ => _playbackController.RefreshPosition());
        _audioTimer = _notchController is not null
            ? CommonModeTimer.Create(
                AudioRefreshInterval,
                _ => _notchController.UpdateAudioFrame(
                    _playbackController.AudioFrame,
                    _systemVolumeProvider.Volume))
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
        _mainView.PlayTracksRequested -= OnMainPlayTracksRequested;
        _mainView.RatingChangeRequested -= OnRatingChangeRequested;
        _mainView.QueueInsertRequested -= OnQueueInsertRequested;
        _mainView.QueueRemoveRequested -= OnQueueRemoveRequested;
        _mainView.PlaybackOrderToggleRequested -= OnPlaybackOrderToggleRequested;
        _winterMode.Changed -= OnWinterModeChanged;
        _libraryWindowController.PlayRequested -= OnLibraryPlayRequested;
        _libraryWindowController.Dispose();
        _statusBarController.PopoverWillShow -= OnPopoverWillShow;
        _notchController?.Dispose();
        _statusBarController.Dispose();
        _playbackController.Dispose();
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

    private void OnPreviousTrackRequested() =>
        _ = _playbackController.PlayPreviousAsync();

    private void OnNextTrackRequested() =>
        _ = _playbackController.PlayNextAsync();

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
        _mainView.ApplyTheme();
        _libraryWindowController.ApplyTheme();
        _notchController?.ApplyWinterMode(_winterMode.IsEnabled);
    }

    private void OnPopoverWillShow()
    {
        if (_disposed)
            return;

        _mainView.CloseSettings();
        _mainView.ApplyLibraryState(_libraryService.State);
        ApplyState();
    }

    private void TogglePlayPause() => _playbackController.TogglePlayPause();

    private void SeekToFraction(double fraction) => _playbackController.SeekToFraction(fraction);

    private void Quit() => NSApplication.SharedApplication.Terminate(null);

    private void OnPlaybackStateChanged(object? sender, EventArgs e)
    {
        if (NSThread.Current.IsMainThread)
            ApplyState();
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(ApplyState);
    }

    private void ApplyState()
    {
        if (_disposed)
            return;

        PlaybackState state = _playbackController.State;
        _mainView.ApplyPlaybackState(state);
        _libraryWindowController.ApplyPlaybackState(state);
        _notchController?.ApplyState(state);
    }
}
