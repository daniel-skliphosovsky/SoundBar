using SoundBar.Application.Models;

namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectSignal
{
    internal const float SilenceThreshold = 0.004f;
    private const float DrumsMinimumFrequency = 40f;
    private const float DrumsMaximumFrequency = 220f;
    private const float VocalMinimumFrequency = 250f;
    private const float VocalMaximumFrequency = 4000f;
    private const float MelodyVocalMinimumFrequency = 250f;
    private const float MelodyVocalMaximumFrequency = 8000f;
    private const float VocalLowBleedScale = 0.35f;
    private const float VocalGain = 1.15f;
    private const float LevelAttackRate = 48f;
    private const float LevelReleaseRate = 9f;
    private const float BandAttackRate = 58f;
    private const float BandReleaseRate = 11f;
    private const float PulseDecayRate = 5.8f;

    private readonly float[] _bandLevels = new float[AudioReactiveFrame.BandCount];
    private long _lastOnsetSequence;

    public float Level { get; private set; }

    public float Bass { get; private set; }

    public float Mid { get; private set; }

    public float Treble { get; private set; }

    public float Pulse { get; private set; }

    public float Phase { get; private set; }

    public float Drums { get; private set; }

    public float Vocal { get; private set; }

    public float MelodyVocal { get; private set; }

    public bool IsAudible
    {
        get
        {
            if (Level > SilenceThreshold
                || Bass > SilenceThreshold
                || Mid > SilenceThreshold
                || Treble > SilenceThreshold
                || Pulse > 0.004f)
            {
                return true;
            }

            for (int band = 0; band < _bandLevels.Length; band++)
            {
                if (_bandLevels[band] > SilenceThreshold)
                    return true;
            }

            return false;
        }
    }

    public void SyncOnset(long onsetSequence) => _lastOnsetSequence = onsetSequence;

    public void Reset()
    {
        Level = 0;
        Bass = 0;
        Mid = 0;
        Treble = 0;
        Pulse = 0;
        Phase = 0;
        Drums = 0;
        Vocal = 0;
        MelodyVocal = 0;
        Array.Clear(_bandLevels, 0, _bandLevels.Length);
    }

    public void Update(
        AudioReactiveFrame frame,
        float deltaSeconds,
        float volumeScale,
        out bool hasOnset,
        out float onsetStrength)
    {
        volumeScale = Math.Clamp(volumeScale, 0f, 1f);

        if (frame.OnsetSequence < _lastOnsetSequence)
            _lastOnsetSequence = frame.OnsetSequence;

        Level = Smooth(
            Level,
            Math.Clamp(frame.Level, 0, 1) * volumeScale,
            deltaSeconds,
            LevelAttackRate,
            LevelReleaseRate);
        Bass = Smooth(
            Bass,
            Math.Clamp(frame.Bass, 0, 1) * volumeScale,
            deltaSeconds,
            LevelAttackRate,
            LevelReleaseRate);
        Mid = Smooth(
            Mid,
            Math.Clamp(frame.Mid, 0, 1) * volumeScale,
            deltaSeconds,
            LevelAttackRate,
            LevelReleaseRate);
        Treble = Smooth(
            Treble,
            Math.Clamp(frame.Treble, 0, 1) * volumeScale,
            deltaSeconds,
            LevelAttackRate,
            LevelReleaseRate);

        float[] bands = frame.Bands;
        int bandCount = Math.Min(bands.Length, _bandLevels.Length);
        for (int band = 0; band < bandCount; band++)
        {
            float target = Math.Clamp(bands[band], 0, 1) * volumeScale;
            _bandLevels[band] = Smooth(_bandLevels[band], target, deltaSeconds, BandAttackRate, BandReleaseRate);
        }

        for (int band = bandCount; band < _bandLevels.Length; band++)
            _bandLevels[band] = Smooth(_bandLevels[band], 0, deltaSeconds, BandAttackRate, BandReleaseRate);

        Phase += deltaSeconds * (0.45f + 0.75f * Level + 0.35f * Pulse);

        hasOnset = false;
        onsetStrength = 0;
        if (frame.OnsetSequence > _lastOnsetSequence)
        {
            _lastOnsetSequence = frame.OnsetSequence;
            if (frame.OnsetStrength > 0 && volumeScale > 0)
            {
                onsetStrength = Math.Clamp(frame.OnsetStrength, 0.2f, 1f) * volumeScale;
                Pulse = MathF.Max(Pulse, onsetStrength);
                hasOnset = true;
            }
        }

        Pulse *= MathF.Exp(-deltaSeconds * PulseDecayRate);
        if (Pulse < 0.002f)
            Pulse = 0;

        float lowBands = AverageBandRange(DrumsMinimumFrequency, DrumsMaximumFrequency);
        float lowGate = Math.Clamp(lowBands * 2f, 0, 1);
        Drums = Math.Clamp(lowBands + Pulse * lowGate * 0.45f, 0, 1);

        float lowBleed = lowBands * VocalLowBleedScale;
        float vocalBands = AverageBandRange(VocalMinimumFrequency, VocalMaximumFrequency);
        float melodyVocalBands = MathF.Max(
            vocalBands,
            AverageBandRange(MelodyVocalMinimumFrequency, MelodyVocalMaximumFrequency));
        Vocal = Math.Clamp((vocalBands - lowBleed) * VocalGain, 0, 1);
        MelodyVocal = Math.Clamp((melodyVocalBands - lowBleed) * VocalGain, 0, 1);
    }

    public float SampleMirroredBandLevel(int column, int columnCount)
    {
        if (columnCount <= 1)
            return SampleBandAtPosition(0);

        float center = (columnCount - 1) / 2f;
        float distanceFromCenter = MathF.Abs(column - center) / center;
        float frequencyPosition = 1f - distanceFromCenter;
        return SampleBandAtPosition(frequencyPosition * (_bandLevels.Length - 1));
    }

    private float AverageBandRange(float minimumFrequency, float maximumFrequency)
    {
        int bandCount = _bandLevels.Length;
        if (bandCount == 0 || maximumFrequency <= minimumFrequency)
            return 0;

        double minimumLog = Math.Log(AudioReactiveFrame.MinimumFrequency);
        double frequencyRangeLog = Math.Log(
            AudioReactiveFrame.MaximumFrequency / AudioReactiveFrame.MinimumFrequency);
        double start = (Math.Log(minimumFrequency) - minimumLog) / frequencyRangeLog * bandCount;
        double end = (Math.Log(maximumFrequency) - minimumLog) / frequencyRangeLog * bandCount;
        int startBand = Math.Clamp((int)Math.Floor(start), 0, bandCount - 1);
        int endBand = Math.Clamp((int)Math.Ceiling(end) - 1, startBand, bandCount - 1);

        float sum = 0;
        for (int band = startBand; band <= endBand; band++)
            sum += _bandLevels[band];

        return sum / (endBand - startBand + 1);
    }

    private float SampleBandAtPosition(float position)
    {
        if (_bandLevels.Length == 1)
            return _bandLevels[0];

        int lower = (int)MathF.Floor(position);
        if (lower >= _bandLevels.Length - 1)
            return _bandLevels[^1];

        float fraction = position - lower;
        return _bandLevels[lower] + (_bandLevels[lower + 1] - _bandLevels[lower]) * fraction;
    }

    private static float Smooth(
        float current,
        float target,
        float deltaSeconds,
        float attackRate,
        float releaseRate)
    {
        float rate = target > current ? attackRate : releaseRate;
        float response = 1 - MathF.Exp(-deltaSeconds * rate);
        return current + (target - current) * response;
    }
}
