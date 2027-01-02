using System.Text.Json;
using System.Text.Json.Serialization;
using SoundBar.Application.Abstractions;
using SoundBar.Domain.Library;

namespace SoundBar.Infrastructure.Library;

public sealed class JsonLibraryStore : ILibraryStore
{
    private readonly object _sync = new();
    private readonly string _filePath;

    public JsonLibraryStore(string? filePath = null)
    {
        _filePath = filePath ?? GetDefaultFilePath();
    }

    public string FilePath => _filePath;

    public LibraryDocument Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_filePath))
                    return LibraryDocument.Empty;

                string json = File.ReadAllText(_filePath);
                LibraryDocument? document = JsonSerializer.Deserialize(
                    json,
                    LibraryStoreJsonContext.Default.LibraryDocument);
                if (document is null)
                    return LibraryDocument.Empty;

                return new LibraryDocument(
                    document.Version <= 0 ? 1 : document.Version,
                    document.Folders ?? Array.Empty<FolderSource>(),
                    document.Playlists ?? Array.Empty<CustomPlaylist>(),
                    document.Ratings ?? new Dictionary<string, int>(),
                    document.FolderTracks,
                    document.ExternalTracks);
            }
            catch
            {
                return LibraryDocument.Empty;
            }
        }
    }

    public void Save(LibraryDocument document)
    {
        lock (_sync)
        {
            try
            {
                string? directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                string temporaryPath = _filePath + ".tmp";
                string json = JsonSerializer.Serialize(
                    document,
                    LibraryStoreJsonContext.Default.LibraryDocument);
                File.WriteAllText(temporaryPath, json);
                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            catch
            {
                // Persistence failures should not interrupt playback.
            }
        }
    }

    private static string GetDefaultFilePath()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(
            home,
            "Library",
            "Application Support",
            "SoundBar",
            "library.json");
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(LibraryDocument))]
internal partial class LibraryStoreJsonContext : JsonSerializerContext
{
}
