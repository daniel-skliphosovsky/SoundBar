using System.Diagnostics;
using SoundBar.Application.Models;

namespace SoundBar.Presentation.App;

internal sealed class ExternalAudioReactiveFrameSource
{
    private const double BeatIntervalSeconds = 0.52;
    private const double DefaultDeltaSeconds = 1.0 / 60.0;
    private const double MaximumDeltaSeconds = 0.1;

    private readonly float[] _bands = new float[AudioReactiveFrame.BandCount];
    private long _lastTimestamp;
    private double _elapsedSeconds;
    private double _lastBeatTime;
    private long _onsetSequence;
    private float _onsetStrength;

    public AudioReactiveFrame Update()
    {
        long now = Stopwatch.GetTimestamp();
        double deltaSeconds = _lastTimestamp == 0
            ? DefaultDeltaSeconds
            : Math.Clamp(
                (now - _lastTimestamp) / (double)Stopwatch.Frequency,
                0,
                MaximumDeltaSeconds);
        _lastTimestamp = now;
        _elapsedSeconds += deltaSeconds;

        if (_elapsedSeconds - _lastBeatTime >= BeatIntervalSeconds)
        {
            _lastBeatTime = _elapsedSeconds;
            _onsetSequence++;
            _onsetStrength = 0.58f + 0.28f * (float)Math.Abs(Math.Sin(_elapsedSeconds * 0.9));
        }

        double beatPhase = (_elapsedSeconds - _lastBeatTime) / BeatIntervalSeconds;
        float beatEnvelope = (float)Math.Pow(Math.Clamp(1 - beatPhase, 0, 1), 2.4);
        float slowWave = 0.5f + 0.5f * MathF.Sin((float)(_elapsedSeconds * 1.35));
        float midWave = 0.5f + 0.5f * MathF.Sin((float)(_elapsedSeconds * 2.6 + 1.1));
        float highWave = 0.5f + 0.5f * MathF.Sin((float)(_elapsedSeconds * 4.7 + 2.3));

        float bass = Math.Clamp(0.34f + 0.5f * beatEnvelope + 0.14f * slowWave, 0, 1);
        float mid = Math.Clamp(0.3f + 0.32f * midWave + 0.22f * beatEnvelope, 0, 1);
        float treble = Math.Clamp(0.22f + 0.38f * highWave + 0.16f * midWave, 0, 1);
        float level = Math.Clamp(0.38f + 0.34f * beatEnvelope + 0.14f * slowWave, 0, 1);

        for (int index = 0; index < _bands.Length; index++)
        {
            float position = index / (float)(_bands.Length - 1);
            float lowWeight = 1f - position;
            float highWeight = position;
            float movement = 0.5f + 0.5f * MathF.Sin(
                (float)(_elapsedSeconds * (1.8 + position * 3.2))
                + index * 0.61f
                + _onsetSequence * 0.37f);
            float beatWeight = lowWeight * 0.48f + highWeight * 0.18f;
            _bands[index] = Math.Clamp(
                0.18f
                + 0.34f * movement
                + beatWeight * beatEnvelope * 1.15f
                + 0.1f * midWave,
                0,
                1);
        }

        return new AudioReactiveFrame(
            level,
            bass,
            mid,
            treble,
            _onsetStrength,
            _onsetSequence,
            _bands);
    }

    public void Reset()
    {
        _lastTimestamp = 0;
        _elapsedSeconds = 0;
        _lastBeatTime = 0;
        _onsetSequence = 0;
        _onsetStrength = 0;
        Array.Clear(_bands, 0, _bands.Length);
    }
}
