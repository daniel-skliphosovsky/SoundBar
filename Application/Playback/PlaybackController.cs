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
    private IReadOnlyList<Track> _playlist = Array.Empty<Track>();
    private IReadOnlyList<Track> _queue = Array.Empty<Track>();
    private PlaybackOrder _order = PlaybackOrder.Playlist;
    private readonly List<int> _shuffleBag = new();
    private readonly Stack<int> _shuffleHistory = new();
    private int _playlistIndex = -1;
    private int _currentPlaylistIndex = -1;
    private Track? _currentTrack;
    private Track? _pendingTrack;
    private int _pendingPlaylistIndex = -1;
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

    public event EventHandler? TrackCompleted;

    public AudioReactiveFrame AudioFrame => _player.AudioFrame;

    public PlaybackState State
    {
        get
        {
            lock (_sync)
                return _state;
        }
    }

    public async Task OpenFilesAsync(IReadOnlyList<string> filePaths)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Track[] playlist = BuildFallbackTracks(filePaths);
        if (playlist.Length == 0)
            return;

        await OpenPlaylistAsync(playlist, 0).ConfigureAwait(false);
    }

    public async Task OpenTracksAsync(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Track[] playlist = NormalizeTracks(tracks);
        if (playlist.Length == 0)
            return;

        int clampedIndex = Math.Clamp(startIndex, 0, playlist.Length - 1);
        await OpenPlaylistAsync(playlist, clampedIndex).ConfigureAwait(false);
    }

    private async Task OpenPlaylistAsync(Track[] playlist, int startIndex)
    {
        int version;
        lock (_sync)
        {
            if (_disposed)
                return;

            _playlist = playlist;
            _playlistIndex = startIndex;
            _queue = Array.Empty<Track>();
            _shuffleBag.Clear();
            _shuffleHistory.Clear();
            version = BeginLoadLocked(playlist[startIndex], startIndex);
        }
        NotifyStateChanged();

        await LoadCurrentTrackAsync(version).ConfigureAwait(false);
    }

    public Task AddFilesAsync(IReadOnlyList<string> filePaths)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Track[] incoming = BuildFallbackTracks(filePaths);
        if (incoming.Length == 0)
            return Task.CompletedTask;

        bool shouldOpenPlaylist;
        bool notify = false;

        lock (_sync)
        {
            if (_disposed)
                return Task.CompletedTask;

            shouldOpenPlaylist = _playlist.Count == 0;
            if (!shouldOpenPlaylist)
            {
                HashSet<string> existingPaths = new(
                    _playlist.Select(track => track.FilePath),
                    StringComparer.Ordinal);
                Track[] appended = incoming
                    .Where(track => existingPaths.Add(track.FilePath))
                    .ToArray();

                if (appended.Length > 0)
                {
                    _playlist = _playlist.Concat(appended).ToArray();
                    _state = _state with { Playlist = _playlist, PlaylistIndex = _playlistIndex };
                    notify = true;
                }
            }
        }

        if (shouldOpenPlaylist)
            return OpenFilesAsync(filePaths);

        if (notify)
            NotifyStateChanged();

        return Task.CompletedTask;
    }

    public Task EnqueueTrackAsync(Track track)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (track is null || string.IsNullOrWhiteSpace(track.FilePath))
            return Task.CompletedTask;

        bool shouldOpen;
        bool notify = false;

        lock (_sync)
        {
            if (_disposed)
                return Task.CompletedTask;

            shouldOpen = _playlist.Count == 0 && _currentTrack is null;
            if (!shouldOpen)
            {
                if (string.Equals(_currentTrack?.FilePath, track.FilePath, StringComparison.Ordinal))
                    return Task.CompletedTask;

                if (_queue.Any(existing => string.Equals(
                        existing.FilePath,
                        track.FilePath,
                        StringComparison.Ordinal)))
                {
                    return Task.CompletedTask;
                }

                Track queuedTrack = track;
                int playlistIndex = FindPlaylistIndexLocked(track.FilePath);
                if (playlistIndex >= 0)
                    queuedTrack = _playlist[playlistIndex];

                _queue = _queue.Append(queuedTrack).ToArray();
                _state = _state with { Queue = _queue };
                notify = true;
            }
        }

        if (shouldOpen)
            return OpenTracksAsync(new[] { track }, 0);

        if (notify)
            NotifyStateChanged();

        return Task.CompletedTask;
    }

    public Task RemoveFromQueueAsync(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(filePath))
            return Task.CompletedTask;

        bool notify = false;
        lock (_sync)
        {
            if (_disposed)
                return Task.CompletedTask;

            int index = -1;
            for (int candidate = 0; candidate < _queue.Count; candidate++)
            {
                if (string.Equals(_queue[candidate].FilePath, filePath, StringComparison.Ordinal))
                {
                    index = candidate;
                    break;
                }
            }

            if (index < 0)
                return Task.CompletedTask;

            List<Track> remaining = new(_queue.Count - 1);
            for (int candidate = 0; candidate < _queue.Count; candidate++)
            {
                if (candidate != index)
                    remaining.Add(_queue[candidate]);
            }

            _queue = remaining.ToArray();
            _state = _state with { Queue = _queue };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();

        return Task.CompletedTask;
    }

    public void TogglePlaybackOrder()
    {
        bool notify = false;
        lock (_sync)
        {
            if (_disposed)
                return;

            _order = _order == PlaybackOrder.Playlist
                ? PlaybackOrder.Shuffle
                : PlaybackOrder.Playlist;
            _shuffleBag.Clear();
            _shuffleHistory.Clear();
            _state = _state with
            {
                Order = _order,
                CanGoPrevious = CanGoPreviousLocked()
            };
            notify = true;
        }

        if (notify)
            NotifyStateChanged();
    }

    public async Task PlayAtIndexAsync(int index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int version;
        lock (_sync)
        {
            if (_disposed || index < 0 || index >= _playlist.Count)
                return;

            if (_order == PlaybackOrder.Shuffle
                && _playlistIndex >= 0
                && _playlistIndex < _playlist.Count
                && _playlistIndex != index)
            {
                _shuffleHistory.Push(_playlistIndex);
            }

            RemoveFromShuffleBagLocked(index);
            _playlistIndex = index;
            version = BeginLoadLocked(_playlist[index], index);
        }
        NotifyStateChanged();

        await LoadCurrentTrackAsync(version).ConfigureAwait(false);
    }

    public Task PlayNextAsync() => AdvanceNextAsync(requireCompleted: false);

    public Task PlayPreviousAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int version;
        lock (_sync)
        {
            if (_disposed)
                return Task.CompletedTask;

            int previousIndex = -1;
            if (_order == PlaybackOrder.Shuffle)
            {
                while (_shuffleHistory.Count > 0)
                {
                    int candidate = _shuffleHistory.Pop();
                    if (candidate >= 0 && candidate < _playlist.Count)
                    {
                        previousIndex = candidate;
                        break;
                    }
                }

                if (previousIndex < 0)
                    return Task.CompletedTask;

                if (_playlistIndex >= 0
                    && _playlistIndex < _playlist.Count
                    && !_shuffleBag.Contains(_playlistIndex))
                {
                    _shuffleBag.Add(_playlistIndex);
                }
            }
            else
            {
                if (_playlistIndex <= 0 || _playlistIndex >= _playlist.Count)
                    return Task.CompletedTask;

                previousIndex = _playlistIndex - 1;
            }

            _playlistIndex = previousIndex;
            version = BeginLoadLocked(_playlist[previousIndex], previousIndex);
        }

        NotifyStateChanged();
        return LoadCurrentTrackAsync(version);
    }

    public Task PlayNextAfterCompletionAsync() => AdvanceNextAsync(requireCompleted: true);

    private Task AdvanceNextAsync(bool requireCompleted)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int version;
        lock (_sync)
        {
            if (_disposed)
                return Task.CompletedTask;

            if (requireCompleted
                && (_state.Track is null
                    || _state.Status != PlaybackStatus.Paused
                    || _state.Position < _state.Track.Duration - EndEpsilon))
            {
                return Task.CompletedTask;
            }

            Track target;
            int targetPlaylistIndex;
            if (!TryTakeQueueTargetLocked(out target, out targetPlaylistIndex))
            {
                int nextIndex = PickNextPlaylistIndexLocked();
                if (nextIndex < 0)
                    return Task.CompletedTask;

                if (_order == PlaybackOrder.Shuffle
                    && _playlistIndex >= 0
                    && _playlistIndex < _playlist.Count)
                {
                    _shuffleHistory.Push(_playlistIndex);
                }

                _playlistIndex = nextIndex;
                targetPlaylistIndex = nextIndex;
                target = _playlist[nextIndex];
            }

            version = BeginLoadLocked(target, targetPlaylistIndex);
        }

        NotifyStateChanged();
        return LoadCurrentTrackAsync(version);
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

    private async Task LoadCurrentTrackAsync(int version)
    {
        string filePath;
        Track fallbackTrack;
        int targetPlaylistIndex;

        lock (_sync)
        {
            if (_disposed || version != _loadVersion || _pendingTrack is null)
                return;

            fallbackTrack = _pendingTrack;
            targetPlaylistIndex = _pendingPlaylistIndex;
            filePath = fallbackTrack.FilePath;
        }

        AudioLoadResult loadResult = _player.Load(filePath);
        if (version != Volatile.Read(ref _loadVersion))
            return;

        if (!loadResult.IsSuccess)
        {
            lock (_sync)
            {
                if (_disposed || version != _loadVersion)
                    return;

                _currentTrack = null;
                _currentPlaylistIndex = -1;
                _state = CreateState(null, PlaybackStatus.Failed, loadResult.Error);
            }
            NotifyStateChanged();
            return;
        }

        Track track = fallbackTrack with { Duration = loadResult.Duration };
        bool playSucceeded;

        lock (_sync)
        {
            if (_disposed || version != _loadVersion)
                return;

            bool inPlaylist = targetPlaylistIndex >= 0
                && targetPlaylistIndex < _playlist.Count
                && string.Equals(
                    _playlist[targetPlaylistIndex].FilePath,
                    track.FilePath,
                    StringComparison.Ordinal);
            if (inPlaylist)
            {
                _playlist = ReplacePlaylistTrack(_playlist, targetPlaylistIndex, track);
                _currentPlaylistIndex = targetPlaylistIndex;
            }
            else
            {
                _currentPlaylistIndex = -1;
            }

            _currentTrack = track;
            playSucceeded = _player.Play();
            if (!playSucceeded)
            {
                _player.Stop();
                _hasLoadedTrack = false;
                _currentTrack = null;
                _currentPlaylistIndex = -1;
                _state = CreateState(track, PlaybackStatus.Failed, PlaybackError.PlaybackFailed);
            }
            else
            {
                _hasLoadedTrack = true;
                _state = CreateState(track, PlaybackStatus.Playing);
            }
        }
        NotifyStateChanged();

        if (!playSucceeded)
            return;

        await ApplyMetadataAsync(filePath, version).ConfigureAwait(false);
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
            if (_disposed
                || version != _loadVersion
                || _currentTrack is null
                || _currentTrack.FilePath != filePath)
            {
                return;
            }

            Track currentTrack = _currentTrack;
            Track enrichedTrack = currentTrack with
            {
                Title = string.IsNullOrWhiteSpace(metadata.Title) ? currentTrack.Title : metadata.Title.Trim(),
                Artist = string.IsNullOrWhiteSpace(currentTrack.Artist)
                    ? string.IsNullOrWhiteSpace(metadata.Artist) ? null : metadata.Artist.Trim()
                    : currentTrack.Artist,
                Album = string.IsNullOrWhiteSpace(currentTrack.Album)
                    ? string.IsNullOrWhiteSpace(metadata.Album) ? null : metadata.Album.Trim()
                    : currentTrack.Album,
                Artwork = metadata.Artwork
            };

            if (_currentPlaylistIndex >= 0
                && _currentPlaylistIndex < _playlist.Count
                && string.Equals(
                    _playlist[_currentPlaylistIndex].FilePath,
                    filePath,
                    StringComparison.Ordinal))
            {
                _playlist = ReplacePlaylistTrack(_playlist, _currentPlaylistIndex, enrichedTrack);
            }

            _currentTrack = enrichedTrack;
            _state = _state with
            {
                Track = enrichedTrack,
                Playlist = _playlist,
                PlaylistIndex = _playlistIndex,
                Queue = _queue,
                Order = _order
            };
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
        {
            NotifyStateChanged();
            TrackCompleted?.Invoke(this, EventArgs.Empty);
        }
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

    private PlaybackState CreateState(
        Track? track,
        PlaybackStatus status,
        PlaybackError error = PlaybackError.None) =>
        new(track, status, TimeSpan.Zero, error)
        {
            Playlist = _playlist,
            PlaylistIndex = _playlistIndex,
            Queue = _queue,
            Order = _order,
            CanGoPrevious = CanGoPreviousLocked()
        };

    private bool CanGoPreviousLocked() =>
        _order == PlaybackOrder.Shuffle
            ? _shuffleHistory.Count > 0
            : _playlistIndex > 0 && _playlistIndex < _playlist.Count;

    private int BeginLoadLocked(Track track, int playlistIndex)
    {
        _hasLoadedTrack = false;
        _currentTrack = null;
        _currentPlaylistIndex = playlistIndex;
        _pendingTrack = track;
        _pendingPlaylistIndex = playlistIndex;
        int version = Interlocked.Increment(ref _loadVersion);
        _state = CreateState(null, PlaybackStatus.Loading);
        return version;
    }

    private bool TryTakeQueueTargetLocked(out Track track, out int playlistIndex)
    {
        track = null!;
        playlistIndex = -1;
        if (_queue.Count == 0)
            return false;

        Track queued = _queue[0];
        _queue = _queue.Skip(1).ToArray();
        int match = FindPlaylistIndexLocked(queued.FilePath);
        if (match >= 0)
        {
            playlistIndex = match;
            _playlistIndex = match;
            RemoveFromShuffleBagLocked(match);
            track = _playlist[match];
        }
        else
        {
            track = queued;
        }

        return true;
    }

    private int PickNextPlaylistIndexLocked()
    {
        if (_playlist.Count == 0)
            return -1;

        if (_order == PlaybackOrder.Shuffle)
        {
            if (_playlist.Count <= 1)
                return -1;

            if (_shuffleBag.Count == 0)
                FillShuffleBagLocked();

            int position = _shuffleBag.FindIndex(index => index != _playlistIndex);
            if (position < 0)
            {
                FillShuffleBagLocked();
                position = _shuffleBag.FindIndex(index => index != _playlistIndex);
            }

            if (position < 0)
                return -1;

            int nextIndex = _shuffleBag[position];
            _shuffleBag.RemoveAt(position);
            return nextIndex;
        }

        if (_playlistIndex < 0)
            return 0;

        return _playlistIndex + 1 < _playlist.Count
            ? _playlistIndex + 1
            : -1;
    }

    private void FillShuffleBagLocked()
    {
        _shuffleBag.Clear();
        for (int index = 0; index < _playlist.Count; index++)
            _shuffleBag.Add(index);

        for (int index = _shuffleBag.Count - 1; index > 0; index--)
        {
            int swapIndex = Random.Shared.Next(index + 1);
            (_shuffleBag[index], _shuffleBag[swapIndex]) = (_shuffleBag[swapIndex], _shuffleBag[index]);
        }
    }

    private void RemoveFromShuffleBagLocked(int index) => _shuffleBag.Remove(index);

    private int FindPlaylistIndexLocked(string filePath)
    {
        for (int index = 0; index < _playlist.Count; index++)
        {
            if (string.Equals(_playlist[index].FilePath, filePath, StringComparison.Ordinal))
                return index;
        }

        return -1;
    }

    private void NotifyStateChanged()
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static Track[] BuildFallbackTracks(IReadOnlyList<string> filePaths)
    {
        List<Track> tracks = new();
        HashSet<string> seenPaths = new(StringComparer.Ordinal);

        foreach (string filePath in filePaths)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !seenPaths.Add(filePath))
                continue;

            tracks.Add(new Track(
                filePath,
                ResolveFallbackTitle(filePath),
                Artist: null,
                Album: null,
                TimeSpan.Zero));
        }

        return tracks.ToArray();
    }

    private static Track[] NormalizeTracks(IReadOnlyList<Track> tracks)
    {
        List<Track> normalized = new();
        HashSet<string> seenPaths = new(StringComparer.Ordinal);

        foreach (Track track in tracks)
        {
            if (track is null
                || string.IsNullOrWhiteSpace(track.FilePath)
                || !seenPaths.Add(track.FilePath))
            {
                continue;
            }

            normalized.Add(track);
        }

        return normalized.ToArray();
    }

    private static IReadOnlyList<Track> ReplacePlaylistTrack(
        IReadOnlyList<Track> playlist,
        int index,
        Track track)
    {
        Track[] updated = playlist.ToArray();
        updated[index] = track;
        return updated;
    }

    private static string ResolveFallbackTitle(string filePath)
    {
        string title = Path.GetFileNameWithoutExtension(filePath);
        return string.IsNullOrWhiteSpace(title) ? filePath : title;
    }
}
