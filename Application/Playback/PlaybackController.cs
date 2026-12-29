using SoundBar.Application.Abstractions;
using SoundBar.Application.Models;
using SoundBar.Domain.Playback;

namespace SoundBar.Application.Playback;

public sealed class PlaybackController : IDisposable
{
    private static readonly TimeSpan EndEpsilon = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan PositionRefreshThreshold = TimeSpan.FromMilliseconds(40);

    private readonly IAudioPlayer _player;
    private readonly ITrackMetadataProvider _metadataProvider;
    private readonly object _sync = new();

    private PlaybackState _state = PlaybackState.Empty;
    private int _loadVersion;
    private bool _hasLoadedTrack;
    private bool _disposed;

    public PlaybackController(IAudioPlayer player, ITrackMetadataProvider metadataProvider)
    {
        _player = player;
        _metadataProvider = metadataProvider;

        _player.PlaybackCompleted += OnPlaybackCompleted;
        _player.PlaybackFailed += OnPlaybackFailed;
    }

    public event EventHandler? StateChanged;

    public AudioReactiveFrame AudioFrame => _player.AudioFrame;

    public PlaybackState State
    {
        get
        {
            lock (_sync)
                return _state;
        }
    }

    public async Task LoadAndPlayAsync(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int version = Interlocked.Increment(ref _loadVersion);
        lock (_sync)
        {
            _hasLoadedTrack = false;
            _state = new PlaybackState(null, PlaybackStatus.Loading, TimeSpan.Zero);
        }
        NotifyStateChanged();

        AudioLoadResult loadResult = _player.Load(filePath);
        if (version != Volatile.Read(ref _loadVersion))
            return;

        if (!loadResult.IsSuccess)
        {
            SetState(new PlaybackState(null, PlaybackStatus.Failed, TimeSpan.Zero, loadResult.Error));
            return;
        }

        Track track = new Track(
            filePath,
            ResolveFallbackTitle(filePath),
            Artist: null,
            Album: null,
            loadResult.Duration);

        bool playSucceeded;

        lock (_sync)
        {
            if (version != _loadVersion)
                return;

            playSucceeded = _player.Play();
            if (!playSucceeded)
            {
                _player.Stop();
                _state = new PlaybackState(track, PlaybackStatus.Failed, TimeSpan.Zero, PlaybackError.PlaybackFailed);
            }
            else
            {
                _hasLoadedTrack = true;
                _state = new PlaybackState(track, PlaybackStatus.Playing, TimeSpan.Zero);
            }
        }
        NotifyStateChanged();

        if (!playSucceeded)
            return;

        await ApplyMetadataAsync(filePath, version).ConfigureAwait(false);
    }

    public void TogglePlayPause()
    {
        bool notify = false;

        lock (_sync)
        {
            if (_disposed || !_hasLoadedTrack || _state.Track is null)
                return;

            switch (_state.Status)
            {
                case PlaybackStatus.Playing:
                    _player.Pause();
                    _state = _state with { Status = PlaybackStatus.Paused, Position = _player.Position };
                    notify = true;
                    break;

                case PlaybackStatus.Paused:
                    if (_state.Position >= _state.Track.Duration - EndEpsilon)
                        _player.Position = TimeSpan.Zero;

                    if (_player.Play())
                    {
                        _state = _state with
                        {
                            Status = PlaybackStatus.Playing,
                            Position = _player.Position,
                            Error = PlaybackError.None
                        };
                    }
                    else
                    {
                        _hasLoadedTrack = false;
                        _state = _state with { Status = PlaybackStatus.Failed, Error = PlaybackError.PlaybackFailed };
                    }

                    notify = true;
                    break;
            }
        }

        if (notify)
            NotifyStateChanged();
    }

    public void SeekToFraction(double fraction)
    {
        double clampedFraction = Math.Clamp(fraction, 0, 1);
        TimeSpan target;

        lock (_sync)
        {
            if (_disposed || !_hasLoadedTrack || _state.Track is null)
                return;

            target = TimeSpan.FromTicks((long)(_state.Track.Duration.Ticks * clampedFraction));
        }

        SeekTo(target);
    }

    public void Skip(TimeSpan offset)
    {
        TimeSpan target;

        lock (_sync)
        {
            if (_disposed || !_hasLoadedTrack || _state.Track is null)
                return;

            TimeSpan position = _state.Position + offset;
            target = position < TimeSpan.Zero
                ? TimeSpan.Zero
                : position > _state.Track.Duration
                    ? _state.Track.Duration
                    : position;
        }

        SeekTo(target);
    }

    public void RefreshPosition()
    {
        bool notify = false;

        lock (_sync)
        {
            if (_disposed || !_hasLoadedTrack || _state.Status != PlaybackStatus.Playing || _state.Track is null)
                return;

            TimeSpan position = _player.Position;
            if (position < TimeSpan.Zero)
                position = TimeSpan.Zero;
            else if (position > _state.Track.Duration)
                position = _state.Track.Duration;

            if (Math.Abs((position - _state.Position).TotalMilliseconds) < PositionRefreshThreshold.TotalMilliseconds)
                return;

            _state = _state with { Position = position };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            Interlocked.Increment(ref _loadVersion);
        }

        _player.PlaybackCompleted -= OnPlaybackCompleted;
        _player.PlaybackFailed -= OnPlaybackFailed;
        _player.Dispose();
    }

    private void SeekTo(TimeSpan target)
    {
        bool notify = false;

        lock (_sync)
        {
            if (_disposed || !_hasLoadedTrack || _state.Track is null)
                return;

            TimeSpan clamped = target < TimeSpan.Zero
                ? TimeSpan.Zero
                : target > _state.Track.Duration
                    ? _state.Track.Duration
                    : target;

            _player.Position = clamped;
            _state = _state with { Position = clamped };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();
    }

    private async Task ApplyMetadataAsync(string filePath, int version)
    {
        TrackMetadata metadata;
        try
        {
            metadata = await _metadataProvider.ReadAsync(filePath).ConfigureAwait(false);
        }
        catch
        {
            return;
        }

        bool notify = false;

        lock (_sync)
        {
            if (_disposed || version != _loadVersion || _state.Track is null || _state.Track.FilePath != filePath)
                return;

            Track currentTrack = _state.Track;
            Track enrichedTrack = currentTrack with
            {
                Title = string.IsNullOrWhiteSpace(metadata.Title) ? currentTrack.Title : metadata.Title.Trim(),
                Artist = string.IsNullOrWhiteSpace(metadata.Artist) ? null : metadata.Artist.Trim(),
                Album = string.IsNullOrWhiteSpace(metadata.Album) ? null : metadata.Album.Trim(),
                Artwork = metadata.Artwork
            };

            _state = _state with { Track = enrichedTrack };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();
    }

    private void OnPlaybackCompleted(object? sender, EventArgs e)
    {
        bool notify = false;

        lock (_sync)
        {
            if (_disposed || _state.Track is null)
                return;

            if (_state.Status is PlaybackStatus.Playing or PlaybackStatus.Paused)
            {
                _state = _state with { Status = PlaybackStatus.Paused, Position = _state.Track.Duration };
                notify = true;
            }
        }

        if (notify)
            NotifyStateChanged();
    }

    private void OnPlaybackFailed(object? sender, PlaybackFailedEventArgs e)
    {
        bool notify = false;

        lock (_sync)
        {
            if (_disposed || _state.Track is null)
                return;

            _hasLoadedTrack = false;
            _state = _state with { Status = PlaybackStatus.Failed, Error = e.Error };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();
    }

    private void SetState(PlaybackState state)
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _state = state;
        }

        NotifyStateChanged();
    }

    private void NotifyStateChanged()
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string ResolveFallbackTitle(string filePath)
    {
        string title = Path.GetFileNameWithoutExtension(filePath);
        return string.IsNullOrWhiteSpace(title) ? filePath : title;
    }
}
