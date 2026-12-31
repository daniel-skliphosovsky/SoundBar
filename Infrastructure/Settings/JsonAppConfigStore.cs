using System.Text.Json;
using System.Text.Json.Serialization;
using SoundBar.Application.Models;

namespace SoundBar.Infrastructure.Settings;

public sealed class JsonAppConfigStore
{
    private const string DefaultInsertHotkey = "Q";
    private const string DefaultRemoveHotkey = "W";

    private readonly object _sync = new();
    private readonly string _filePath;

    public JsonAppConfigStore(string? filePath = null)
    {
        _filePath = filePath ?? GetDefaultFilePath();
    }

    public string FilePath => _filePath;

    public AppConfig Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    AppConfig defaults = CreateDefault();
                    SaveCore(defaults);
                    return defaults;
                }

                string json = File.ReadAllText(_filePath);
                AppConfig? config = JsonSerializer.Deserialize(
                    json,
                    ConfigJsonContext.Default.AppConfig);
                if (config is null)
                    return CreateDefault();

                config.Hotkeys ??= new HotkeyConfig();
                if (string.IsNullOrWhiteSpace(config.Hotkeys.InsertIntoQueue))
                    config.Hotkeys.InsertIntoQueue = DefaultInsertHotkey;
                if (string.IsNullOrWhiteSpace(config.Hotkeys.RemoveFromQueue))
                    config.Hotkeys.RemoveFromQueue = DefaultRemoveHotkey;

                return config;
            }
            catch
            {
                return CreateDefault();
            }
        }
    }

    public void Save(AppConfig config)
    {
        lock (_sync)
        {
            SaveCore(config);
        }
    }

    private void SaveCore(AppConfig config)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        string temporaryPath = _filePath + ".tmp";
        string json = JsonSerializer.Serialize(
            config,
            ConfigJsonContext.Default.AppConfig);
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, _filePath, overwrite: true);
    }

    private static AppConfig CreateDefault() =>
        new()
        {
            Hotkeys = new HotkeyConfig
            {
                InsertIntoQueue = DefaultInsertHotkey,
                RemoveFromQueue = DefaultRemoveHotkey
            }
        };

    private static string GetDefaultFilePath()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(
            home,
            "Library",
            "Application Support",
            "SoundBar",
            "config.json");
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(AppConfig))]
internal partial class ConfigJsonContext : JsonSerializerContext
{
}
