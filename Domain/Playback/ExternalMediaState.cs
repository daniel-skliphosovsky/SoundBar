namespace SoundBar.Domain.Playback;

public sealed record ExternalMediaState(
    bool IsActive,
    string ApplicationName,
    string? BundleIdentifier,
    string Title,
    string? Artist,
    TimeSpan Position,
    TimeSpan Duration,
    bool IsPlaying,
    bool CanGoPrevious,
    bool CanGoNext,
    bool ShuffleEnabled,
    bool RepeatEnabled)
{
    public static ExternalMediaState Empty { get; } = new(
        false,
        string.Empty,
        null,
        string.Empty,
        null,
        TimeSpan.Zero,
        TimeSpan.Zero,
        false,
        false,
        false,
        false,
        false);

    public byte[]? Artwork { get; init; }

    public bool CanSeek => Duration > TimeSpan.Zero;

    public double Progress
    {
        get
        {
            if (Duration <= TimeSpan.Zero)
                return 0;

            return Math.Clamp(Position.TotalSeconds / Duration.TotalSeconds, 0, 1);
        }
    }
}
