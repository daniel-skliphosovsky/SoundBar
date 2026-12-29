using SoundBar.Domain.Playback;

namespace SoundBar.Presentation.Shared;

internal static class UiText
{
    public const string AppName = "SoundBar";
    public const string EmptyTitle = "No track";
    public const string EmptySubtitle = "Open an audio file";
    public const string UnknownArtist = "Unknown artist";
    public const string OpenFile = "Open audio file";
    public const string Quit = "Quit SoundBar";
    public const string Play = "Play";
    public const string Pause = "Pause";
    public const string SkipBack = "Skip back 10 seconds";
    public const string SkipForward = "Skip forward 10 seconds";
    public const string Seek = "Playback position";
    public const string OpenPanelTitle = "Choose an Audio File";
    public const string OpenPanelMessage = "MP3, WAV, M4A, AAC, FLAC, AIFF, OGG, and other audio formats";
    public const string OpenPanelPrompt = "Open";
    public const string FileNotFoundError = "File not found";
    public const string UnsupportedFormatError = "Unsupported audio format";
    public const string PlaybackFailedError = "Unable to play this file";
    public const string Loading = "Loading…";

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
