using System.Diagnostics;
using SoundBar.Application.Models;

namespace SoundBar.Presentation.Effects;

internal sealed class SoundEffectEngine
{
    private const double DefaultFrameSeconds = 1.0 / 60.0;
    private const float VolumeAttackRate = 16f;
    private const float VolumeReleaseRate = 6f;
    private const float VolumeGain = 1.75f;

    private readonly SoundEffectCatalog _catalog;
    private readonly SoundEffectSignal _signal = new();
    private ISoundEffect? _currentEffect;
    private float _expansion;
    private float _volume = 1f;
    private bool _hasVolume;
    private long _lastTickTimestamp;

    public SoundEffectEngine(
        SoundEffectCatalog? catalog = null,
        SoundEffectSettings? settings = null)
    {
        _catalog = catalog ?? SoundEffectCatalog.CreateDefault();
        Settings = settings ?? SoundEffectSettings.Load();
        _currentEffect = ResolveCurrentEffect();
    }

    public SoundEffectSettings Settings { get; }

    public bool IsActive { get; private set; }

    public void CycleType()
    {
        Settings.CycleType();
        ResetEffects();
        _currentEffect = ResolveCurrentEffect();

        if (_currentEffect is null)
        {
            _signal.Reset();
            IsActive = false;
        }
    }

    public void CycleColor() => Settings.CycleColor();

    public void Update(
        AudioReactiveFrame frame,
        bool isPlaying,
        bool hasTrack,
        double expansion,
        float systemVolume)
    {
        _expansion = (float)Math.Clamp(expansion, 0, 1);

        if (!hasTrack)
        {
            _signal.SyncOnset(frame.OnsetSequence);
            Clear();
            return;
        }

        long now = Stopwatch.GetTimestamp();
        float deltaSeconds = _lastTickTimestamp == 0
            ? (float)DefaultFrameSeconds
            : (float)((now - _lastTickTimestamp) / (double)Stopwatch.Frequency);
        _lastTickTimestamp = now;
        deltaSeconds = Math.Clamp(deltaSeconds, 0.001f, 0.08f);

        UpdateVolume(systemVolume, deltaSeconds);

        if (_currentEffect is null)
        {
            _signal.SyncOnset(frame.OnsetSequence);
            _signal.Reset();
            IsActive = false;
            return;
        }

        _signal.Update(frame, deltaSeconds, _volume, out bool hasOnset, out float onsetStrength);
        _currentEffect.Update(new SoundEffectUpdateContext(
            _signal,
            deltaSeconds,
            _expansion,
            isPlaying,
            hasOnset,
            onsetStrength));

        IsActive = isPlaying || _signal.IsAudible || _currentEffect.IsAnimating;
        if (!IsActive)
        {
            _signal.Reset();
            _currentEffect.Reset();
        }
    }

    public void Clear()
    {
        _signal.Reset();
        ResetEffects();
        _hasVolume = false;
        IsActive = false;
    }

    public void DrawOuter(
        CGRect shapeRect,
        nfloat cornerRadius,
        double expansion)
    {
        _currentEffect?.DrawOuter(CreateRenderContext(
            shapeRect,
            cornerRadius,
            expansion,
            CGRect.Empty));
    }

    public void Draw(
        CGRect shapeRect,
        nfloat cornerRadius,
        double expansion,
        CGRect physicalNotchRect)
    {
        _currentEffect?.Draw(CreateRenderContext(
            shapeRect,
            cornerRadius,
            expansion,
            physicalNotchRect));
    }

    private ISoundEffect? ResolveCurrentEffect() =>
        Settings.Type == SoundEffectType.Off
            ? null
            : _catalog.Resolve(Settings.Type);

    private SoundEffectRenderContext CreateRenderContext(
        CGRect shapeRect,
        nfloat cornerRadius,
        double expansion,
        CGRect physicalNotchRect) =>
        new(
            shapeRect,
            cornerRadius,
            expansion,
            physicalNotchRect,
            Settings.Gradient,
            _signal,
            _volume);

    private void UpdateVolume(float systemVolume, float deltaSeconds)
    {
        float target = Math.Clamp(systemVolume * VolumeGain, 0f, 1f);
        if (!_hasVolume)
        {
            _hasVolume = true;
            _volume = target;
            return;
        }

        float rate = target > _volume ? VolumeAttackRate : VolumeReleaseRate;
        float response = 1 - MathF.Exp(-deltaSeconds * rate);
        _volume += (target - _volume) * response;
    }

    private void ResetEffects()
    {
        foreach (ISoundEffect effect in _catalog.All)
            effect.Reset();
    }
}
