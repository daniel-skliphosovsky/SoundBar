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
    public const float MinimumFrequency = 40f;
    public const float MaximumFrequency = 16000f;

    public static AudioReactiveFrame Silence { get; } =
        new(0, 0, 0, 0, 0, 0, new float[BandCount]);
}
