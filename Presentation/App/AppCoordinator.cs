using SoundBar.Application.Playback;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Notch;
using SoundBar.Presentation.Player;
using SoundBar.Presentation.Services;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.StatusBar;

namespace SoundBar.Presentation.App;

internal sealed class AppCoordinator : IDisposable
{
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan AudioRefreshInterval = TimeSpan.FromSeconds(1.0 / 60.0);

    private readonly PlaybackController _playbackController;
    private readonly MainPlayerView _mainView;
    private readonly StatusBarController _statusBarController;
    private readonly NotchController? _notchController;
    private readonly AudioFilePicker _filePicker = new();
    private readonly NSTimer _positionTimer;
    private readonly NSTimer? _audioTimer;
    private bool _disposed;

    public AppCoordinator(PlaybackController playbackController)
    {
        _playbackController = playbackController;
        _playbackController.StateChanged += OnPlaybackStateChanged;

        _notchController = NotchController.TryCreate();
        _notchController?.TogglePlayPauseRequested += TogglePlayPause;
        _notchController?.SeekRequested += SeekToFraction;

        _mainView = new MainPlayerView();
        _mainView.OpenFileRequested += OnOpenFileRequested;
        _mainView.TogglePlayPauseRequested += TogglePlayPause;
        _mainView.SeekRequested += SeekToFraction;
        _mainView.SkipRequested += Skip;
        _mainView.QuitRequested += Quit;

        _statusBarController = new StatusBarController(_mainView);
        _notchController?.Show();

        ApplyState();
        _positionTimer = CommonModeTimer.Create(
            PositionRefreshInterval,
            _ => _playbackController.RefreshPosition());
        _audioTimer = _notchController is not null
            ? CommonModeTimer.Create(
                AudioRefreshInterval,
                _ => _notchController.UpdateAudioFrame(_playbackController.AudioFrame))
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
        _notchController?.Dispose();
        _statusBarController.Dispose();
        _playbackController.Dispose();
    }

    private void OnOpenFileRequested()
    {
        bool wasPopoverOpen = _statusBarController.IsPopoverOpen;
        string? filePath = _filePicker.PickFile();
        if (filePath is null)
            return;

        _ = _playbackController.LoadAndPlayAsync(filePath);

        if (wasPopoverOpen)
            _statusBarController.ShowPopover();
    }

    private void TogglePlayPause() => _playbackController.TogglePlayPause();

    private void SeekToFraction(double fraction) => _playbackController.SeekToFraction(fraction);

    private void Skip(TimeSpan interval) => _playbackController.Skip(interval);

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
        _mainView.ApplyState(state);
        _notchController?.ApplyState(state);
    }
}
