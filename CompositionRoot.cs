using SoundBar.Application.Library;
using SoundBar.Application.Models;
using SoundBar.Application.Playback;
using SoundBar.Infrastructure.Audio;
using SoundBar.Infrastructure.Library;
using SoundBar.Infrastructure.Settings;
using SoundBar.Presentation.App;
using SoundBar.Presentation.Library;
using SoundBar.Presentation.Shared;

namespace SoundBar;

internal static class CompositionRoot
{
    public static AppCoordinator CreateAppCoordinator()
    {
        AVTrackMetadataProvider metadataProvider = new();
        LibraryService libraryService = new(
            new JsonLibraryStore(),
            new FolderScanner(metadataProvider));
        JsonAppConfigStore configStore = new();
        AppConfig config = configStore.Load();
        HotkeySettings hotkeys = new(
            config.Hotkeys.InsertIntoQueue,
            config.Hotkeys.RemoveFromQueue,
            (insertIntoQueue, removeFromQueue) =>
            {
                config.Hotkeys.InsertIntoQueue = insertIntoQueue;
                config.Hotkeys.RemoveFromQueue = removeFromQueue;
                configStore.Save(config);
            });

        return new AppCoordinator(
            new PlaybackController(
                new AVAudioEnginePlayer(),
                metadataProvider),
            libraryService,
            LibraryDisplaySettings.Load(),
            new CoreAudioSystemVolumeProvider(),
            hotkeys);
    }
}
