using AVFoundation;
using SoundBar.Application.Abstractions;
using SoundBar.Domain.Library;
using SoundBar.Domain.Playback;

namespace SoundBar.Infrastructure.Library;

public sealed class FolderScanner : IFolderScanner
{
    private const int MetadataConcurrency = 4;

    private readonly ITrackMetadataProvider _metadataProvider;

    public FolderScanner(ITrackMetadataProvider metadataProvider)
    {
        _metadataProvider = metadataProvider;
    }

    public Task<IReadOnlyList<LibraryTrack>> ScanAsync(
        string folderPath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => ScanAsyncCore(folderPath, cancellationToken),
            cancellationToken);
    }

    public Task<LibraryTrack?> ScanFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(
            () => ScanStandaloneFileAsync(filePath, cancellationToken),
            cancellationToken);
    }

    private async Task<LibraryTrack?> ScanStandaloneFileAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(filePath);
        }
        catch
        {
            return null;
        }

        if (!File.Exists(normalizedPath) || !AudioFileFormats.IsSupported(normalizedPath))
            return null;

        TrackMetadata metadata;
        try
        {
            metadata = await _metadataProvider.ReadAsync(normalizedPath, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            metadata = TrackMetadata.Empty;
        }

        string fallbackTitle = Path.GetFileNameWithoutExtension(normalizedPath);
        string title = string.IsNullOrWhiteSpace(metadata.Title)
            ? fallbackTitle
            : metadata.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = normalizedPath;

        string? artist = string.IsNullOrWhiteSpace(metadata.Artist) ? null : metadata.Artist.Trim();
        string? album = string.IsNullOrWhiteSpace(metadata.Album) ? null : metadata.Album.Trim();
        return new LibraryTrack(
            normalizedPath,
            title,
            artist,
            album,
            ReadDuration(normalizedPath));
    }

    private async Task<IReadOnlyList<LibraryTrack>> ScanAsyncCore(
        string folderPath,
        CancellationToken cancellationToken)
    {
        string normalizedPath;
        try
        {
            normalizedPath = Path.GetFullPath(folderPath);
        }
        catch
        {
            return Array.Empty<LibraryTrack>();
        }

        if (!Directory.Exists(normalizedPath))
            return Array.Empty<LibraryTrack>();

        List<string> files = EnumerateAudioFiles(normalizedPath, cancellationToken);
        if (files.Count == 0)
            return Array.Empty<LibraryTrack>();

        files.Sort(StringComparer.OrdinalIgnoreCase);

        string rootName = new DirectoryInfo(normalizedPath).Name;
        if (string.IsNullOrWhiteSpace(rootName))
            rootName = normalizedPath;

        LibraryTrack?[] results = new LibraryTrack?[files.Count];
        using SemaphoreSlim concurrency = new(MetadataConcurrency, MetadataConcurrency);
        List<Task> workers = new(files.Count);

        for (int index = 0; index < files.Count; index++)
        {
            int fileIndex = index;
            string filePath = files[index];
            workers.Add(Task.Run(
                async () =>
                {
                    await concurrency.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        results[fileIndex] = await ScanFileAsync(
                            normalizedPath,
                            rootName,
                            filePath,
                            cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    finally
                    {
                        concurrency.Release();
                    }
                },
                cancellationToken));
        }

        await Task.WhenAll(workers).ConfigureAwait(false);

        return results
            .OfType<LibraryTrack>()
            .OrderBy(track => track.Album ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(track => track.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(track => track.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task<LibraryTrack> ScanFileAsync(
        string rootPath,
        string rootName,
        string filePath,
        CancellationToken cancellationToken)
    {
        TrackMetadata metadata;
        try
        {
            metadata = await _metadataProvider.ReadAsync(filePath, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            metadata = TrackMetadata.Empty;
        }

        string fallbackTitle = Path.GetFileNameWithoutExtension(filePath);
        string title = string.IsNullOrWhiteSpace(metadata.Title)
            ? fallbackTitle
            : metadata.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = filePath;

        string? album = ResolveAlbum(rootPath, filePath);
        TimeSpan duration = ReadDuration(filePath);
        return new LibraryTrack(filePath, title, rootName, album, duration);
    }

    private static string? ResolveAlbum(string rootPath, string filePath)
    {
        string relativeDirectory = Path.GetDirectoryName(Path.GetRelativePath(rootPath, filePath))
            ?? string.Empty;
        string[] segments = relativeDirectory.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);

        return segments.Length > 0 && segments[0] != "." ? segments[0] : null;
    }

    private static TimeSpan ReadDuration(string filePath)
    {
        try
        {
            using AVAudioFile audioFile = new(NSUrl.FromFilename(filePath), out NSError? error);
            if (error is not null || audioFile.Length <= 0)
                return TimeSpan.Zero;

            double sampleRate = audioFile.ProcessingFormat.SampleRate;
            if (sampleRate <= 0)
                return TimeSpan.Zero;

            return TimeSpan.FromSeconds(audioFile.Length / sampleRate);
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    private static List<string> EnumerateAudioFiles(string rootPath, CancellationToken cancellationToken)
    {
        List<string> files = new();
        Stack<string> directories = new();
        directories.Push(rootPath);

        while (directories.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string directory = directories.Pop();

            string[] childDirectories;
            try
            {
                childDirectories = Directory.GetDirectories(directory);
            }
            catch
            {
                continue;
            }

            foreach (string childDirectory in childDirectories)
            {
                string name = Path.GetFileName(childDirectory);
                if (!string.IsNullOrEmpty(name) && !name.StartsWith('.'))
                    directories.Push(childDirectory);
            }

            string[] childFiles;
            try
            {
                childFiles = Directory.GetFiles(directory);
            }
            catch
            {
                continue;
            }

            foreach (string filePath in childFiles)
            {
                string fileName = Path.GetFileName(filePath);
                if (string.IsNullOrEmpty(fileName)
                    || fileName.StartsWith('.')
                    || !AudioFileFormats.IsSupported(filePath))
                {
                    continue;
                }

                files.Add(filePath);
            }
        }

        return files;
    }
}
