namespace SoundBar.Application.Models;

public sealed class AppConfig
{
    public HotkeyConfig Hotkeys { get; set; } = new();
}

public sealed class HotkeyConfig
{
    public const string DefaultInsertIntoQueue = "Q";
    public const string DefaultRemoveFromQueue = "W";

    public string InsertIntoQueue { get; set; } = DefaultInsertIntoQueue;

    public string RemoveFromQueue { get; set; } = DefaultRemoveFromQueue;
}
