using SoundBar.Presentation.Shared;

namespace SoundBar.Presentation.Notch;

internal sealed class NotchHoverTracker : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(16);
    private static readonly nfloat HoverTolerance = 2;

    private readonly CGRect _entryRect;
    private CGRect _retainRect;
    private readonly NSTimer _timer;
    private bool _isHovered;
    private bool _disposed;

    public NotchHoverTracker(CGRect entryRect, CGRect retainRect)
    {
        _entryRect = Inflate(entryRect);
        _retainRect = Inflate(retainRect);
        _timer = CommonModeTimer.Create(PollInterval, _ => Poll());
    }

    public event Action<bool>? HoverChanged;

    public void UpdateRetainRect(CGRect retainRect) => _retainRect = Inflate(retainRect);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _timer.Invalidate();
        _timer.Dispose();
    }

    private void Poll()
    {
        if (_disposed)
            return;

        CGPoint pointer = NSEvent.CurrentMouseLocation;
        bool isHovered = _isHovered
            ? _retainRect.Contains(pointer)
            : _entryRect.Contains(pointer);

        if (isHovered == _isHovered)
            return;

        _isHovered = isHovered;
        HoverChanged?.Invoke(isHovered);
    }

    private static CGRect Inflate(CGRect rect) =>
        new(
            rect.X - HoverTolerance,
            rect.Y - HoverTolerance,
            rect.Width + HoverTolerance * 2,
            rect.Height + HoverTolerance * 2);
}
