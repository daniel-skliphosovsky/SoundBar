using System.Diagnostics;
using SoundBar.Application.Models;
using SoundBar.Domain.Playback;
using SoundBar.Presentation.Services;
using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Notch;

internal sealed class NotchController : IDisposable
{
    private static readonly TimeSpan FrameInterval = TimeSpan.FromSeconds(1.0 / 60.0);
    private static readonly TimeSpan ExpandDuration = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan CollapseDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(220);
    private const double EasingPower = 3;
    private const double MinimumDurationScale = 0.35;

    private readonly NotchGeometry _geometry;
    private readonly NSPanel _panel;
    private readonly NotchView _view;
    private readonly NotchHoverTracker _hoverTracker;

    private NSTimer? _animationTimer;
    private NSTimer? _revealTimer;
    private long _animationStartedAt;
    private double _animationStartExpansion;
    private double _animationTargetExpansion;
    private double _animationDurationSeconds;
    private long _revealStartedAt;
    private double _revealStart;
    private double _revealTarget;
    private double _revealDurationSeconds;
    private double _expansion;
    private double _reveal;
    private bool _isExpanded;
    private bool _hasTrack;
    private bool _disposed;

    private NotchController(NotchGeometry geometry)
    {
        _geometry = geometry;

        CGRect collapsedFrame = NotchLayout.GetPanelFrame(geometry, 0);

        _view = new NotchView(new CGRect(0, 0, collapsedFrame.Width, collapsedFrame.Height), geometry);
        _view.TogglePlayPauseRequested += () => TogglePlayPauseRequested?.Invoke();
        _view.SeekRequested += fraction => SeekRequested?.Invoke(fraction);
        _view.PreviousTrackRequested += () => PreviousTrackRequested?.Invoke();
        _view.NextTrackRequested += () => NextTrackRequested?.Invoke();
        _view.EffectTypeChanged += UpdateRevealTarget;

        _panel = new NSPanel(
            collapsedFrame,
            NSWindowStyle.Borderless | NSWindowStyle.NonactivatingPanel,
            NSBackingStore.Buffered,
            deferCreation: false)
        {
            Level = NSWindowLevel.ScreenSaver,
            Appearance = NSAppearance.GetAppearance(NSAppearance.NameDarkAqua),
            CollectionBehavior = NSWindowCollectionBehavior.CanJoinAllSpaces
                | NSWindowCollectionBehavior.FullScreenAuxiliary
                | NSWindowCollectionBehavior.Stationary
                | NSWindowCollectionBehavior.IgnoresCycle,
            IsOpaque = false,
            BackgroundColor = NSColor.Clear,
            HasShadow = false,
            IsMovable = false,
            MovableByWindowBackground = false,
            HidesOnDeactivate = false,
            AnimationBehavior = NSWindowAnimationBehavior.None,
            BecomesKeyOnlyIfNeeded = true,
            IgnoresMouseEvents = true,
            WorksWhenModal = true,
            ContentView = _view
        };

        _hoverTracker = new NotchHoverTracker(
            NotchLayout.GetShapeFrame(geometry, 0),
            NotchLayout.GetShapeFrame(geometry, 1));
        _hoverTracker.HoverChanged += OnHoverChanged;
        ApplyExpansion(0);
        ApplyReveal(0);
    }

    public event Action? TogglePlayPauseRequested;

    public event Action<double>? SeekRequested;

    public event Action? PreviousTrackRequested;

    public event Action? NextTrackRequested;

    public static NotchController? TryCreate()
    {
        foreach (NSScreen screen in NSScreen.Screens)
        {
            NotchGeometry? geometry = NotchGeometry.TryCreate(screen);
            if (geometry is not null)
                return new NotchController(geometry);
        }

        return null;
    }

    public void Show()
    {
        if (_disposed)
            return;

        _panel.OrderFrontRegardless();
    }

    public void ApplyState(PlaybackState state)
    {
        if (_disposed)
            return;

        _view.ApplyState(state);
        _hasTrack = state.Track is not null;
        UpdateRevealTarget();
    }

    public void ApplyWinterMode(bool enabled)
    {
        if (_disposed)
            return;

        _view.ApplyWinterMode(enabled);
    }

    public void UpdateAudioFrame(AudioReactiveFrame frame, float systemVolume)
    {
        if (_disposed)
            return;

        _view.UpdateAudioFrame(frame, systemVolume);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        StopAnimation();
        StopRevealAnimation();
        _hoverTracker.HoverChanged -= OnHoverChanged;
        _hoverTracker.Dispose();
        _panel.OrderOut(null);
        _panel.Dispose();
    }

    private void OnHoverChanged(bool isHovering)
    {
        if (_disposed || isHovering == _isExpanded)
            return;

        _isExpanded = isHovering;
        _panel.IgnoresMouseEvents = !isHovering;

        if (isHovering)
            HapticFeedbackService.PerformHoverFeedback();

        AnimateTo(
            isHovering ? 1 : 0,
            isHovering ? ExpandDuration : CollapseDuration);
        UpdateRevealTarget();
    }

    private void AnimateTo(double target, TimeSpan duration)
    {
        StopAnimation();

        _animationStartExpansion = _expansion;
        _animationTargetExpansion = target;

        double distance = Math.Abs(target - _expansion);
        if (distance < 0.0001)
        {
            ApplyExpansion(target);
            return;
        }

        _animationDurationSeconds = duration.TotalSeconds * Math.Max(MinimumDurationScale, distance);
        _animationStartedAt = Stopwatch.GetTimestamp();
        _animationTimer = CommonModeTimer.Create(FrameInterval, _ => OnAnimationTick());
    }

    private void OnAnimationTick()
    {
        double elapsedSeconds = (Stopwatch.GetTimestamp() - _animationStartedAt)
            / (double)Stopwatch.Frequency;
        double linearProgress = Math.Clamp(elapsedSeconds / _animationDurationSeconds, 0, 1);
        double easedProgress = 1 - Math.Pow(1 - linearProgress, EasingPower);
        double current = _animationStartExpansion
            + (_animationTargetExpansion - _animationStartExpansion) * easedProgress;

        ApplyExpansion(current);

        if (linearProgress >= 1)
        {
            StopAnimation();
            ApplyExpansion(_animationTargetExpansion);
        }
    }

    private void UpdateRevealTarget()
    {
        if (_disposed)
            return;

        bool shouldReveal = _isExpanded && _hasTrack && _view.IsEffectEnabled;
        AnimateRevealTo(shouldReveal ? 1 : 0);
    }

    private void AnimateRevealTo(double target)
    {
        if (Math.Abs(target - _revealTarget) < 0.0001)
            return;

        StopRevealAnimation();
        _revealStart = _reveal;
        _revealTarget = target;

        double distance = Math.Abs(target - _reveal);
        if (distance < 0.0001)
        {
            ApplyReveal(target);
            return;
        }

        _revealDurationSeconds = RevealDuration.TotalSeconds * Math.Max(MinimumDurationScale, distance);
        _revealStartedAt = Stopwatch.GetTimestamp();
        _revealTimer = CommonModeTimer.Create(FrameInterval, _ => OnRevealTick());
    }

    private void OnRevealTick()
    {
        double elapsedSeconds = (Stopwatch.GetTimestamp() - _revealStartedAt)
            / (double)Stopwatch.Frequency;
        double linearProgress = Math.Clamp(elapsedSeconds / _revealDurationSeconds, 0, 1);
        double easedProgress = 1 - Math.Pow(1 - linearProgress, EasingPower);
        double current = _revealStart + (_revealTarget - _revealStart) * easedProgress;

        ApplyReveal(current);

        if (linearProgress >= 1)
        {
            StopRevealAnimation();
            ApplyReveal(_revealTarget);
        }
    }

    private void ApplyExpansion(double expansion)
    {
        _expansion = Math.Clamp(expansion, 0, 1);
        ApplyGeometry();
        _view.SetExpansion(_expansion);
    }

    private void ApplyReveal(double reveal)
    {
        _reveal = Math.Clamp(reveal, 0, 1);
        ApplyGeometry();
        _view.SetEffectReveal(_reveal);
    }

    private void ApplyGeometry()
    {
        CGRect frame = NotchLayout.GetPanelFrame(_geometry, _expansion, _reveal);
        _panel.SetFrame(frame, display: true);
        _view.Frame = new CGRect(0, 0, frame.Width, frame.Height);
        _hoverTracker.UpdateRetainRect(NotchLayout.GetShapeFrame(_geometry, 1, _reveal));
    }

    private void StopAnimation()
    {
        _animationTimer?.Invalidate();
        _animationTimer?.Dispose();
        _animationTimer = null;
    }

    private void StopRevealAnimation()
    {
        _revealTimer?.Invalidate();
        _revealTimer?.Dispose();
        _revealTimer = null;
    }
}
