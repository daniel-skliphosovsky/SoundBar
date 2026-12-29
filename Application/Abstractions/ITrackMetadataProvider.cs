using SoundBar.Domain.Playback;

namespace SoundBar.Application.Abstractions;

public interface ITrackMetadataProvider
{
    Task<TrackMetadata> ReadAsync(string filePath, CancellationToken cancellationToken = default);
}
