using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace SoundBar.Infrastructure.Media;

internal sealed record SystemNowPlayingInfo(
    string? BundleIdentifier,
    string? ParentBundleIdentifier,
    int ProcessIdentifier,
    string Identity,
    string Title,
    string? Artist,
    double DurationSeconds,
    double ElapsedTimeSeconds,
    bool Playing,
    byte[]? Artwork);

internal sealed class SystemNowPlayingReader
{
    private const string PerlExecutable = "/usr/bin/perl";
    private const string ResourcesFolderName = "Resources";
    private const string AdapterFolderName = "MediaRemote";
    private const string AdapterScriptFileName = "mediaremote-adapter.pl";
    private const string AdapterFrameworkFolderName = "MediaRemoteAdapter.framework";
    private const string GetCommand = "get";
    private const string NowFlag = "--now";
    private const string TitleKey = "title";
    private const string BundleIdentifierKey = "bundleIdentifier";
    private const string ParentBundleIdentifierKey = "parentApplicationBundleIdentifier";
    private const string ProcessIdentifierKey = "processIdentifier";
    private const string ArtistKey = "artist";
    private const string ContentItemIdentifierKey = "contentItemIdentifier";
    private const string UniqueIdentifierKey = "uniqueIdentifier";
    private const string DurationKey = "duration";
    private const string ElapsedTimeNowKey = "elapsedTimeNow";
    private const string ElapsedTimeKey = "elapsedTime";
    private const string PlayingKey = "playing";
    private const string ArtworkDataKey = "artworkData";

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(3);

    private readonly string _scriptPath;
    private readonly string _frameworkPath;
    private string? _lastArtworkBase64;
    private byte[]? _lastArtwork;

    public SystemNowPlayingReader()
    {
        string resourceRoot = NSBundle.MainBundle.ResourcePath
            ?? Path.Combine(AppContext.BaseDirectory, "..", ResourcesFolderName);
        _scriptPath = Path.Combine(
            resourceRoot,
            AdapterFolderName,
            AdapterScriptFileName);
        _frameworkPath = Path.Combine(
            resourceRoot,
            AdapterFolderName,
            AdapterFrameworkFolderName);
    }

    public bool IsAvailable =>
        File.Exists(_scriptPath) && Directory.Exists(_frameworkPath);

    public async Task<SystemNowPlayingInfo?> ReadAsync()
    {
        if (!IsAvailable)
            return null;

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = PerlExecutable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add(_scriptPath);
            startInfo.ArgumentList.Add(_frameworkPath);
            startInfo.ArgumentList.Add(GetCommand);
            startInfo.ArgumentList.Add(NowFlag);

            using Process process = new() { StartInfo = startInfo };
            if (!process.Start())
                return null;

            using CancellationTokenSource timeout = new(CommandTimeout);
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignore processes that already exited.
                }

                return null;
            }

            string output = await outputTask.ConfigureAwait(false);
            await errorTask.ConfigureAwait(false);
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
                return null;

            return Parse(output);
        }
        catch
        {
            return null;
        }
    }

    private SystemNowPlayingInfo? Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        string? title = GetString(root, TitleKey);
        if (string.IsNullOrWhiteSpace(title))
            return null;

        string? bundleIdentifier = GetString(root, BundleIdentifierKey);
        string? parentBundleIdentifier = GetString(root, ParentBundleIdentifierKey);
        int processIdentifier = (int)Math.Round(GetDouble(root, ProcessIdentifierKey) ?? 0);
        string? artist = GetString(root, ArtistKey);
        string? contentIdentifier = GetString(root, ContentItemIdentifierKey);
        string? uniqueIdentifier = GetString(root, UniqueIdentifierKey);
        double durationSeconds = Math.Max(0, GetDouble(root, DurationKey) ?? 0);
        double elapsedSeconds = GetDouble(root, ElapsedTimeNowKey)
            ?? GetDouble(root, ElapsedTimeKey)
            ?? 0;
        bool playing = GetBool(root, PlayingKey) ?? false;
        byte[]? artwork = ReadArtwork(GetString(root, ArtworkDataKey));

        string identity = !string.IsNullOrWhiteSpace(contentIdentifier)
            ? contentIdentifier
            : !string.IsNullOrWhiteSpace(uniqueIdentifier)
                ? uniqueIdentifier
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"{title}\u001f{artist}\u001f{durationSeconds:F3}");

        return new SystemNowPlayingInfo(
            bundleIdentifier,
            parentBundleIdentifier,
            processIdentifier,
            identity,
            title.Trim(),
            string.IsNullOrWhiteSpace(artist) ? null : artist.Trim(),
            durationSeconds,
            Math.Max(0, elapsedSeconds),
            playing,
            artwork);
    }

    private byte[]? ReadArtwork(string? artworkBase64)
    {
        if (string.IsNullOrWhiteSpace(artworkBase64))
            return null;

        if (string.Equals(artworkBase64, _lastArtworkBase64, StringComparison.Ordinal))
            return _lastArtwork;

        try
        {
            byte[] decoded = Convert.FromBase64String(artworkBase64);
            _lastArtworkBase64 = artworkBase64;
            _lastArtwork = decoded;
            return decoded;
        }
        catch
        {
            return null;
        }
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    private static double? GetDouble(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
            return null;

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number))
            return number;

        if (value.ValueKind == JsonValueKind.String
            && double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out number))
        {
            return number;
        }

        return null;
    }

    private static bool? GetBool(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
