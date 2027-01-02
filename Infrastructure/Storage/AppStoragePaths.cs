namespace SoundBar.Infrastructure.Storage;

internal static class AppStoragePaths
{
    public const string TemporaryFileSuffix = ".tmp";

    private const string LibraryFolderName = "Library";
    private const string ApplicationSupportFolderName = "Application Support";
    private const string ApplicationFolderName = "SoundBar";
    private const string ConfigFileName = "config.json";
    private const string LibraryFileName = "library.json";

    public static string ConfigFile => GetDefaultFilePath(ConfigFileName);

    public static string LibraryFile => GetDefaultFilePath(LibraryFileName);

    private static string GetDefaultFilePath(string fileName)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(
            home,
            LibraryFolderName,
            ApplicationSupportFolderName,
            ApplicationFolderName,
            fileName);
    }
}
