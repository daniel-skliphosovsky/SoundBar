using SoundBar.Domain.Library;

namespace SoundBar.Application.Abstractions;

public interface IFolderScanner
{
    Task<IReadOnlyList<LibraryTrack>> ScanAsync(
        string folderPath,
        CancellationToken cancellationToken = default);

    Task<LibraryTrack?> ScanFileAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
