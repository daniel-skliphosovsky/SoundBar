namespace SoundBar.Domain.Playback;

public sealed record Track(
    string FilePath,
    string Title,
    string? Artist,
    string? Album,
    TimeSpan Duration,
    byte[]? Artwork = null);
