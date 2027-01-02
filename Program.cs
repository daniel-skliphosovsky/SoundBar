using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SoundBar;

internal static class Program
{
    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
    private const string RelaunchedEnvironmentVariable = "SOUNDBAR_RELAUNCHED";

    private static void Main()
    {
        if (RelaunchThroughLaunchServices())
            return;

        NSApplication.Init();

        var application = NSApplication.SharedApplication;
        application.ActivationPolicy = NSApplicationActivationPolicy.Accessory;
        application.Delegate = new AppDelegate();
        application.Run();
    }

    private static bool RelaunchThroughLaunchServices()
    {
        // TCC attributes audio-capture permission to the responsible process. When launched
        // directly from an IDE or terminal that parent lacks NSAudioCaptureUsageDescription,
        // so relaunch through LaunchServices to get our own bundle identity.
        if (getppid() == 1
            || Environment.GetEnvironmentVariable(RelaunchedEnvironmentVariable) == "1")
        {
            return false;
        }

        string bundlePath = NSBundle.MainBundle.BundlePath;
        if (string.IsNullOrEmpty(bundlePath)
            || !bundlePath.EndsWith(".app", StringComparison.Ordinal)
            || !Directory.Exists(bundlePath))
        {
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo("/usr/bin/open")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("-n");
            startInfo.ArgumentList.Add("-g");
            startInfo.ArgumentList.Add("--env");
            startInfo.ArgumentList.Add($"{RelaunchedEnvironmentVariable}=1");
            startInfo.ArgumentList.Add(bundlePath);

            using Process? process = Process.Start(startInfo);
            return process is not null
                && process.WaitForExit(3000)
                && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    [DllImport(SystemLibrary)]
    private static extern int getppid();
}
