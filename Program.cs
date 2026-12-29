namespace SoundBar;

internal static class Program
{
    private static void Main()
    {
        NSApplication.Init();

        var application = NSApplication.SharedApplication;
        application.ActivationPolicy = NSApplicationActivationPolicy.Accessory;
        application.Delegate = new AppDelegate();
        application.Run();
    }
}
