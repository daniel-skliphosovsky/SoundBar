using SoundBar.Application.Library;
using SoundBar.Domain.Playback;

namespace SoundBar.Presentation.Shared;

internal static class UiText
{
    private const string TrackGroupLabel = "track";
    private const string AlbumGroupLabel = "album";
    private const string PlayingInPrefix = "Playing in ";
    private const string RatingSuffix = " \u2605";
    private const string QuoteOpen = "\u201c";
    private const string QuoteClose = "\u201d";
    private const string QuoteMessageSeparator = " — ";

    public const string MetadataSeparator = " · ";
    public const string Ellipsis = "…";
    public const string AppName = "SoundBar";
    public const string EmptyTitle = "No track";
    public const string EmptySubtitle = "Open an audio file";
    public const string UnknownArtist = "Unknown artist";
    public const string OpenFile = "Open audio file";
    public const string Quit = "Quit SoundBar";
    public const string Play = "Play";
    public const string Pause = "Pause";
    public const string PreviousTrack = "Previous track";
    public const string NextTrack = "Next track";
    public const string Seek = "Playback position";
    public const string OpenPanelTitle = "Choose Audio Files";
    public const string OpenPanelMessage = "Select one or more MP3, WAV, M4A, AAC, FLAC, AIFF, OGG, or Opus files";
    public const string OpenPanelPrompt = "Open";
    public const string FileNotFoundError = "File not found";
    public const string UnsupportedFormatError = "Unsupported audio format";
    public const string PlaybackFailedError = "Unable to play this file";
    public const string Loading = "Loading…";
    public const string Library = "Library";
    public const string LibraryButton = "Manage playlists";
    public const string Close = "Close";
    public const string Settings = "Settings";
    public const string AddFolder = "Add Folder";
    public const string NewPlaylist = LibraryService.DefaultPlaylistName;
    public const string AddToPlaylist = "Add to Playlist";
    public const string AddTracks = "Add Tracks";
    public const string Playlist = "Playlist";
    public const string Rating = "Rating";
    public const string InsertIntoQueue = "Insert into Queue";
    public const string PlaylistOrder = "Playlist order";
    public const string ShuffleOrder = "Shuffle order";
    public const string RemoveFromQueue = "Remove from Queue";
    public const string RenamePlaylist = "Rename playlist";
    public const string DeletePlaylist = "Delete playlist";
    public const string RemoveFolder = "Remove folder playlist";
    public const string AllTracks = "All Tracks";
    public const string PlaylistSection = "Playlists";
    public const string UnknownAlbum = "Unknown album";
    public const string ShowArtist = "Artist";
    public const string ShowAlbum = "Album";
    public const string ShowDuration = "Duration";
    public const string ShowFolder = "Folder name";
    public const string DisplaySectionTitle = "Display";
    public const string AppearanceSectionTitle = "Appearance";
    public const string WinterMode = "Winter mode";
    public const string ShortcutsTitle = "Shortcuts";
    public const string HotkeyCapturePrompt = "Press keys…";
    public const string HotkeySettingsHint = "Click a shortcut and press keys. Esc cancels.";
    public const string FolderPanelTitle = "Choose Music Folder";
    public const string FolderPanelMessage = "Artist folders become artists, nested folders become albums, and audio files become tracks";
    public const string FolderPanelPrompt = AddFolder;
    public const string NewPlaylistPromptTitle = NewPlaylist;
    public const string NewPlaylistPromptMessage = "Enter a name for the playlist";
    public const string RenamePlaylistPromptTitle = "Rename Playlist";
    public const string RenamePlaylistPromptMessage = "Enter a new name";
    public const string Create = "Create";
    public const string Save = "Save";
    public const string Cancel = "Cancel";
    public const string Delete = "Delete";
    public const string Remove = "Remove";
    public const string DeletePlaylistConfirmTitle = "Delete playlist?";
    public const string DeletePlaylistConfirmMessage = "The playlist will be removed. Audio files stay on disk.";
    public const string RemoveTrackConfirmTitle = "Remove track from playlist?";
    public const string RemoveTrackConfirmMessage = "The track will be removed from this playlist. The audio file stays on disk.";
    public const string RemoveFolderConfirmTitle = "Remove folder playlist?";
    public const string RemoveFolderConfirmMessage = "Tracks from this folder will be removed from your library. Files stay on disk.";
    public const string EmptyLibraryTitle = "Your library is empty";
    public const string EmptyLibrarySubtitle = "Add a folder from the sidebar to scan your music";
    public const string EmptyFolderTitle = "No audio files found";
    public const string EmptyFolderSubtitle = "Supported formats: MP3, WAV, M4A, AAC, FLAC, AIFF, OGG, Opus";
    public const string EmptyPlaylistTitle = "This playlist is empty";
    public const string EmptyPlaylistSubtitle = "Use Add Tracks to add audio files from your Mac";
    public const string ScanningSuffix = "Scanning…";
    public const string NoTracks = "No tracks";
    public const string ScanningTitle = "Scanning your library";
    public const string ScanningSubtitle = "Looking for audio files in your folders";
    public const string ExternalPlayback = "External playback";
    public const string LocalPlayback = "Local playback";
    public const string SystemAudio = "System audio";
    public const string ExternalMore = "More playback options";
    public const string SkipBackward = "Skip back 10 seconds";
    public const string SkipForward = "Skip forward 10 seconds";
    public const string Shuffle = "Shuffle";
    public const string Repeat = "Repeat";
    public const string StopExternalPlayback = "Stop external playback";
    public const string Volume = "Volume";

    public static string FormatExternalSource(string applicationName) =>
        string.IsNullOrWhiteSpace(applicationName) ? SystemAudio : applicationName;

    public static string FormatExternalTitle(ExternalMediaState state)
    {
        if (!string.IsNullOrWhiteSpace(state.Title))
            return state.Title;

        return string.IsNullOrWhiteSpace(state.ApplicationName)
            ? SystemAudio
            : $"{PlayingInPrefix}{state.ApplicationName}";
    }

    public static string FormatExternalSubtitle(ExternalMediaState state)
    {
        if (!string.IsNullOrWhiteSpace(state.Artist))
            return state.Artist;

        return string.IsNullOrWhiteSpace(state.ApplicationName)
            ? ExternalPlayback
            : state.ApplicationName;
    }

    public static string FormatExternalSourceLine(ExternalMediaState state) =>
        $"{FormatExternalSource(state.ApplicationName)}{MetadataSeparator}{ExternalPlayback}";

    public static string FormatLocalSourceLine() =>
        $"{AppName}{MetadataSeparator}{LocalPlayback}";

    public static string FormatCollectionSubtitle(int trackCount, bool isScanning)
    {
        string countText = FormatTrackCount(trackCount);
        return isScanning ? $"{countText}{MetadataSeparator}{ScanningSuffix}" : countText;
    }

    public static string FormatFolderPlaylistSubtitle(int trackCount, int albumCount, bool isScanning)
    {
        string baseText = albumCount > 0
            ? FormatDetailedCount(trackCount, albumCount, AlbumGroupLabel)
            : FormatTrackCount(trackCount);
        return isScanning ? $"{baseText}{MetadataSeparator}{ScanningSuffix}" : baseText;
    }

    public static string FormatRatingChoice(int rating)
    {
        int clamped = Math.Clamp(rating, 0, 5);
        return $"{clamped}{RatingSuffix}";
    }

    public static string FormatQueuePosition(int position) => $"[{position}]";

    public static string FormatDetailedCount(int trackCount, int groupCount, string groupLabel) =>
        $"{FormatGroupCount(groupCount, groupLabel)}{MetadataSeparator}{FormatTrackCount(trackCount)}";

    public static string FormatTrackCount(int trackCount) =>
        trackCount == 0 ? NoTracks : FormatGroupCount(trackCount, TrackGroupLabel);

    public static string FormatGroupCount(int count, string label) =>
        count == 1 ? $"1 {label}" : $"{count} {label}s";

    public static string FormatQuotedMessage(string subject, string message) =>
        $"{QuoteOpen}{subject}{QuoteClose}{QuoteMessageSeparator}{message}";

    public static string DescribeError(PlaybackError error) => error switch
    {
        PlaybackError.FileNotFound => FileNotFoundError,
        PlaybackError.UnsupportedFormat => UnsupportedFormatError,
        PlaybackError.PlaybackFailed => PlaybackFailedError,
        _ => string.Empty
    };

    public static string FormatTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
            time = TimeSpan.Zero;

        int totalMinutes = (int)time.TotalMinutes;
        return $"{totalMinutes}:{time.Seconds:00}";
    }
}
