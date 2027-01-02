using SoundBar.Domain.Playback;

namespace SoundBar.Application.Abstractions;

public interface IExternalMediaProvider : IDisposable
{
    ExternalMediaState State { get; }

    event EventHandler? StateChanged;

    void Refresh();

    void SetLocalPlaybackActive(bool active);

    void TogglePlayPause();

    void Next();

    void Previous();

    void SeekToFraction(double fraction);

    void SkipForward();

    void SkipBackward();

    void ToggleShuffle();

    void ToggleRepeat();

    void Stop();
}
