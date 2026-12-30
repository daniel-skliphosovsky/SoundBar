namespace SoundBar.Domain.Library;

public sealed record LibraryState(
    IReadOnlyList<FolderSource> Folders,
    IReadOnlyList<CustomPlaylist> Playlists,
    IReadOnlyList<LibraryTrack> Tracks,
    bool IsLoading)
{
    public static LibraryState Empty { get; } = new(
        Array.Empty<FolderSource>(),
        Array.Empty<CustomPlaylist>(),
        Array.Empty<LibraryTrack>(),
        false);

    public IReadOnlyList<LibraryTrack> ExternalTracks { get; init; } = Array.Empty<LibraryTrack>();

    public IReadOnlyDictionary<string, int> Ratings { get; init; } =
        new Dictionary<string, int>(StringComparer.Ordinal);

    public int RatingFor(string trackPath) =>
        Ratings.TryGetValue(trackPath, out int rating) ? rating : 0;
}
