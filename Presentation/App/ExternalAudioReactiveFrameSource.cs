using System.Diagnostics;
using SoundBar.Application.Models;
using SoundBar.Infrastructure.Audio;

namespace SoundBar.Presentation.App;

internal sealed class ExternalAudioReactiveFrameSource : IDisposable
{
    private const int AnalysisWindowFrames = 1024;
    private const double StaleFrameSeconds = 0.2;

    private readonly SystemAudioTap _tap = new();
    private readonly float[] _left = new float[AnalysisWindowFrames];
    private readonly float[] _right = new float[AnalysisWindowFrames];

    private AudioReactiveAnalyzer? _analyzer;
    private double _analyzerSampleRate;
    private long _lastEndFrame = -1;
    private long _lastAnalysisTimestamp;
    private AudioReactiveFrame _lastFrame = AudioReactiveFrame.Silence;
    private bool _active;
    private bool _disposed;

    public void SetActive(bool active)
    {
        if (_disposed)
            return;

        if (_active != active)
        {
            _active = active;
            Reset();
        }

        _tap.SetActive(active);
    }

    public void Reset()
    {
        _analyzer?.Reset();
        _lastEndFrame = -1;
        _lastAnalysisTimestamp = 0;
        _lastFrame = AudioReactiveFrame.Silence;
    }

    public unsafe AudioReactiveFrame Update()
    {
        if (_disposed || !_active || !_tap.IsRunning)
            return AudioReactiveFrame.Silence;

        double sampleRate = _tap.SampleRate;
        if (_analyzer is null || Math.Abs(sampleRate - _analyzerSampleRate) > 0.5)
        {
            _analyzer = new AudioReactiveAnalyzer(
                AnalysisWindowFrames,
                (float)sampleRate,
                AudioReactiveFrame.BandCount);
            _analyzerSampleRate = sampleRate;
            _lastEndFrame = -1;
        }

        int frames = _tap.ReadLatest(_left, _right, AnalysisWindowFrames, out long endFrame);
        long now = Stopwatch.GetTimestamp();
        if (frames == 0 || endFrame == 0)
            return AudioReactiveFrame.Silence;

        if (endFrame == _lastEndFrame)
        {
            if (_lastAnalysisTimestamp == 0
                || Stopwatch.GetElapsedTime(_lastAnalysisTimestamp, now).TotalSeconds
                    > StaleFrameSeconds)
            {
                _analyzer.Reset();
                _lastFrame = AudioReactiveFrame.Silence;
                return AudioReactiveFrame.Silence;
            }

            return _lastFrame;
        }

        int elapsedFrames = _lastEndFrame < 0
            ? AnalysisWindowFrames
            : (int)Math.Clamp(
                endFrame - _lastEndFrame,
                1,
                Math.Max(1, (int)Math.Round(sampleRate * 0.25)));

        fixed (float* leftPointer = _left)
        fixed (float* rightPointer = _right)
        {
            float** channels = stackalloc float*[2];
            channels[0] = leftPointer;
            channels[1] = rightPointer;
            _analyzer.Analyze(channels, 2, AnalysisWindowFrames, elapsedFrames);
        }

        float[] bands = new float[AudioReactiveFrame.BandCount];
        Array.Copy(_analyzer.Bands, bands, bands.Length);
        _lastFrame = new AudioReactiveFrame(
            _analyzer.Level,
            _analyzer.Bass,
            _analyzer.Mid,
            _analyzer.Treble,
            _analyzer.OnsetStrength,
            _analyzer.OnsetSequence,
            bands);
        _lastEndFrame = endFrame;
        _lastAnalysisTimestamp = now;
        return _lastFrame;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _active = false;
        _tap.SetActive(false);
        _tap.Dispose();
    }
}
