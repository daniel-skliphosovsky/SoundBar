using SoundBar.Application.Playback;
using SoundBar.Infrastructure.Audio;
using SoundBar.Presentation.App;

namespace SoundBar;

internal static class CompositionRoot
{
    public static AppCoordinator CreateAppCoordinator() =>
        new(new PlaybackController(
            new AVAudioEnginePlayer(),
            new AVTrackMetadataProvider()));
}
