namespace SoundBar.Application.Models;

public sealed record AudioReactiveFrame(
    float Level,
    float Bass,
    float Mid,
    float Treble,
    float OnsetStrength,
    long OnsetSequence,
    float[] Bands)
{
    public const int BandCount = 24;

    public static AudioReactiveFrame Silence { get; } =
        new(0, 0, 0, 0, 0, 0, new float[BandCount]);
}
