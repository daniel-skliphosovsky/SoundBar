namespace SoundBar.Domain.Library;

public sealed record LibraryDocument(
    int Version,
    IReadOnlyList<FolderSource> Folders,
    IReadOnlyList<CustomPlaylist> Playlists,
    IReadOnlyDictionary<string, int>? Ratings = null)
{
    public static LibraryDocument Empty { get; } = new(
        1,
        Array.Empty<FolderSource>(),
        Array.Empty<CustomPlaylist>(),
        new Dictionary<string, int>());
}
