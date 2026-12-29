using SoundBar.Application.Models;

namespace SoundBar.Application.Abstractions;

public interface IAudioPlayer : IDisposable
{
    TimeSpan Position { get; set; }

    AudioReactiveFrame AudioFrame { get; }

    event EventHandler? PlaybackCompleted;

    event EventHandler<PlaybackFailedEventArgs>? PlaybackFailed;

    AudioLoadResult Load(string filePath);

    bool Play();

    void Pause();

    void Stop();
}
