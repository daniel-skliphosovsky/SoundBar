using SoundBar.Application.Abstractions;
using SoundBar.Domain.Library;
using SoundBar.Domain.Playback;

namespace SoundBar.Application.Library;

public sealed class LibraryService
{
    private readonly ILibraryStore _store;
    private readonly IFolderScanner _scanner;
    private readonly object _sync = new();

    private IReadOnlyList<FolderSource> _folders;
    private IReadOnlyList<CustomPlaylist> _playlists;
    private readonly Dictionary<string, int> _ratings;
    private readonly Dictionary<string, IReadOnlyList<LibraryTrack>> _folderTracks = new();
    private readonly Dictionary<string, LibraryTrack> _externalTracks = new(StringComparer.Ordinal);
    private int _activeScans;

    public LibraryService(ILibraryStore store, IFolderScanner scanner)
    {
        _store = store;
        _scanner = scanner;

        LibraryDocument document = store.Load();
        _folders = NormalizeFolders(document.Folders);
        _playlists = NormalizePlaylists(document.Playlists);
        _ratings = NormalizeRatings(document.Ratings);

        foreach (FolderSource folder in _folders)
        {
            if (document.FolderTracks is not null
                && document.FolderTracks.TryGetValue(folder.Id, out IReadOnlyList<LibraryTrack>? cached)
                && cached is not null)
            {
                _folderTracks[folder.Id] = cached
                    .Where(track => track is not null)
                    .ToArray();
            }
            else
            {
                _folderTracks[folder.Id] = Array.Empty<LibraryTrack>();
            }
        }

        if (document.ExternalTracks is not null)
        {
            foreach (LibraryTrack track in document.ExternalTracks)
            {
                if (track is not null && !string.IsNullOrWhiteSpace(track.FilePath))
                    _externalTracks[track.FilePath] = track;
            }
        }

        // Keep saved custom playlist entries visible until the user re-adds them or plays them.
        foreach (string path in _playlists.SelectMany(playlist => playlist.TrackPaths))
        {
            if (_externalTracks.ContainsKey(path) || ContainsLibraryTrackLocked(path))
                continue;

            string title = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(title))
                title = path;

            _externalTracks[path] = new LibraryTrack(
                path,
                title,
                null,
                null,
                TimeSpan.Zero);
        }
    }

    public event EventHandler? StateChanged;

    public LibraryState State
    {
        get
        {
            lock (_sync)
                return CreateStateLocked();
        }
    }

    public async Task<bool> AddFileToPlaylistAsync(string playlistId, string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(filePath);
        }
        catch
        {
            return false;
        }

        if (!File.Exists(normalizedPath) || !AudioFileFormats.IsSupported(normalizedPath))
            return false;

        lock (_sync)
        {
            if (IndexOfPlaylistLocked(playlistId) < 0)
                return false;
        }

        LibraryTrack? scannedTrack = null;
        try
        {
            scannedTrack = await _scanner.ScanFileAsync(normalizedPath).ConfigureAwait(false);
        }
        catch
        {
        }

        if (scannedTrack is null)
            return false;

        bool changed = false;
        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0)
                return false;

            CustomPlaylist playlist = _playlists[index];
            if (playlist.TrackPaths.Contains(normalizedPath, StringComparer.Ordinal))
                return false;

            CustomPlaylist updated = playlist with
            {
                TrackPaths = playlist.TrackPaths.Append(normalizedPath).ToArray()
            };
            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists[index] = updated;
            _playlists = playlists.ToArray();
            _externalTracks[normalizedPath] = scannedTrack;
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();

        return changed;
    }

    public async Task<bool> AddFolderAsync(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return false;

        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(folderPath);
        }
        catch
        {
            return false;
        }

        FolderSource source;
        lock (_sync)
        {
            source = _folders.FirstOrDefault(folder =>
                string.Equals(folder.Path, normalizedPath, StringComparison.OrdinalIgnoreCase))
                ?? new FolderSource(Guid.NewGuid().ToString("N"), normalizedPath);

            if (_folderTracks.ContainsKey(source.Id) is false)
            {
                _folders = _folders.Append(source).ToArray();
                _folderTracks[source.Id] = Array.Empty<LibraryTrack>();
                SaveLocked();
            }

            _activeScans++;
        }
        NotifyStateChanged();

        IReadOnlyList<LibraryTrack> tracks = await _scanner
            .ScanAsync(normalizedPath)
            .ConfigureAwait(false);

        lock (_sync)
        {
            if (_folders.Any(folder => folder.Id == source.Id))
            {
                _folderTracks[source.Id] = tracks;
                foreach (LibraryTrack track in tracks)
                {
                    if (_externalTracks.ContainsKey(track.FilePath))
                        _externalTracks[track.FilePath] = track;
                }
            }

            _activeScans = Math.Max(0, _activeScans - 1);
            SaveLocked();
        }
        NotifyStateChanged();
        return true;
    }

    public void RemoveFolder(string folderId)
    {
        bool changed = false;

        lock (_sync)
        {
            FolderSource? folder = _folders.FirstOrDefault(item => item.Id == folderId);
            if (folder is null)
                return;

            _folders = _folders.Where(item => item.Id != folderId).ToArray();
            _folderTracks.Remove(folderId);
            RemoveMissingPlaylistTracksLocked();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();
    }

    public CustomPlaylist? CreatePlaylist(string? name)
    {
        CustomPlaylist playlist;
        lock (_sync)
        {
            string uniqueName = CreateUniquePlaylistNameLocked(name, excludedId: null);
            playlist = new CustomPlaylist(
                Guid.NewGuid().ToString("N"),
                uniqueName,
                Array.Empty<string>());
            _playlists = _playlists.Append(playlist).ToArray();
            SaveLocked();
        }

        NotifyStateChanged();
        return playlist;
    }

    public bool RenamePlaylist(string playlistId, string? name)
    {
        bool changed = false;

        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0)
                return false;

            string uniqueName = CreateUniquePlaylistNameLocked(name, excludedId: playlistId);
            CustomPlaylist updated = _playlists[index] with { Name = uniqueName };
            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists[index] = updated;
            _playlists = playlists.ToArray();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();

        return changed;
    }

    public void DeletePlaylist(string playlistId)
    {
        bool changed = false;

        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0)
                return;

            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists.RemoveAt(index);
            _playlists = playlists.ToArray();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();
    }

    public bool AddTrackToPlaylist(string playlistId, string trackPath)
    {
        bool changed = false;

        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0 || string.IsNullOrWhiteSpace(trackPath) || !ContainsLibraryTrackLocked(trackPath))
                return false;

            CustomPlaylist playlist = _playlists[index];
            if (playlist.TrackPaths.Contains(trackPath, StringComparer.Ordinal))
                return false;

            CustomPlaylist updated = playlist with
            {
                TrackPaths = playlist.TrackPaths.Append(trackPath).ToArray()
            };
            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists[index] = updated;
            _playlists = playlists.ToArray();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();

        return changed;
    }

    public bool RemoveTrackFromPlaylist(string playlistId, string trackPath)
    {
        bool changed = false;

        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0 || string.IsNullOrWhiteSpace(trackPath))
                return false;

            CustomPlaylist playlist = _playlists[index];
            if (!playlist.TrackPaths.Contains(trackPath, StringComparer.Ordinal))
                return false;

            CustomPlaylist updated = playlist with
            {
                TrackPaths = playlist.TrackPaths
                    .Where(path => !string.Equals(path, trackPath, StringComparison.Ordinal))
                    .ToArray()
            };
            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists[index] = updated;
            _playlists = playlists.ToArray();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();

        return changed;
    }

    public bool SetRating(string trackPath, int rating)
    {
        if (string.IsNullOrWhiteSpace(trackPath))
            return false;

        int clamped = Math.Clamp(rating, 0, 5);
        bool changed = false;

        lock (_sync)
        {
            if (!ContainsLibraryTrackLocked(trackPath))
                return false;

            _ratings.TryGetValue(trackPath, out int current);
            if (current == clamped)
                return false;

            if (clamped <= 0)
                _ratings.Remove(trackPath);
            else
                _ratings[trackPath] = clamped;

            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();

        return changed;
    }

    public void SetPlaylistTracks(string playlistId, IReadOnlyList<string> trackPaths)
    {
        bool changed = false;

        lock (_sync)
        {
            int index = IndexOfPlaylistLocked(playlistId);
            if (index < 0)
                return;

            HashSet<string> availablePaths = new(
                _folderTracks.Values
                    .SelectMany(tracks => tracks)
                    .Select(track => track.FilePath)
                    .Concat(_externalTracks.Keys),
                StringComparer.Ordinal);
            HashSet<string> uniquePaths = new(StringComparer.Ordinal);
            List<string> filteredPaths = new();

            foreach (string trackPath in trackPaths)
            {
                if (availablePaths.Contains(trackPath) && uniquePaths.Add(trackPath))
                    filteredPaths.Add(trackPath);
            }

            CustomPlaylist updated = _playlists[index] with
            {
                TrackPaths = filteredPaths.ToArray()
            };
            List<CustomPlaylist> playlists = _playlists.ToList();
            playlists[index] = updated;
            _playlists = playlists.ToArray();
            SaveLocked();
            changed = true;
        }

        if (changed)
            NotifyStateChanged();
    }

    private void RemoveMissingPlaylistTracksLocked()
    {
        HashSet<string> availablePaths = new(
            _folderTracks.Values
                .SelectMany(tracks => tracks)
                .Select(track => track.FilePath)
                .Concat(_externalTracks.Keys),
            StringComparer.Ordinal);

        _playlists = _playlists
            .Select(playlist => playlist with
            {
                TrackPaths = playlist.TrackPaths
                    .Where(availablePaths.Contains)
                    .ToArray()
            })
            .ToArray();
    }

    private string CreateUniquePlaylistNameLocked(string? requestedName, string? excludedId)
    {
        string baseName = string.IsNullOrWhiteSpace(requestedName)
            ? "New Playlist"
            : requestedName.Trim();
        string candidate = baseName;
        int suffix = 2;

        while (_playlists.Any(playlist =>
                   !string.Equals(playlist.Id, excludedId, StringComparison.Ordinal)
                   && string.Equals(playlist.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{baseName} ({suffix})";
            suffix++;
        }

        return candidate;
    }

    private bool ContainsLibraryTrackLocked(string trackPath) =>
        _externalTracks.ContainsKey(trackPath)
        || _folderTracks.Values
            .SelectMany(tracks => tracks)
            .Any(track => string.Equals(track.FilePath, trackPath, StringComparison.Ordinal));

    private int IndexOfPlaylistLocked(string playlistId)
    {
        for (int index = 0; index < _playlists.Count; index++)
        {
            if (_playlists[index].Id == playlistId)
                return index;
        }

        return -1;
    }

    private void SaveLocked()
    {
        _store.Save(new LibraryDocument(
            Version: 1,
            Folders: _folders.ToArray(),
            Playlists: _playlists.ToArray(),
            Ratings: new Dictionary<string, int>(_ratings, StringComparer.Ordinal),
            FolderTracks: _folderTracks.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<LibraryTrack>)pair.Value.ToArray(),
                StringComparer.Ordinal),
            ExternalTracks: _externalTracks.Values.ToArray()));
    }

    private LibraryState CreateStateLocked()
    {
        List<LibraryTrack> tracks = new();
        HashSet<string> seenPaths = new(StringComparer.Ordinal);

        foreach (FolderSource folder in _folders)
        {
            if (!_folderTracks.TryGetValue(folder.Id, out IReadOnlyList<LibraryTrack>? folderTracks))
                continue;

            foreach (LibraryTrack track in folderTracks)
            {
                if (seenPaths.Add(track.FilePath))
                    tracks.Add(track);
            }
        }

        return new LibraryState(
            _folders.ToArray(),
            _playlists.ToArray(),
            tracks.ToArray(),
            _activeScans > 0)
        {
            ExternalTracks = _externalTracks.Values.ToArray(),
            Ratings = new Dictionary<string, int>(_ratings, StringComparer.Ordinal)
        };
    }

    private static IReadOnlyList<FolderSource> NormalizeFolders(IReadOnlyList<FolderSource>? folders)
    {
        if (folders is null)
            return Array.Empty<FolderSource>();

        List<FolderSource> normalized = new();
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);

        foreach (FolderSource folder in folders)
        {
            if (folder is null || string.IsNullOrWhiteSpace(folder.Path))
                continue;

            string path;
            try
            {
                path = Path.GetFullPath(folder.Path);
            }
            catch
            {
                path = folder.Path;
            }

            string id = string.IsNullOrWhiteSpace(folder.Id)
                ? Guid.NewGuid().ToString("N")
                : folder.Id;
            if (!ids.Add(id) || !paths.Add(path))
                continue;

            normalized.Add(new FolderSource(id, path));
        }

        return normalized.ToArray();
    }

    private static Dictionary<string, int> NormalizeRatings(
        IReadOnlyDictionary<string, int>? ratings)
    {
        Dictionary<string, int> normalized = new(StringComparer.Ordinal);
        if (ratings is null)
            return normalized;

        foreach (KeyValuePair<string, int> pair in ratings)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                continue;

            int rating = Math.Clamp(pair.Value, 0, 5);
            if (rating > 0)
                normalized[pair.Key] = rating;
        }

        return normalized;
    }

    private static IReadOnlyList<CustomPlaylist> NormalizePlaylists(
        IReadOnlyList<CustomPlaylist>? playlists)
    {
        if (playlists is null)
            return Array.Empty<CustomPlaylist>();

        List<CustomPlaylist> normalized = new();
        HashSet<string> ids = new(StringComparer.Ordinal);

        foreach (CustomPlaylist playlist in playlists)
        {
            if (playlist is null || string.IsNullOrWhiteSpace(playlist.Name))
                continue;

            string id = string.IsNullOrWhiteSpace(playlist.Id)
                ? Guid.NewGuid().ToString("N")
                : playlist.Id;
            if (!ids.Add(id))
                continue;

            string[] trackPaths = (playlist.TrackPaths ?? Array.Empty<string>())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            normalized.Add(new CustomPlaylist(id, playlist.Name.Trim(), trackPaths));
        }

        return normalized.ToArray();
    }

    private void NotifyStateChanged() =>
        StateChanged?.Invoke(this, EventArgs.Empty);
}
