namespace SoundBar.Application.Models;

public sealed class AppConfig
{
    public HotkeyConfig Hotkeys { get; set; } = new();
}

public sealed class HotkeyConfig
{
    public string InsertIntoQueue { get; set; } = "Q";

    public string RemoveFromQueue { get; set; } = "W";
}
