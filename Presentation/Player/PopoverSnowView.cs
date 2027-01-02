using SoundBar.Presentation.Notch;
using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Player;

[Register(nameof(PopoverSnowView))]
internal sealed class PopoverSnowView : NSView
{
    private static readonly TimeSpan FrameInterval = TimeSpan.FromSeconds(1.0 / 60.0);

    private readonly SnowEffect _snowEffect = new();
    private NSTimer? _timer;
    private bool _disposed;

    public PopoverSnowView(CGRect frame)
        : base(frame)
    {
        Hidden = true;
    }

    public void SetEnabled(bool enabled)
    {
        if (_disposed)
            return;

        _snowEffect.SetEnabled(enabled);
        Hidden = !enabled;
        if (enabled)
            StartTimer();
        else
            StopTimer();

        NeedsDisplay = true;
    }

    public override NSView? HitTest(CGPoint point) => null;

    public override void DrawRect(CGRect dirtyRect)
    {
        _snowEffect.Draw(Bounds);
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            StopTimer();
        }

        base.Dispose(disposing);
    }

    private void StartTimer()
    {
        if (_timer is not null)
            return;

        _timer = CommonModeTimer.Create(FrameInterval, _ => OnTick());
    }

    private void StopTimer()
    {
        _timer?.Invalidate();
        _timer?.Dispose();
        _timer = null;
    }

    private void OnTick()
    {
        if (_disposed || Hidden || Window is not { IsVisible: true })
            return;

        if (_snowEffect.Update())
            NeedsDisplay = true;
    }
}
