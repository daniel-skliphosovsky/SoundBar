using AVFoundation;
using SoundBar.Application.Abstractions;
using SoundBar.Domain.Playback;

namespace SoundBar.Infrastructure.Audio;

public sealed class AVTrackMetadataProvider : ITrackMetadataProvider
{
    private static readonly string[] AssetKeys =
    {
        ToKeyValueCodingName(nameof(AVAsset.CommonMetadata))
    };

    private static readonly string[] ValueKeys =
    {
        ToKeyValueCodingName(nameof(AVMetadataItem.Value))
    };

    private static readonly string TitleKey = AVMetadata.CommonKeyTitle.ToString();
    private static readonly string ArtistKey = AVMetadata.CommonKeyArtist.ToString();
    private static readonly string AlbumKey = AVMetadata.CommonKeyAlbumName.ToString();
    private static readonly string ArtworkKey = AVMetadata.CommonKeyArtwork.ToString();

    public async Task<TrackMetadata> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            return TrackMetadata.Empty;

        try
        {
            using AVAsset asset = AVAsset.FromUrl(NSUrl.FromFilename(filePath));
            await asset.LoadValuesTaskAsync(AssetKeys).WaitAsync(cancellationToken).ConfigureAwait(false);

            string? title = null;
            string? artist = null;
            string? album = null;
            byte[]? artwork = null;

            foreach (AVMetadataItem item in asset.CommonMetadata)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? commonKey = item.CommonKey;
                if (commonKey is null || !IsWantedKey(commonKey))
                    continue;

                await item.LoadValuesTaskAsync(ValueKeys).WaitAsync(cancellationToken).ConfigureAwait(false);

                switch (commonKey)
                {
                    case var key when key == TitleKey:
                        title ??= Normalize(item.StringValue);
                        break;

                    case var key when key == ArtistKey:
                        artist ??= Normalize(item.StringValue);
                        break;

                    case var key when key == AlbumKey:
                        album ??= Normalize(item.StringValue);
                        break;

                    case var key when key == ArtworkKey:
                        artwork ??= item.DataValue?.ToArray();
                        break;
                }
            }

            return new TrackMetadata(title, artist, album, artwork);
        }
        catch
        {
            return TrackMetadata.Empty;
        }
    }

    private static bool IsWantedKey(string key) =>
        key == TitleKey || key == ArtistKey || key == AlbumKey || key == ArtworkKey;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ToKeyValueCodingName(string propertyName) =>
        char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
}
