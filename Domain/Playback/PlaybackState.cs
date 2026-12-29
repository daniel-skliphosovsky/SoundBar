namespace SoundBar.Domain.Playback;

public sealed record PlaybackState(
    Track? Track,
    PlaybackStatus Status,
    TimeSpan Position,
    PlaybackError Error = PlaybackError.None)
{
    public static PlaybackState Empty { get; } = new(null, PlaybackStatus.Empty, TimeSpan.Zero);

    public bool IsPlaying => Status == PlaybackStatus.Playing;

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
