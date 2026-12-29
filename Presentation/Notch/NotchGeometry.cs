namespace SoundBar.Presentation.Notch;

internal sealed record NotchGeometry(
    CGRect ScreenFrame,
    CGRect NotchRect,
    nfloat NotchHeight)
{
    private const int MinimumNotchWidth = 80;
    private const int MaximumNotchWidth = 260;
    private const int MinimumNotchHeight = 20;
    private const int MaximumNotchHeight = 60;

    public static NotchGeometry? TryCreate(NSScreen screen)
    {
        CGRect leftArea = screen.AuxiliaryTopLeftArea;
        CGRect rightArea = screen.AuxiliaryTopRightArea;
        if (leftArea.Width <= 0 || rightArea.Width <= 0)
            return null;

        nfloat notchLeft = leftArea.X + leftArea.Width;
        nfloat notchRight = rightArea.X;
        nfloat notchWidth = notchRight - notchLeft;

        CGRect frame = screen.Frame;
        nfloat screenTop = frame.Y + frame.Height;
        nfloat notchHeight = screenTop - leftArea.Y;

        if (notchWidth < MinimumNotchWidth || notchWidth > MaximumNotchWidth)
            return null;

        if (notchHeight < MinimumNotchHeight || notchHeight > MaximumNotchHeight)
            return null;

        CGRect notchRect = new CGRect(notchLeft, screenTop - notchHeight, notchWidth, notchHeight);
        return new NotchGeometry(frame, notchRect, notchHeight);
    }
}
