using SoundBar.Application.Models;

namespace SoundBar.Infrastructure.Audio;

internal sealed class AudioReactiveAnalyzer
{
    private const float BassEndFrequency = 200f;
    private const float MidEndFrequency = 2000f;
    private const float DecibelFloor = -54f;
    private const float DecibelCeiling = 0f;
    private const float SilenceRms = 0.0005f;
    private const float MinimumOnsetIntervalSeconds = 0.135f;
    private const float FluxBaselineTimeConstant = 0.9f;
    private const float FluxDeviationTimeConstant = 0.7f;
    private const float OnsetThresholdFloor = 0.012f;
    private const float OnsetThresholdScale = 1.1f;
    private const float OnsetDeviationScale = 0.65f;
    private const float OnsetStrengthSpan = 0.012f;
    private const float MinimumOnsetStrength = 0.3f;
    private const float MaximumOnsetStrength = 1f;
    private const float StrongBandRiseThreshold = 0.12f;
    private const float TransientMaximumRiseThreshold = 0.2f;
    private const float TransientMinimumMeanRise = 0.018f;
    private const int TransientMinimumStrongBands = 2;
    private const float MaximumRiseFluxWeight = 0.25f;
    private const float TwoPi = MathF.PI * 2;
    private const float SqrtTwo = 1.41421356f;

    private readonly int _fftSize;
    private readonly float _sampleRate;
    private readonly float[] _window;
    private readonly int[] _bitReverse;
    private readonly int[] _binLowerBands;
    private readonly int[] _binUpperBands;
    private readonly float[] _binUpperWeights;
    private readonly int _halfSize;
    private readonly int _minimumOnsetIntervalSamples;
    private readonly float[] _mono;
    private readonly float[] _real;
    private readonly float[] _imag;
    private readonly float[] _bandPower;
    private readonly float[] _previousBands;

    private float _fluxBaseline;
    private float _fluxDeviation;
    private int _samplesSinceOnset;

    public AudioReactiveAnalyzer(int fftSize, float sampleRate, int bandCount)
    {
        _fftSize = fftSize;
        _sampleRate = sampleRate;
        _halfSize = fftSize / 2;
        _window = new float[fftSize];
        _bitReverse = new int[fftSize];
        _binLowerBands = new int[_halfSize + 1];
        _binUpperBands = new int[_halfSize + 1];
        _binUpperWeights = new float[_halfSize + 1];
        _mono = new float[fftSize];
        _real = new float[fftSize];
        _imag = new float[fftSize];
        _bandPower = new float[bandCount];
        _previousBands = new float[bandCount];
        Bands = new float[bandCount];
        _minimumOnsetIntervalSamples = Math.Max(1, (int)(sampleRate * MinimumOnsetIntervalSeconds));
        _samplesSinceOnset = _minimumOnsetIntervalSamples;

        int bits = 0;
        while ((1 << bits) < fftSize)
            bits++;

        for (int index = 0; index < fftSize; index++)
        {
            _window[index] = 0.5f * (1 - MathF.Cos(TwoPi * index / (fftSize - 1)));
            _bitReverse[index] = ReverseBits(index, bits);
        }

        MapBinsToBands();
    }

    public float Level { get; private set; }

    public float Bass { get; private set; }

    public float Mid { get; private set; }

    public float Treble { get; private set; }

    public float OnsetStrength { get; private set; }

    public long OnsetSequence { get; private set; }

    public float[] Bands { get; }

    public void Reset()
    {
        Level = 0;
        Bass = 0;
        Mid = 0;
        Treble = 0;
        OnsetStrength = 0;
        OnsetSequence = 0;
        _fluxBaseline = 0;
        _fluxDeviation = 0;
        _samplesSinceOnset = _minimumOnsetIntervalSamples;

        for (int band = 0; band < Bands.Length; band++)
        {
            Bands[band] = 0;
            _previousBands[band] = 0;
        }
    }

    public unsafe void Analyze(float** channels, uint channelCount, uint frameCount, int elapsedFrames)
    {
        if (channels is null || channelCount == 0 || frameCount == 0)
        {
            Clear();
            return;
        }

        int frames = (int)Math.Min(frameCount, (uint)_fftSize);
        int sourceOffset = (int)(frameCount - (uint)frames);
        Array.Clear(_mono, 0, _fftSize);

        int usedChannels = (int)Math.Min(channelCount, 2u);
        int mixedChannels = 0;

        for (int channel = 0; channel < usedChannels; channel++)
        {
            float* samples = channels[channel];
            if (samples is null)
                continue;

            for (int frame = 0; frame < frames; frame++)
                _mono[frame] += samples[sourceOffset + frame];

            mixedChannels++;
        }

        if (mixedChannels == 0)
        {
            Clear();
            return;
        }

        float inverseChannels = 1f / mixedChannels;
        double sumSquares = 0;
        for (int frame = 0; frame < frames; frame++)
        {
            float sample = _mono[frame] * inverseChannels;
            _mono[frame] = sample;
            sumSquares += sample * sample;
        }

        float rms = MathF.Sqrt((float)(sumSquares / frames));
        Level = DbToLevel(rms);
        int advanceFrames = elapsedFrames > 0 ? elapsedFrames : frames;
        AnalyzeSpectrum(frames);
        DetectOnset(advanceFrames);

        if (rms < SilenceRms && Level <= 0.001f)
            Level = 0;
    }

    private void MapBinsToBands()
    {
        float binWidth = _sampleRate / _fftSize;
        double logRange = Math.Log(
            AudioReactiveFrame.MaximumFrequency / AudioReactiveFrame.MinimumFrequency);
        int bandCount = Bands.Length;

        for (int bin = 1; bin <= _halfSize; bin++)
        {
            float frequency = bin * binWidth;
            if (frequency < AudioReactiveFrame.MinimumFrequency
                || frequency > AudioReactiveFrame.MaximumFrequency)
            {
                _binLowerBands[bin] = -1;
                _binUpperBands[bin] = -1;
                continue;
            }

            double normalized = Math.Log(frequency / AudioReactiveFrame.MinimumFrequency) / logRange;
            double position = Math.Clamp(normalized * bandCount - 0.5, 0, bandCount - 1);
            int lower = (int)Math.Floor(position);
            if (lower >= bandCount - 1)
            {
                _binLowerBands[bin] = bandCount - 1;
                _binUpperBands[bin] = bandCount - 1;
                _binUpperWeights[bin] = 0;
                continue;
            }

            float fraction = (float)(position - lower);
            _binLowerBands[bin] = lower;
            _binUpperBands[bin] = lower + 1;
            _binUpperWeights[bin] = fraction;
        }
    }

    private void AnalyzeSpectrum(int frames)
    {
        float windowSum = 0;
        for (int index = 0; index < _fftSize; index++)
        {
            if (index < frames)
            {
                float window = _window[index];
                _real[index] = _mono[index] * window;
                windowSum += window;
            }
            else
            {
                _real[index] = 0;
            }

            _imag[index] = 0;
        }

        if (windowSum <= 0)
        {
            ClearSpectrum();
            return;
        }

        Transform();

        Array.Clear(_bandPower, 0, _bandPower.Length);
        double bassPower = 0;
        double midPower = 0;
        double treblePower = 0;
        float binWidth = _sampleRate / _fftSize;

        for (int bin = 1; bin <= _halfSize; bin++)
        {
            float frequency = bin * binWidth;
            if (frequency > AudioReactiveFrame.MaximumFrequency)
                break;

            if (frequency < AudioReactiveFrame.MinimumFrequency)
                continue;

            double real = _real[bin];
            double imaginary = _imag[bin];
            double power = real * real + imaginary * imaginary;

            int lowerBand = _binLowerBands[bin];
            if (lowerBand >= 0)
            {
                int upperBand = _binUpperBands[bin];
                float upperWeight = _binUpperWeights[bin];
                _bandPower[lowerBand] += (float)power * (1 - upperWeight);
                if (upperBand != lowerBand)
                    _bandPower[upperBand] += (float)power * upperWeight;
            }

            if (frequency < BassEndFrequency)
                bassPower += power;
            else if (frequency < MidEndFrequency)
                midPower += power;
            else
                treblePower += power;
        }

        float normalization = SqrtTwo / windowSum;
        for (int band = 0; band < Bands.Length; band++)
            Bands[band] = DbToLevel(MathF.Sqrt(_bandPower[band]) * normalization);

        Bass = DbToLevel((float)Math.Sqrt(bassPower) * normalization);
        Mid = DbToLevel((float)Math.Sqrt(midPower) * normalization);
        Treble = DbToLevel((float)Math.Sqrt(treblePower) * normalization);
    }

    private void DetectOnset(int frames)
    {
        float meanRise = 0;
        float maximumRise = 0;
        int strongRiseCount = 0;

        for (int band = 0; band < Bands.Length; band++)
        {
            float rise = Bands[band] - _previousBands[band];
            if (rise > 0)
            {
                meanRise += rise;
                if (rise > maximumRise)
                    maximumRise = rise;
                if (rise > StrongBandRiseThreshold)
                    strongRiseCount++;
            }

            _previousBands[band] = Bands[band];
        }

        meanRise /= Bands.Length;
        float flux = meanRise + maximumRise * MaximumRiseFluxWeight;

        float deltaSeconds = frames / _sampleRate;
        _fluxBaseline = Smooth(_fluxBaseline, flux, deltaSeconds, FluxBaselineTimeConstant);
        _fluxDeviation = Smooth(_fluxDeviation, MathF.Abs(flux - _fluxBaseline), deltaSeconds, FluxDeviationTimeConstant);
        _samplesSinceOnset += frames;

        float threshold = _fluxBaseline * OnsetThresholdScale
            + _fluxDeviation * OnsetDeviationScale
            + OnsetThresholdFloor;
        if (_samplesSinceOnset >= _minimumOnsetIntervalSamples)
        {
            bool transient = maximumRise >= TransientMaximumRiseThreshold
                && strongRiseCount >= TransientMinimumStrongBands
                && meanRise >= TransientMinimumMeanRise;
            bool adaptive = flux > threshold;

            if (transient || adaptive)
            {
                float strength;
                if (transient)
                {
                    float strongFactor = Math.Min(strongRiseCount, 8) / 8f;
                    strength = 0.32f + 0.55f * maximumRise + 0.35f * strongFactor;
                }
                else
                {
                    float excess = flux - threshold;
                    strength = 0.32f + 0.9f * excess / (threshold + OnsetStrengthSpan);
                }

                if (strength >= MinimumOnsetStrength)
                {
                    OnsetStrength = Math.Min(strength, MaximumOnsetStrength);
                    OnsetSequence++;
                    _samplesSinceOnset = 0;
                    return;
                }
            }
        }

        OnsetStrength = 0;
    }

    private void Transform()
    {
        int size = _fftSize;

        for (int index = 0; index < size; index++)
        {
            int mirrored = _bitReverse[index];
            if (index >= mirrored)
                continue;

            (_real[index], _real[mirrored]) = (_real[mirrored], _real[index]);
            (_imag[index], _imag[mirrored]) = (_imag[mirrored], _imag[index]);
        }

        for (int length = 2; length <= size; length <<= 1)
        {
            int halfLength = length >> 1;
            float angle = -TwoPi / length;
            float stepReal = MathF.Cos(angle);
            float stepImaginary = MathF.Sin(angle);

            for (int start = 0; start < size; start += length)
            {
                float weightReal = 1;
                float weightImaginary = 0;

                for (int offset = 0; offset < halfLength; offset++)
                {
                    int evenIndex = start + offset;
                    int oddIndex = evenIndex + halfLength;
                    float oddReal = _real[oddIndex] * weightReal - _imag[oddIndex] * weightImaginary;
                    float oddImaginary = _real[oddIndex] * weightImaginary + _imag[oddIndex] * weightReal;

                    _real[oddIndex] = _real[evenIndex] - oddReal;
                    _imag[oddIndex] = _imag[evenIndex] - oddImaginary;
                    _real[evenIndex] += oddReal;
                    _imag[evenIndex] += oddImaginary;

                    float nextWeightReal = weightReal * stepReal - weightImaginary * stepImaginary;
                    weightImaginary = weightReal * stepImaginary + weightImaginary * stepReal;
                    weightReal = nextWeightReal;
                }
            }
        }
    }

    private void Clear()
    {
        Level = 0;
        Bass = 0;
        Mid = 0;
        Treble = 0;
        OnsetStrength = 0;
        ClearSpectrum();
    }

    private void ClearSpectrum()
    {
        for (int band = 0; band < Bands.Length; band++)
        {
            Bands[band] = 0;
            _previousBands[band] = 0;
        }

        Bass = 0;
        Mid = 0;
        Treble = 0;
    }

    private static float DbToLevel(float amplitude)
    {
        if (amplitude <= 0)
            return 0;

        float decibels = 20f * MathF.Log10(amplitude);
        return Math.Clamp((decibels - DecibelFloor) / (DecibelCeiling - DecibelFloor), 0, 1);
    }

    private static float Smooth(float current, float target, float deltaSeconds, float timeConstant)
    {
        float alpha = 1 - MathF.Exp(-deltaSeconds / timeConstant);
        return current + (target - current) * alpha;
    }

    private static int ReverseBits(int value, int bits)
    {
        int result = 0;
        for (int index = 0; index < bits; index++)
        {
            result = (result << 1) | (value & 1);
            value >>= 1;
        }

        return result;
    }
}
