using SoundBar.Domain.Playback;

namespace SoundBar.Application.Models;

public sealed record AudioLoadResult(
    bool IsSuccess,
    TimeSpan Duration,
    PlaybackError Error = PlaybackError.None)
{
    public static AudioLoadResult Success(TimeSpan duration) => new(true, duration);

    public static AudioLoadResult Failure(PlaybackError error) =>
        new(false, TimeSpan.Zero, error);
}
