using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SoundBar;

internal static class Program
{
    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
    private const string RelaunchedEnvironmentVariable = "SOUNDBAR_RELAUNCHED";
    private const string RelaunchFlagValue = "1";
    private const string BundleExtension = ".app";
    private const string LaunchServicesOpenExecutable = "/usr/bin/open";
    private const string NewInstanceArgument = "-n";
    private const string BackgroundLaunchArgument = "-g";
    private const string EnvironmentVariableArgument = "--env";
    private const int RelaunchWaitMilliseconds = 3000;

    private static void Main()
    {
        if (RelaunchThroughLaunchServices())
            return;

        NSApplication.Init();

        NSApplication application = NSApplication.SharedApplication;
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
            || Environment.GetEnvironmentVariable(RelaunchedEnvironmentVariable) == RelaunchFlagValue)
        {
            return false;
        }

        string bundlePath = NSBundle.MainBundle.BundlePath;
        if (string.IsNullOrEmpty(bundlePath)
            || !bundlePath.EndsWith(BundleExtension, StringComparison.Ordinal)
            || !Directory.Exists(bundlePath))
        {
            return false;
        }

        try
        {
            ProcessStartInfo startInfo = new(LaunchServicesOpenExecutable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add(NewInstanceArgument);
            startInfo.ArgumentList.Add(BackgroundLaunchArgument);
            startInfo.ArgumentList.Add(EnvironmentVariableArgument);
            startInfo.ArgumentList.Add($"{RelaunchedEnvironmentVariable}={RelaunchFlagValue}");
            startInfo.ArgumentList.Add(bundlePath);

            using Process? process = Process.Start(startInfo);
            return process is not null
                && process.WaitForExit(RelaunchWaitMilliseconds)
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
