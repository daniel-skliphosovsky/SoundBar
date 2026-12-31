using SoundBar.Application.Models;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Effects;
using SoundBar.Presentation.Shared;
using SoundBar.Presentation.Theming;

namespace SoundBar.Presentation.Notch;

[Register(nameof(NotchView))]
internal sealed class NotchView : NSView
{
    private const double ContentFadeStart = 0.3;
    private const double HiddenContentThreshold = 0.02;

    private readonly NotchContentView _contentView;
    private readonly SoundEffectEngine _effectEngine;
    private readonly SnowEffect _snowEffect = new();
    private readonly nfloat _notchWidth;
    private readonly nfloat _notchHeight;
    private double _expansion;
    private double _effectReveal;
    private nfloat _shapeCornerRadius = NotchLayout.CollapsedCornerRadius;
    private bool _isPlaying;
    private bool _hasTrack;
    private bool _winterMode;

    public NotchView(CGRect frame, NotchGeometry geometry)
        : base(frame)
    {
        _notchWidth = geometry.NotchRect.Width;
        _notchHeight = geometry.NotchHeight;
        _effectEngine = new SoundEffectEngine();

        _contentView = new NotchContentView
        {
            Hidden = true,
            AlphaValue = 0
        };
        _contentView.TogglePlayPauseRequested += () => TogglePlayPauseRequested?.Invoke();
        _contentView.SeekRequested += fraction => SeekRequested?.Invoke(fraction);
        _contentView.PreviousTrackRequested += () => PreviousTrackRequested?.Invoke();
        _contentView.NextTrackRequested += () => NextTrackRequested?.Invoke();
        _contentView.CycleEffectTypeRequested += OnCycleEffectType;
        _contentView.CycleEffectColorRequested += OnCycleEffectColor;
        _contentView.ApplyEffectSettings(_effectEngine.Settings);

        AddSubview(_contentView);

        ApplyState(PlaybackState.Empty);
    }

    public event Action? TogglePlayPauseRequested;

    public event Action<double>? SeekRequested;

    public event Action? PreviousTrackRequested;

    public event Action? NextTrackRequested;

    public event Action? EffectTypeChanged;

    public bool IsEffectEnabled => _effectEngine.Settings.Type != SoundEffectType.Off;

    public override bool AcceptsFirstMouse(NSEvent? evt) => true;

    public void SetExpansion(double expansion)
    {
        double progress = Math.Clamp(expansion, 0, 1);
        _expansion = progress;
        _shapeCornerRadius = NotchLayout.GetCornerRadius(progress);

        double fadeProgress = Math.Clamp(
            (progress - ContentFadeStart) / (1 - ContentFadeStart),
            0,
            1);
        _contentView.AlphaValue = (nfloat)fadeProgress;
        _contentView.Hidden = progress <= HiddenContentThreshold;

        UpdateSublayers();
        NeedsDisplay = true;
    }

    public void SetEffectReveal(double reveal)
    {
        double clamped = Math.Clamp(reveal, 0, 1);
        if (Math.Abs(clamped - _effectReveal) < 0.0001)
            return;

        _effectReveal = clamped;
        UpdateSublayers();
        NeedsDisplay = true;
    }

    public void ApplyState(PlaybackState state)
    {
        _isPlaying = state.IsPlaying;
        _hasTrack = state.Track is not null;
        if (!_hasTrack)
        {
            _effectEngine.Clear();
            NeedsDisplay = true;
        }

        _contentView.ApplyState(state);
    }

    public void ApplyWinterMode(bool enabled)
    {
        _winterMode = enabled;
        _snowEffect.SetEnabled(enabled);
        RefreshSubviews(this);
        NeedsDisplay = true;
    }

    public void UpdateAudioFrame(AudioReactiveFrame frame, float systemVolume)
    {
        bool wasActive = _effectEngine.IsActive;
        _effectEngine.Update(frame, _isPlaying, _hasTrack, _expansion, systemVolume);
        bool snowActive = _snowEffect.Update();

        if (_effectEngine.IsActive || wasActive || snowActive)
            NeedsDisplay = true;
    }

    public override void Layout()
    {
        base.Layout();
        UpdateSublayers();
    }

    public override NSView? HitTest(CGPoint point)
    {
        CGPoint local = Superview is null ? point : ConvertPointFromView(point, Superview);
        CGRect shapeRect = NotchLayout.GetShapeRect(Bounds);
        NSBezierPath shape = NotchShape.CreatePath(
            shapeRect,
            NotchLayout.GetTopFlare(_expansion),
            _shapeCornerRadius);
        if (!shape.Contains(local))
            return null;

        return base.HitTest(point);
    }

    public override void DrawRect(CGRect dirtyRect)
    {
        CGRect shapeRect = NotchLayout.GetShapeRect(Bounds);
        nfloat flare = NotchLayout.GetTopFlare(_expansion);
        NSBezierPath shape = NotchShape.CreatePath(shapeRect, flare, _shapeCornerRadius);

        if (_hasTrack)
            _effectEngine.DrawOuter(shapeRect, _shapeCornerRadius, _expansion);

        AppColors.NotchBackground.SetFill();
        shape.Fill();

        if (!_hasTrack && !_winterMode)
            return;

        NSGraphicsContext? graphicsContext = NSGraphicsContext.CurrentContext;
        if (graphicsContext is null)
            return;

        CGRect physicalNotchRect = new(
            Bounds.Width / 2 - _notchWidth / 2,
            Bounds.Height - _notchHeight,
            _notchWidth,
            _notchHeight);

        graphicsContext.SaveGraphicsState();
        shape.AddClip();
        if (_hasTrack)
        {
            _effectEngine.Draw(
                shapeRect,
                _shapeCornerRadius,
                _expansion,
                physicalNotchRect);
        }

        if (_winterMode)
            _snowEffect.Draw(shapeRect);
        graphicsContext.RestoreGraphicsState();
    }

    private void UpdateSublayers()
    {
        _contentView.Frame = NotchLayout.GetContentRect(Bounds, _expansion, _effectReveal);
        _contentView.NeedsLayout = true;
    }

    private void OnCycleEffectType()
    {
        _effectEngine.CycleType();
        _contentView.ApplyEffectSettings(_effectEngine.Settings);
        EffectTypeChanged?.Invoke();
        NeedsDisplay = true;
    }

    private void OnCycleEffectColor()
    {
        _effectEngine.CycleColor();
        _contentView.ApplyEffectSettings(_effectEngine.Settings);
        NeedsDisplay = true;
    }

    private static void RefreshSubviews(NSView view)
    {
        view.NeedsDisplay = true;
        foreach (NSView subview in view.Subviews)
            RefreshSubviews(subview);
    }
}
