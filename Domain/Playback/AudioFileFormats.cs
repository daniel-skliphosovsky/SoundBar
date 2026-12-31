namespace SoundBar.Domain.Playback;

public static class AudioFileFormats
{
    public static readonly IReadOnlyList<string> Extensions = new[]
    {
        "mp3", "wav", "m4a", "aac", "flac", "aiff", "aif", "ogg", "oga", "opus"
    };

    private static readonly HashSet<string> ExtensionSet = new(
        Extensions,
        StringComparer.OrdinalIgnoreCase);

    public static bool IsSupported(string filePath)
    {
        string extension = Path.GetExtension(filePath);
        return extension.Length > 1 && ExtensionSet.Contains(extension[1..]);
    }
}
