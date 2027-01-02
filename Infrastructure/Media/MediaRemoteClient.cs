using System.Runtime.InteropServices;

namespace SoundBar.Infrastructure.Media;

internal sealed class MediaRemoteClient
{
    public const int PlayCommand = 0;
    public const int PauseCommand = 1;
    public const int StopCommand = 3;
    public const int NextTrackCommand = 4;
    public const int PreviousTrackCommand = 5;
    public const int ToggleShuffleCommand = 6;
    public const int ToggleRepeatCommand = 7;
    public const int SkipForwardCommand = 17;
    public const int SkipBackwardCommand = 18;

    private const string FrameworkPath =
        "/System/Library/PrivateFrameworks/MediaRemote.framework/MediaRemote";
    private const string SendCommandExport = "MRMediaRemoteSendCommand";
    private const string SetElapsedTimeExport = "MRMediaRemoteSetElapsedTime";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte SendCommandDelegate(int command, IntPtr options);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte SetElapsedTimeDelegate(double elapsedTime);

    private readonly SendCommandDelegate _sendCommand;
    private readonly SetElapsedTimeDelegate _setElapsedTime;

    private MediaRemoteClient(
        SendCommandDelegate sendCommand,
        SetElapsedTimeDelegate setElapsedTime)
    {
        _sendCommand = sendCommand;
        _setElapsedTime = setElapsedTime;
    }

    public static MediaRemoteClient? TryCreate()
    {
        try
        {
            if (!NativeLibrary.TryLoad(FrameworkPath, out IntPtr handle))
                return null;

            if (!NativeLibrary.TryGetExport(handle, SendCommandExport, out IntPtr sendPtr)
                || !NativeLibrary.TryGetExport(handle, SetElapsedTimeExport, out IntPtr seekPtr))
            {
                return null;
            }

            SendCommandDelegate send = Marshal.GetDelegateForFunctionPointer<SendCommandDelegate>(sendPtr);
            SetElapsedTimeDelegate seek = Marshal.GetDelegateForFunctionPointer<SetElapsedTimeDelegate>(seekPtr);
            return new MediaRemoteClient(send, seek);
        }
        catch
        {
            return null;
        }
    }

    public bool SendCommand(int command)
    {
        try
        {
            return _sendCommand(command, IntPtr.Zero) != 0;
        }
        catch
        {
            return false;
        }
    }

    public bool SetElapsedTime(double seconds)
    {
        try
        {
            return _setElapsedTime(Math.Max(0, seconds)) != 0;
        }
        catch
        {
            return false;
        }
    }
}
