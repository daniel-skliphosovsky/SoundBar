namespace SoundBar.Domain.Library;

public sealed record LibraryTrack(
    string FilePath,
    string Title,
    string? Artist,
    string? Album,
    TimeSpan Duration);
