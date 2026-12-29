using SoundBar.Domain.Playback;

namespace SoundBar.Application.Models;

public sealed class PlaybackFailedEventArgs : EventArgs
{
    public PlaybackFailedEventArgs(PlaybackError error)
    {
        Error = error;
    }

    public PlaybackError Error { get; }
}
