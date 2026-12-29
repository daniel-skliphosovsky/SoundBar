using SoundBar.Domain.Playback;

namespace SoundBar.Presentation.Shared;

internal sealed record PlayerDisplayState(
    string Title,
    string Subtitle,
    bool HasTrack,
    bool IsActive,
    bool IsPlaying,
    double Progress,
    string ElapsedText,
    string DurationText,
    byte[]? Artwork);

internal static class PlayerDisplayStateFactory
{
    public static PlayerDisplayState CreateMain(PlaybackState state) => Create(state);

    public static PlayerDisplayState CreateNotch(PlaybackState state) => Create(state);

    private static PlayerDisplayState Create(PlaybackState state)
    {
        Track? track = state.Track;

        return new PlayerDisplayState(
            Title: track?.Title ?? UiText.EmptyTitle,
            Subtitle: ResolveSubtitle(state, track),
            HasTrack: track is not null,
            IsActive: IsActive(state),
            IsPlaying: state.IsPlaying,
            Progress: state.Progress,
            ElapsedText: UiText.FormatTime(state.Position),
            DurationText: UiText.FormatTime(track?.Duration ?? TimeSpan.Zero),
            Artwork: track?.Artwork);
    }

    private static string ResolveSubtitle(PlaybackState state, Track? track)
    {
        if (state.Error != PlaybackError.None)
            return UiText.DescribeError(state.Error);

        if (state.Status == PlaybackStatus.Loading)
            return UiText.Loading;

        if (track is null)
            return UiText.EmptySubtitle;

        return string.IsNullOrWhiteSpace(track.Artist) ? UiText.UnknownArtist : track.Artist;
    }

    private static bool IsActive(PlaybackState state) =>
        state.Track is not null && state.Status is PlaybackStatus.Playing or PlaybackStatus.Paused;
}
