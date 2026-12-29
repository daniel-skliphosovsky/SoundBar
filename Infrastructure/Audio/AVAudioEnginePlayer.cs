using System.Diagnostics.CodeAnalysis;
using AVFoundation;
using SoundBar.Application.Abstractions;
using SoundBar.Application.Models;
using SoundBar.Domain.Playback;

namespace SoundBar.Infrastructure.Audio;

public sealed class AVAudioEnginePlayer : IAudioPlayer
{
    private const int AnalysisWindowFrames = 1024;

    private readonly object _analysisLock = new();
    private float[] _bandsSnapshot = new float[AudioReactiveFrame.BandCount];

    private AVAudioEngine? _engine;
    private AVAudioPlayerNode? _playerNode;
    private AVAudioFile? _file;
    private AVAudioFile? _analysisFile;
    private AVAudioPcmBuffer? _analysisBuffer;
    private AudioReactiveAnalyzer? _analyzer;
    private double _sampleRate;
    private long _totalFrames;
    private long _scheduledStartFrame;
    private long _lastAnalysisFrame = -1;
    private double _pausedSeconds;
    private int _scheduleVersion;
    private float _level;
    private float _bass;
    private float _mid;
    private float _treble;
    private float _onsetStrength;
    private long _onsetSequence;
    private uint _analysisChannelCount;
    private bool _hasAnalysis;
    private volatile bool _isPlaying;
    private volatile bool _disposed;

    public event EventHandler? PlaybackCompleted;

    public event EventHandler<PlaybackFailedEventArgs>? PlaybackFailed;

    private TimeSpan Duration =>
        _sampleRate <= 0 || _totalFrames <= 0
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(_totalFrames / _sampleRate);

    public TimeSpan Position
    {
        get => TimeSpan.FromSeconds(ReadPositionSeconds());
        set
        {
            if (_disposed || _file is null || _playerNode is null || _sampleRate <= 0)
                return;

            long targetFrame = (long)Math.Round(Math.Clamp(value.TotalSeconds, 0, Duration.TotalSeconds) * _sampleRate);
            targetFrame = Math.Clamp(targetFrame, 0, _totalFrames);

            bool wasPlaying = _isPlaying;
            _isPlaying = false;
            _playerNode.Stop();
            Interlocked.Increment(ref _scheduleVersion);
            ResetAnalysis();

            _scheduledStartFrame = targetFrame;
            _pausedSeconds = targetFrame / _sampleRate;

            if (!ScheduleSegmentFrom(targetFrame))
                return;

            if (wasPlaying && targetFrame < _totalFrames)
                StartNode();
        }
    }

    public AudioReactiveFrame AudioFrame
    {
        get
        {
            if (!_isPlaying)
                return AudioReactiveFrame.Silence;

            lock (_analysisLock)
            {
                if (_disposed)
                    return AudioReactiveFrame.Silence;

                RefreshAnalysis();
                if (!_hasAnalysis)
                    return AudioReactiveFrame.Silence;

                return new AudioReactiveFrame(
                    _level,
                    _bass,
                    _mid,
                    _treble,
                    _onsetStrength,
                    _onsetSequence,
                    _bandsSnapshot);
            }
        }
    }

    [SuppressMessage(
        "Interoperability",
        "CA1422:Validate platform compatibility",
        Justification = "The non-deprecated Connect overload binds a macOS 27 selector that is unavailable on this macOS 26 host.")]
    public AudioLoadResult Load(string filePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        ReleaseResources();

        if (!File.Exists(filePath))
            return AudioLoadResult.Failure(PlaybackError.FileNotFound);

        AVAudioFile? file = null;
        AVAudioEngine? engine = null;
        AVAudioPlayerNode? playerNode = null;

        try
        {
            file = new AVAudioFile(NSUrl.FromFilename(filePath), out NSError? fileError);
            if (fileError is not null || file.Length <= 0)
                return FailAndRelease(PlaybackError.UnsupportedFormat, file, engine, playerNode);

            AVAudioFormat format = file.ProcessingFormat;
            if (format.SampleRate <= 0 || format.ChannelCount == 0)
                return FailAndRelease(PlaybackError.UnsupportedFormat, file, engine, playerNode);

            engine = new AVAudioEngine();
            playerNode = new AVAudioPlayerNode();
            engine.AttachNode(playerNode);

            engine.Connect(playerNode, engine.MainMixerNode, format);
            engine.Prepare();
            if (!engine.StartAndReturnError(out NSError? startError))
                return FailAndRelease(PlaybackError.PlaybackFailed, file, engine, playerNode);

            _file = file;
            _engine = engine;
            _playerNode = playerNode;
            _sampleRate = format.SampleRate;
            _totalFrames = file.Length;
            _scheduledStartFrame = 0;
            _pausedSeconds = 0;
            ResetAnalysis();
            PrepareAnalysis(filePath, format);
            _isPlaying = false;

            if (!ScheduleSegmentFrom(0))
            {
                ReleaseResources();
                return AudioLoadResult.Failure(PlaybackError.PlaybackFailed);
            }

            return AudioLoadResult.Success(Duration);
        }
        catch
        {
            return FailAndRelease(PlaybackError.UnsupportedFormat, file, engine, playerNode);
        }
    }

    public bool Play()
    {
        if (_disposed || _file is null || _playerNode is null)
            return false;

        if (_isPlaying)
            return true;

        if (_pausedSeconds >= Duration.TotalSeconds && !TryRewindScheduledSegment())
            return false;

        return StartNode();
    }

    public void Pause()
    {
        if (_disposed || !_isPlaying || _playerNode is null)
            return;

        _pausedSeconds = ReadPositionSeconds();
        _playerNode.Pause();
        _isPlaying = false;
        ResetAnalysis();
    }

    public void Stop()
    {
        if (_disposed || _playerNode is null)
            return;

        _isPlaying = false;
        _playerNode.Stop();
        Interlocked.Increment(ref _scheduleVersion);
        _pausedSeconds = 0;
        _scheduledStartFrame = 0;
        ResetAnalysis();

        if (_file is not null)
            ScheduleSegmentFrom(0);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Interlocked.Increment(ref _scheduleVersion);
        ReleaseResources();
    }

    [SuppressMessage(
        "Interoperability",
        "CA1422:Validate platform compatibility",
        Justification = "The non-deprecated Play overload binds a macOS 27 selector that is unavailable on this macOS 26 host.")]
    private bool StartNode()
    {
        if (_playerNode is null)
            return false;

        try
        {
            _playerNode.Play();
            _isPlaying = true;
            return true;
        }
        catch
        {
            PlaybackFailed?.Invoke(
                this,
                new PlaybackFailedEventArgs(PlaybackError.PlaybackFailed));
            return false;
        }
    }

    private bool TryRewindScheduledSegment()
    {
        _playerNode?.Stop();
        Interlocked.Increment(ref _scheduleVersion);
        _scheduledStartFrame = 0;
        _pausedSeconds = 0;
        return ScheduleSegmentFrom(0);
    }

    private bool ScheduleSegmentFrom(long startFrame)
    {
        if (_file is null || _playerNode is null || startFrame >= _totalFrames)
            return false;

        long remainingFrames = _totalFrames - startFrame;
        uint framesToPlay = (uint)Math.Min(remainingFrames, uint.MaxValue);
        int version = Interlocked.Increment(ref _scheduleVersion);

        try
        {
            _playerNode.ScheduleSegment(
                _file,
                startFrame,
                framesToPlay,
                null,
                AVAudioPlayerNodeCompletionCallbackType.PlayedBack,
                _ => OnSegmentCompleted(version));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void OnSegmentCompleted(int version)
    {
        if (_disposed || version != Volatile.Read(ref _scheduleVersion))
            return;

        if (!_isPlaying)
            return;

        _isPlaying = false;
        _pausedSeconds = Duration.TotalSeconds;
        ResetAnalysis();
        PlaybackCompleted?.Invoke(this, EventArgs.Empty);
    }

    private double ReadPositionSeconds()
    {
        if (!_isPlaying)
            return _pausedSeconds;

        long frame = ReadPositionFrames();
        return frame / _sampleRate;
    }

    private long ReadPositionFrames()
    {
        if (!_isPlaying || _playerNode is null)
            return (long)Math.Round(_pausedSeconds * _sampleRate);

        try
        {
            AVAudioTime? nodeTime = _playerNode.LastRenderTime;
            if (nodeTime is null || !nodeTime.SampleTimeValid)
                return (long)Math.Round(_pausedSeconds * _sampleRate);

            AVAudioTime? playerTime = _playerNode.GetPlayerTimeFromNodeTime(nodeTime);
            if (playerTime is null || !playerTime.SampleTimeValid)
                return (long)Math.Round(_pausedSeconds * _sampleRate);

            long currentFrame = _scheduledStartFrame + playerTime.SampleTime;
            return Math.Clamp(currentFrame, 0, _totalFrames);
        }
        catch
        {
            return (long)Math.Round(_pausedSeconds * _sampleRate);
        }
    }

    private void PrepareAnalysis(string filePath, AVAudioFormat playbackFormat)
    {
        if (playbackFormat.CommonFormat != AVAudioCommonFormat.PCMFloat32 || playbackFormat.ChannelCount == 0)
            return;

        try
        {
            AVAudioFile analysisFile = new(NSUrl.FromFilename(filePath), out NSError? analysisError);
            if (analysisError is not null)
            {
                analysisFile.Dispose();
                return;
            }

            AVAudioFormat analysisFormat = analysisFile.ProcessingFormat;
            if (analysisFormat.CommonFormat != AVAudioCommonFormat.PCMFloat32 || analysisFormat.ChannelCount == 0)
            {
                analysisFile.Dispose();
                return;
            }

            AVAudioPcmBuffer analysisBuffer = new(analysisFormat, AnalysisWindowFrames);
            AudioReactiveAnalyzer analyzer = new(
                AnalysisWindowFrames,
                (float)analysisFormat.SampleRate,
                AudioReactiveFrame.BandCount);

            lock (_analysisLock)
            {
                _analysisFile = analysisFile;
                _analysisBuffer = analysisBuffer;
                _analyzer = analyzer;
                _analysisChannelCount = analysisFormat.ChannelCount;
                _hasAnalysis = false;
            }
        }
        catch
        {
            _analysisFile?.Dispose();
            _analysisFile = null;
            _analysisBuffer = null;
            _analyzer = null;
            _analysisChannelCount = 0;
        }
    }

    private long ReadAnalysisFrame()
    {
        long frame = ReadPositionFrames();
        if (_playerNode is not null)
        {
            try
            {
                double latencySeconds = _playerNode.OutputPresentationLatency;
                if (latencySeconds > 0 && latencySeconds < 1)
                    frame -= (long)Math.Round(latencySeconds * _sampleRate);
            }
            catch
            {
                // Latency is an optional refinement; fall back to the render position.
            }
        }

        return Math.Clamp(frame, 0, _totalFrames);
    }

    private unsafe void RefreshAnalysis()
    {
        AVAudioFile? analysisFile = _analysisFile;
        AVAudioPcmBuffer? analysisBuffer = _analysisBuffer;
        AudioReactiveAnalyzer? analyzer = _analyzer;
        if (analysisFile is null || analysisBuffer is null || analyzer is null || _totalFrames <= 0 || _sampleRate <= 0)
            return;

        long currentFrame = ReadAnalysisFrame();
        if (_hasAnalysis && currentFrame == _lastAnalysisFrame)
            return;

        int elapsedFrames = _lastAnalysisFrame < 0
            ? AnalysisWindowFrames
            : (int)Math.Clamp(
                currentFrame - _lastAnalysisFrame,
                1,
                Math.Max(1, (int)Math.Round(_sampleRate * 0.25)));
        long startFrame = currentFrame - AnalysisWindowFrames;
        if (startFrame < 0)
            startFrame = 0;

        if (startFrame >= _totalFrames)
        {
            ClearPublishedAnalysis();
            return;
        }

        int channelCount = (int)_analysisChannelCount;
        nint channelDataPointer = analysisBuffer.FloatChannelData;
        if (channelDataPointer == IntPtr.Zero || channelCount <= 0)
            return;

        float** channels = (float**)channelDataPointer;
        for (int channel = 0; channel < channelCount; channel++)
        {
            float* samples = channels[channel];
            if (samples is null)
                continue;

            for (int frame = 0; frame < AnalysisWindowFrames; frame++)
                samples[frame] = 0;
        }

        try
        {
            uint framesToRead = (uint)Math.Min(AnalysisWindowFrames, _totalFrames - startFrame);
            analysisFile.FramePosition = startFrame;
            analysisFile.ReadIntoBuffer(analysisBuffer, framesToRead, out _);
        }
        catch
        {
            ClearPublishedAnalysis();
            return;
        }

        analyzer.Analyze(channels, (uint)channelCount, AnalysisWindowFrames, elapsedFrames);

        float[] bands = new float[AudioReactiveFrame.BandCount];
        Array.Copy(analyzer.Bands, bands, bands.Length);

        _level = analyzer.Level;
        _bass = analyzer.Bass;
        _mid = analyzer.Mid;
        _treble = analyzer.Treble;
        _onsetStrength = analyzer.OnsetStrength;
        _onsetSequence = analyzer.OnsetSequence;
        _bandsSnapshot = bands;
        _lastAnalysisFrame = currentFrame;
        _hasAnalysis = true;
    }

    private void ClearPublishedAnalysis()
    {
        _level = 0;
        _bass = 0;
        _mid = 0;
        _treble = 0;
        _onsetStrength = 0;
        _bandsSnapshot = new float[AudioReactiveFrame.BandCount];
        _lastAnalysisFrame = -1;
        _hasAnalysis = false;
    }

    private void ResetAnalysis()
    {
        lock (_analysisLock)
        {
            _level = 0;
            _bass = 0;
            _mid = 0;
            _treble = 0;
            _onsetStrength = 0;
            _onsetSequence = 0;
            _hasAnalysis = false;
            _lastAnalysisFrame = -1;
            _bandsSnapshot = new float[AudioReactiveFrame.BandCount];
            _analyzer?.Reset();
        }
    }

    private AudioLoadResult FailAndRelease(
        PlaybackError error,
        AVAudioFile? file,
        AVAudioEngine? engine,
        AVAudioPlayerNode? playerNode)
    {
        engine?.Stop();
        playerNode?.Dispose();
        engine?.Dispose();
        file?.Dispose();
        ResetAnalysis();
        return AudioLoadResult.Failure(error);
    }

    private void ReleaseResources()
    {
        if (_engine is not null)
            _engine.Stop();

        if (_playerNode is not null)
        {
            _playerNode.Stop();
            _playerNode.Dispose();
        }

        _engine?.Dispose();
        _file?.Dispose();

        lock (_analysisLock)
        {
            _analysisFile?.Dispose();
            _analysisFile = null;
            _analysisBuffer = null;
            _analyzer = null;
            _analysisChannelCount = 0;
        }

        _playerNode = null;
        _engine = null;
        _file = null;
        _sampleRate = 0;
        _totalFrames = 0;
        _scheduledStartFrame = 0;
        _pausedSeconds = 0;
        ResetAnalysis();
        _isPlaying = false;
    }
}
