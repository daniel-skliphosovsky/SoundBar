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
    private bool _initialized;

    public LibraryService(ILibraryStore store, IFolderScanner scanner)
    {
        _store = store;
        _scanner = scanner;

        LibraryDocument document = store.Load();
        _folders = NormalizeFolders(document.Folders);
        _playlists = NormalizePlaylists(document.Playlists);
        _ratings = NormalizeRatings(document.Ratings);

        foreach (FolderSource folder in _folders)
            _folderTracks[folder.Id] = Array.Empty<LibraryTrack>();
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

    public async Task InitializeAsync()
    {
        FolderSource[] folders;
        string[] externalPaths;
        lock (_sync)
        {
            if (_initialized)
                return;

            _initialized = true;
            folders = _folders.ToArray();
            externalPaths = CollectExternalPlaylistPathsLocked();
            if (folders.Length > 0 || externalPaths.Length > 0)
                _activeScans++;
        }

        if (folders.Length == 0 && externalPaths.Length == 0)
            return;

        NotifyStateChanged();

        foreach (FolderSource folder in folders)
        {
            IReadOnlyList<LibraryTrack> tracks = await _scanner
                .ScanAsync(folder.Path)
                .ConfigureAwait(false);
            lock (_sync)
            {
                if (_folders.Any(existing => existing.Id == folder.Id))
                    _folderTracks[folder.Id] = tracks;
            }
        }

        string[] missingExternalPaths;
        lock (_sync)
        {
            missingExternalPaths = externalPaths
                .Where(path => !ContainsLibraryTrackLocked(path))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        foreach (string path in missingExternalPaths)
        {
            LibraryTrack? track = null;
            try
            {
                track = await _scanner.ScanFileAsync(path).ConfigureAwait(false);
            }
            catch
            {
            }

            if (track is null)
                continue;

            lock (_sync)
            {
                if (!ContainsLibraryTrackLocked(path))
                    _externalTracks[path] = track;
            }
        }

        lock (_sync)
        {
            _activeScans = Math.Max(0, _activeScans - 1);
        }
        NotifyStateChanged();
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
            if (_folders.Any(folder =>
                    string.Equals(folder.Path, normalizedPath, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            source = new FolderSource(Guid.NewGuid().ToString("N"), normalizedPath);
            _folders = _folders.Append(source).ToArray();
            _folderTracks[source.Id] = Array.Empty<LibraryTrack>();
            _activeScans++;
            SaveLocked();
        }
        NotifyStateChanged();

        IReadOnlyList<LibraryTrack> tracks = await _scanner
            .ScanAsync(normalizedPath)
            .ConfigureAwait(false);

        lock (_sync)
        {
            if (_folders.Any(folder => folder.Id == source.Id))
                _folderTracks[source.Id] = tracks;

            _activeScans = Math.Max(0, _activeScans - 1);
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

    private string[] CollectExternalPlaylistPathsLocked() =>
        _playlists
            .SelectMany(playlist => playlist.TrackPaths)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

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
            Ratings: new Dictionary<string, int>(_ratings, StringComparer.Ordinal)));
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
