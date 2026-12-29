namespace SoundBar.Presentation.Shared;

internal static class CommonModeTimer
{
    public static NSTimer Create(TimeSpan interval, Action<NSTimer> handler)
    {
        NSTimer timer = NSTimer.CreateRepeatingTimer(interval, handler);
        NSRunLoop.Main.AddTimer(timer, NSRunLoopMode.Common);
        return timer;
    }
}
