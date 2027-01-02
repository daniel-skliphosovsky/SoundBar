namespace SoundBar.Domain.Playback;

public enum PlaybackOrder
{
    Playlist,
    Shuffle
}

public sealed record PlaybackState(
    Track? Track,
    PlaybackStatus Status,
    TimeSpan Position,
    PlaybackError Error = PlaybackError.None)
{
    public static PlaybackState Empty { get; } = new(null, PlaybackStatus.Empty, TimeSpan.Zero);

    public IReadOnlyList<Track> Playlist { get; init; } = Array.Empty<Track>();

    public int PlaylistIndex { get; init; } = -1;

    public IReadOnlyList<Track> Queue { get; init; } = Array.Empty<Track>();

    public PlaybackOrder Order { get; init; } = PlaybackOrder.Playlist;

    public bool CanGoPrevious { get; init; }

    public bool CanGoNext { get; init; }

    public bool IsPlaying => Status == PlaybackStatus.Playing;

    public bool HasPreviousTrack => CanGoPrevious;

    public bool HasNextTrack => CanGoNext || Queue.Count > 0 || (Order == PlaybackOrder.Shuffle
        ? Playlist.Count > 1
        : PlaylistIndex >= 0 && PlaylistIndex < Playlist.Count - 1);

    public double Progress
    {
        get
        {
            if (Track is null || Track.Duration <= TimeSpan.Zero)
                return 0;

            return Math.Clamp(Position.TotalSeconds / Track.Duration.TotalSeconds, 0, 1);
        }
    }
}
