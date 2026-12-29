namespace SoundBar.Domain.Playback;

public sealed record TrackMetadata(
    string? Title = null,
    string? Artist = null,
    string? Album = null,
    byte[]? Artwork = null)
{
    public static TrackMetadata Empty { get; } = new();
}
