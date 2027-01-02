using SoundBar.Domain.Library;
using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Library;

internal enum LibraryCollectionKind
{
    AllTracks,
    Folder,
    Playlist
}

internal readonly record struct LibraryCollection(
    LibraryCollectionKind Kind,
    string? Id = null)
{
    public static LibraryCollection AllTracks { get; } = new(LibraryCollectionKind.AllTracks);
}

internal sealed record LibraryPlaylistEntry(
    string Name,
    LibraryCollection Collection,
    int TrackCount,
    bool IsFolder);

internal enum LibrarySidebarRowKind
{
    Section,
    Item,
    Action
}

internal sealed record LibrarySidebarRow(
    LibrarySidebarRowKind Kind,
    string Title,
    string? CountText = null,
    LibraryCollection? Collection = null,
    string? ActionKey = null);

internal enum LibraryListRowKind
{
    Section,
    Track,
    Message
}

internal enum LibraryRowAction
{
    None,
    AddToPlaylist,
    RemoveFromPlaylist
}

internal sealed class LibraryListRow
{
    public LibraryListRowKind Kind { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Subtitle { get; init; } = string.Empty;

    public string Trailing { get; init; } = string.Empty;

    public string? TrackPath { get; init; }

    public int TrackIndex { get; init; } = -1;

    public LibraryRowAction Action { get; init; }

    public bool IsCurrent { get; init; }

    public int Rating { get; init; }

    public int QueuePosition { get; set; }
}

internal static class LibrarySidebarActions
{
    public const string NewPlaylist = "new-playlist";
    public const string AddFolder = "add-folder";
}

internal static class LibraryTrackGrouping
{
    public static string ArtistOf(LibraryTrack track) =>
        string.IsNullOrWhiteSpace(track.Artist)
            ? UiText.UnknownArtist
            : track.Artist.Trim();

    public static string AlbumOf(LibraryTrack track) =>
        string.IsNullOrWhiteSpace(track.Album)
            ? UiText.UnknownAlbum
            : track.Album.Trim();
}

internal sealed record LibraryPlaylistContent(
    IReadOnlyList<LibraryListRow> Rows,
    IReadOnlyList<LibraryTrack> Queue);

internal static class LibraryPlaylistCatalog
{
    public static IReadOnlyList<LibraryPlaylistEntry> Enumerate(LibraryState state)
    {
        List<LibraryPlaylistEntry> entries = new()
        {
            new LibraryPlaylistEntry(
                UiText.AllTracks,
                LibraryCollection.AllTracks,
                ResolveAllTracks(state).Count,
                IsFolder: false)
        };

        List<LibraryPlaylistEntry> playlists = new();
        foreach (FolderSource folder in state.Folders)
        {
            int count = CountFolderTracks(state, folder.Path);
            playlists.Add(new LibraryPlaylistEntry(
                folder.DisplayName,
                new LibraryCollection(LibraryCollectionKind.Folder, folder.Id),
                count,
                IsFolder: true));
        }

        foreach (CustomPlaylist playlist in state.Playlists)
        {
            int count = ResolveCustomPlaylistTracks(state, playlist).Count;
            playlists.Add(new LibraryPlaylistEntry(
                playlist.Name,
                new LibraryCollection(LibraryCollectionKind.Playlist, playlist.Id),
                count,
                IsFolder: false));
        }

        playlists.Sort((left, right) =>
        {
            int nameComparison = string.Compare(
                left.Name,
                right.Name,
                StringComparison.OrdinalIgnoreCase);
            return nameComparison != 0
                ? nameComparison
                : string.Compare(left.Collection.Id, right.Collection.Id, StringComparison.Ordinal);
        });
        entries.AddRange(playlists);
        return entries;
    }

    public static LibraryPlaylistEntry? Find(
        LibraryState state,
        LibraryCollection collection) =>
        Enumerate(state).FirstOrDefault(entry => entry.Collection == collection);

    public static IReadOnlyList<LibraryTrack> ResolveTracks(
        LibraryState state,
        LibraryCollection collection)
    {
        switch (collection.Kind)
        {
            case LibraryCollectionKind.AllTracks:
                return ResolveAllTracks(state)
                    .OrderBy(LibraryTrackGrouping.ArtistOf, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(LibraryTrackGrouping.AlbumOf, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(track => track.Title, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(track => track.FilePath, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

            case LibraryCollectionKind.Folder:
                FolderSource? folder = state.Folders.FirstOrDefault(item => item.Id == collection.Id);
                if (folder is null)
                    return Array.Empty<LibraryTrack>();

                string prefix = BuildFolderPrefix(folder.Path);
                return state.Tracks
                    .Where(track => track.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(track => track.Album ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(track => track.Title, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(track => track.FilePath, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

            case LibraryCollectionKind.Playlist:
                CustomPlaylist? playlist = state.Playlists.FirstOrDefault(item => item.Id == collection.Id);
                return playlist is null
                    ? Array.Empty<LibraryTrack>()
                    : ResolveCustomPlaylistTracks(state, playlist);

            default:
                return Array.Empty<LibraryTrack>();
        }
    }

    public static string? FindFolderName(LibraryState state, string filePath)
    {
        FolderSource? best = null;
        int bestLength = -1;
        foreach (FolderSource folder in state.Folders)
        {
            string prefix = BuildFolderPrefix(folder.Path);
            if (!filePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || prefix.Length <= bestLength)
            {
                continue;
            }

            best = folder;
            bestLength = prefix.Length;
        }

        return best?.DisplayName;
    }

    private static IReadOnlyList<LibraryTrack> ResolveAllTracks(LibraryState state)
    {
        Dictionary<string, LibraryTrack> tracksByPath = new(StringComparer.Ordinal);
        foreach (LibraryTrack track in state.Tracks)
            tracksByPath.TryAdd(track.FilePath, track);

        foreach (CustomPlaylist playlist in state.Playlists)
        {
            foreach (LibraryTrack track in ResolveCustomPlaylistTracks(state, playlist))
                tracksByPath.TryAdd(track.FilePath, track);
        }

        return tracksByPath.Values.ToArray();
    }

    private static IReadOnlyList<LibraryTrack> ResolveCustomPlaylistTracks(
        LibraryState state,
        CustomPlaylist playlist)
    {
        Dictionary<string, LibraryTrack> tracksByPath = new(StringComparer.Ordinal);
        foreach (LibraryTrack track in state.Tracks)
            tracksByPath.TryAdd(track.FilePath, track);
        foreach (LibraryTrack track in state.ExternalTracks)
            tracksByPath.TryAdd(track.FilePath, track);

        List<LibraryTrack> tracks = new();
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string trackPath in playlist.TrackPaths)
        {
            if (seen.Add(trackPath) && tracksByPath.TryGetValue(trackPath, out LibraryTrack? track))
                tracks.Add(track);
        }

        return tracks;
    }

    private static int CountFolderTracks(LibraryState state, string folderPath)
    {
        string prefix = BuildFolderPrefix(folderPath);
        int count = 0;
        foreach (LibraryTrack track in state.Tracks)
        {
            if (track.FilePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                count++;
        }

        return count;
    }

    public static string BuildFolderPrefix(string folderPath) =>
        folderPath.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
}

internal static class LibraryPlaylistContentBuilder
{
    public static LibraryPlaylistContent Build(
        LibraryState state,
        LibraryCollection collection,
        LibraryRowAction action,
        LibraryDisplaySettings displaySettings,
        string? currentTrackPath)
    {
        IReadOnlyList<LibraryTrack> tracks = LibraryPlaylistCatalog.ResolveTracks(state, collection);
        List<LibraryListRow> rows = new();
        List<LibraryTrack> queue = new();

        if (collection.Kind == LibraryCollectionKind.Folder)
        {
            BuildFolderRows(state, tracks, action, displaySettings, currentTrackPath, rows, queue);
        }
        else
        {
            foreach (LibraryTrack track in tracks)
                AddTrackRow(state, track, action, displaySettings, currentTrackPath, rows, queue);
        }

        return new LibraryPlaylistContent(rows.ToArray(), queue.ToArray());
    }

    private static void BuildFolderRows(
        LibraryState state,
        IReadOnlyList<LibraryTrack> tracks,
        LibraryRowAction action,
        LibraryDisplaySettings displaySettings,
        string? currentTrackPath,
        List<LibraryListRow> rows,
        List<LibraryTrack> queue)
    {
        LibraryTrack[] rootTracks = tracks
            .Where(track => string.IsNullOrWhiteSpace(track.Album))
            .OrderBy(track => track.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(track => track.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (LibraryTrack track in rootTracks)
            AddTrackRow(state, track, action, displaySettings, currentTrackPath, rows, queue);

        IGrouping<string, LibraryTrack>[] albumGroups = tracks
            .Where(track => !string.IsNullOrWhiteSpace(track.Album))
            .GroupBy(track => track.Album!.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (IGrouping<string, LibraryTrack> albumGroup in albumGroups)
        {
            rows.Add(new LibraryListRow
            {
                Kind = LibraryListRowKind.Section,
                Title = albumGroup.Key
            });

            foreach (LibraryTrack track in albumGroup
                         .OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(item => item.FilePath, StringComparer.OrdinalIgnoreCase))
            {
                AddTrackRow(state, track, action, displaySettings, currentTrackPath, rows, queue);
            }
        }
    }

    private static void AddTrackRow(
        LibraryState state,
        LibraryTrack track,
        LibraryRowAction action,
        LibraryDisplaySettings displaySettings,
        string? currentTrackPath,
        List<LibraryListRow> rows,
        List<LibraryTrack> queue)
    {
        int queueIndex = queue.Count;
        queue.Add(track);
        rows.Add(new LibraryListRow
        {
            Kind = LibraryListRowKind.Track,
            Title = track.Title,
            Subtitle = BuildTrackSubtitle(track, state, displaySettings),
            Trailing = displaySettings.ShowDuration && track.Duration > TimeSpan.Zero
                ? UiText.FormatTime(track.Duration)
                : string.Empty,
            TrackPath = track.FilePath,
            TrackIndex = queueIndex,
            Action = action,
            IsCurrent = string.Equals(currentTrackPath, track.FilePath, StringComparison.Ordinal),
            Rating = state.RatingFor(track.FilePath)
        });
    }

    public static string BuildTrackSubtitle(
        LibraryTrack track,
        LibraryState state,
        LibraryDisplaySettings displaySettings)
    {
        List<string> parts = new();
        if (displaySettings.ShowArtist)
            parts.Add(LibraryTrackGrouping.ArtistOf(track));
        if (displaySettings.ShowAlbum)
            parts.Add(LibraryTrackGrouping.AlbumOf(track));
        if (displaySettings.ShowFolder
            && LibraryPlaylistCatalog.FindFolderName(state, track.FilePath) is string folderName)
        {
            parts.Add(folderName);
        }

        return string.Join(" · ", parts);
    }
}
