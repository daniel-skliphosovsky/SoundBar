namespace SoundBar.Presentation.Library;

internal sealed class LibraryDisplaySettings
{
    private const string KeyPrefix = "SoundBar.Library.";
    private const string ShowArtistKey = KeyPrefix + nameof(ShowArtist);
    private const string ShowAlbumKey = KeyPrefix + nameof(ShowAlbum);
    private const string ShowDurationKey = KeyPrefix + nameof(ShowDuration);
    private const string ShowFolderKey = KeyPrefix + nameof(ShowFolder);
    private const string TrueValue = "1";
    private const string FalseValue = "0";

    private readonly NSUserDefaults _defaults = NSUserDefaults.StandardUserDefaults;

    private LibraryDisplaySettings()
    {
        ShowArtist = ReadBool(ShowArtistKey, true);
        ShowAlbum = ReadBool(ShowAlbumKey, true);
        ShowDuration = ReadBool(ShowDurationKey, true);
        ShowFolder = ReadBool(ShowFolderKey, false);
    }

    private LibraryDisplaySettings(
        bool showArtist,
        bool showAlbum,
        bool showDuration,
        bool showFolder)
    {
        ShowArtist = showArtist;
        ShowAlbum = showAlbum;
        ShowDuration = showDuration;
        ShowFolder = showFolder;
    }

    public event EventHandler? Changed;

    public bool ShowArtist { get; private set; }

    public bool ShowAlbum { get; private set; }

    public bool ShowDuration { get; private set; }

    public bool ShowFolder { get; private set; }

    public static LibraryDisplaySettings ShowAll { get; } = new(
        showArtist: true,
        showAlbum: true,
        showDuration: true,
        showFolder: true);

    public static LibraryDisplaySettings Load() => new();

    public void SetShowArtist(bool value)
    {
        if (ShowArtist == value)
            return;

        ShowArtist = value;
        WriteBool(ShowArtistKey, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetShowAlbum(bool value)
    {
        if (ShowAlbum == value)
            return;

        ShowAlbum = value;
        WriteBool(ShowAlbumKey, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetShowDuration(bool value)
    {
        if (ShowDuration == value)
            return;

        ShowDuration = value;
        WriteBool(ShowDurationKey, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetShowFolder(bool value)
    {
        if (ShowFolder == value)
            return;

        ShowFolder = value;
        WriteBool(ShowFolderKey, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool ReadBool(string key, bool defaultValue)
    {
        string? value = _defaults.StringForKey(key);
        return value is null ? defaultValue : value == TrueValue;
    }

    private void WriteBool(string key, bool value) =>
        _defaults.SetString(value ? TrueValue : FalseValue, key);
}
