namespace SoundBar.Domain.Library;

public sealed record CustomPlaylist(
    string Id,
    string Name,
    IReadOnlyList<string> TrackPaths);
