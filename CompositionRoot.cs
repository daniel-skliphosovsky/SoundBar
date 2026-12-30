using SoundBar.Application.Library;
using SoundBar.Application.Playback;
using SoundBar.Infrastructure.Audio;
using SoundBar.Infrastructure.Library;
using SoundBar.Presentation.App;
using SoundBar.Presentation.Library;

namespace SoundBar;

internal static class CompositionRoot
{
    public static AppCoordinator CreateAppCoordinator()
    {
        AVTrackMetadataProvider metadataProvider = new();
        LibraryService libraryService = new(
            new JsonLibraryStore(),
            new FolderScanner(metadataProvider));

        return new AppCoordinator(
            new PlaybackController(
                new AVAudioEnginePlayer(),
                metadataProvider),
            libraryService,
            LibraryDisplaySettings.Load());
    }
}
