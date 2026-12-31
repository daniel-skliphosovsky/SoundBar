using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using AppKit;
using Foundation;
using ObjCRuntime;
using SoundBar.Application.Abstractions;
using SoundBar.Domain.Playback;

namespace SoundBar.Infrastructure.Media;

internal sealed class SystemExternalMediaProvider : IExternalMediaProvider
{
    private const string CoreAudioFramework = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string CoreFoundationFramework = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const uint SystemObjectId = 1;
    private const uint PropertyScopeGlobal = 0x676C6F62;
    private const uint ElementMain = 0;
    private const uint ProcessObjectListSelector = 0x70727323;
    private const uint ProcessPidSelector = 0x70706964;
    private const uint ProcessBundleIdSelector = 0x70626964;
    private const uint ProcessIsRunningOutputSelector = 0x7069726F;
    private const uint Utf8Encoding = 0x08000100;
    private static readonly long DetectionIntervalTicks = Stopwatch.Frequency / 2;
    private static readonly long PauseOutputGraceTicks = Stopwatch.Frequency * 3 / 2;
    private const double PositionReportIntervalSeconds = 0.2;
    private const double PositionChangeToleranceSeconds = 0.02;
    private const int InitialOutputConfirmationCount = 2;
    private const string SpotifyNotification = "com.spotify.client.PlaybackStateChanged";
    private const string MusicNotification = "com.apple.iTunes.playerInfo";
    private const string SpotifyBundleId = "com.spotify.client";
    private const string MusicBundleId = "com.apple.Music";

    private static readonly HashSet<string> AllowedAppleBundles = new(StringComparer.OrdinalIgnoreCase)
    {
        MusicBundleId,
        "com.apple.Safari",
        "com.apple.QuickTimePlayerX",
        "com.apple.TV",
        "com.apple.Podcasts",
        "com.apple.iBooksX",
        "com.apple.WebKit.WebContent"
    };

    private readonly MediaRemoteClient? _mediaRemote;
    private readonly NotificationObserver _notificationObserver;
    private readonly Dictionary<string, ObservedMetadata> _observedMetadata = new(StringComparer.OrdinalIgnoreCase);

    private ExternalMediaState _state = ExternalMediaState.Empty;
    private long _lastDetectionTimestamp;
    private long _awaitingOutputStopUntil;
    private long _outputLossGraceUntil;
    private long _positionTimestamp;
    private double _positionSeconds;
    private double _lastReportedPositionSeconds;
    private double _durationSeconds;
    private string _title = string.Empty;
    private string _artist = string.Empty;
    private string _activeApplicationName = string.Empty;
    private string _activeIdentity = string.Empty;
    private string _activeBundleIdentifier = string.Empty;
    private int _activePid;
    private bool _isActive;
    private bool _isPlaying;
    private bool _pausedByUser;
    private bool _shuffleEnabled;
    private bool _repeatEnabled;
    private bool _metadataDirty;
    private AudioProcess? _pendingProcess;
    private int _pendingConfirmationCount;
    private bool _disposed;

    public SystemExternalMediaProvider()
    {
        _mediaRemote = MediaRemoteClient.TryCreate();
        _notificationObserver = new NotificationObserver(OnDistributedNotification);
        NSDistributedNotificationCenter center = NSDistributedNotificationCenter.DefaultCenter;
        center.AddObserver(
            _notificationObserver,
            new Selector(NotificationObserver.HandleSelector),
            SpotifyNotification,
            null,
            NSNotificationSuspensionBehavior.DeliverImmediately);
        center.AddObserver(
            _notificationObserver,
            new Selector(NotificationObserver.HandleSelector),
            MusicNotification,
            null,
            NSNotificationSuspensionBehavior.DeliverImmediately);
    }

    public event EventHandler? StateChanged;

    public ExternalMediaState State => _state;

    public void Refresh()
    {
        if (_disposed)
            return;

        long now = Stopwatch.GetTimestamp();
        bool changed = false;

        if (_lastDetectionTimestamp == 0
            || now - _lastDetectionTimestamp >= DetectionIntervalTicks)
        {
            _lastDetectionTimestamp = now;
            changed = DetectOutputProcess() || changed;
        }

        if (_isActive && !IsProcessRunning(_activePid))
        {
            ClearActiveSession();
            changed = true;
        }

        if (_metadataDirty)
        {
            _metadataDirty = false;
            if (_isActive && ApplyObservedMetadata())
                changed = true;
        }

        if (_isActive)
        {
            double position = GetCurrentPositionSeconds();
            if (Math.Abs(position - _lastReportedPositionSeconds) >= PositionReportIntervalSeconds)
                changed = true;
        }

        if (changed)
            PublishState();
        else if (_state.IsActive && !_isActive)
            PublishState();
    }

    public void TogglePlayPause()
    {
        if (_disposed)
            return;

        if (!_isActive)
            return;

        long now = Stopwatch.GetTimestamp();
        _positionSeconds = GetCurrentPositionSeconds(now);
        _positionTimestamp = now;
        bool willPlay = !_isPlaying;
        _mediaRemote?.SendCommand(willPlay
            ? MediaRemoteClient.PlayCommand
            : MediaRemoteClient.PauseCommand);
        _isPlaying = willPlay;
        _pausedByUser = !willPlay;
        _awaitingOutputStopUntil = willPlay ? 0 : now + PauseOutputGraceTicks;
        _outputLossGraceUntil = willPlay ? now + PauseOutputGraceTicks : 0;
        PublishState();
    }

    public void Next()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.NextTrackCommand);
        ResetPosition();
        PublishState();
    }

    public void Previous()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.PreviousTrackCommand);
        ResetPosition();
        PublishState();
    }

    public void SeekToFraction(double fraction)
    {
        if (_disposed || !_isActive || _durationSeconds <= 0)
            return;

        double clamped = Math.Clamp(fraction, 0, 1);
        double seconds = clamped * _durationSeconds;
        _mediaRemote?.SetElapsedTime(seconds);
        _positionSeconds = seconds;
        _positionTimestamp = Stopwatch.GetTimestamp();
        PublishState();
    }

    public void SkipForward()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.SkipForwardCommand);
        _positionSeconds = GetCurrentPositionSeconds() + 10;
        _positionTimestamp = Stopwatch.GetTimestamp();
        if (_durationSeconds > 0)
            _positionSeconds = Math.Min(_positionSeconds, _durationSeconds);
        PublishState();
    }

    public void SkipBackward()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.SkipBackwardCommand);
        _positionSeconds = Math.Max(0, GetCurrentPositionSeconds() - 10);
        _positionTimestamp = Stopwatch.GetTimestamp();
        PublishState();
    }

    public void ToggleShuffle()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.ToggleShuffleCommand);
        _shuffleEnabled = !_shuffleEnabled;
        PublishState();
    }

    public void ToggleRepeat()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.ToggleRepeatCommand);
        _repeatEnabled = !_repeatEnabled;
        PublishState();
    }

    public void Stop()
    {
        if (_disposed || !_isActive)
            return;

        _mediaRemote?.SendCommand(MediaRemoteClient.StopCommand);
        ClearActiveSession();
        PublishState();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        NSDistributedNotificationCenter center = NSDistributedNotificationCenter.DefaultCenter;
        center.RemoveObserver(_notificationObserver, SpotifyNotification, null);
        center.RemoveObserver(_notificationObserver, MusicNotification, null);
        _notificationObserver.Dispose();
        _state = ExternalMediaState.Empty;
    }

    private bool DetectOutputProcess()
    {
        List<AudioProcess> outputs = ReadOutputProcesses();
        AudioProcess? candidate = null;
        if (outputs.Count > 0)
        {
            if (_isActive)
                candidate = outputs.FirstOrDefault(IsSameApp);

            candidate ??= outputs[0];
        }

        long now = Stopwatch.GetTimestamp();
        if (candidate is null)
        {
            _pendingProcess = null;
            _pendingConfirmationCount = 0;
            _pausedByUser = false;
            if (_isActive && _isPlaying)
            {
                if (now < _outputLossGraceUntil)
                    return false;

                _positionSeconds = GetCurrentPositionSeconds(now);
                _positionTimestamp = now;
                _isPlaying = false;
                return true;
            }

            return false;
        }

        if (_isActive && IsSameApp(candidate))
        {
            _pendingProcess = null;
            _pendingConfirmationCount = 0;
            _activePid = candidate.Pid;
            _activeApplicationName = candidate.ApplicationName;
            _activeBundleIdentifier = candidate.BundleIdentifier;
            _outputLossGraceUntil = 0;
            if (_awaitingOutputStopUntil != 0)
            {
                if (now < _awaitingOutputStopUntil)
                    return false;

                _awaitingOutputStopUntil = 0;
            }

            if (_pausedByUser || _isPlaying)
                return false;

            _positionTimestamp = now;
            _isPlaying = true;
            _metadataDirty = true;
            return true;
        }

        if (_pendingProcess is not null && IsSameProcess(_pendingProcess, candidate))
            _pendingConfirmationCount++;
        else
        {
            _pendingProcess = candidate;
            _pendingConfirmationCount = 1;
        }

        if (_pendingConfirmationCount < InitialOutputConfirmationCount)
            return false;

        StartSession(candidate);
        return true;
    }

    private void StartSession(AudioProcess process)
    {
        _isActive = true;
        _isPlaying = true;
        _activePid = process.Pid;
        _activeApplicationName = process.ApplicationName;
        _activeBundleIdentifier = process.BundleIdentifier;
        _activeIdentity = process.IdentityKey;
        _title = string.Empty;
        _artist = string.Empty;
        _durationSeconds = 0;
        _positionSeconds = 0;
        _positionTimestamp = Stopwatch.GetTimestamp();
        _shuffleEnabled = false;
        _repeatEnabled = false;
        _pausedByUser = false;
        _awaitingOutputStopUntil = 0;
        _outputLossGraceUntil = 0;
        _pendingProcess = null;
        _pendingConfirmationCount = 0;
        _metadataDirty = true;
        ApplyObservedMetadata();
    }

    private void ClearActiveSession()
    {
        _isActive = false;
        _isPlaying = false;
        _activePid = 0;
        _activeApplicationName = string.Empty;
        _activeBundleIdentifier = string.Empty;
        _activeIdentity = string.Empty;
        _title = string.Empty;
        _artist = string.Empty;
        _durationSeconds = 0;
        _positionSeconds = 0;
        _pausedByUser = false;
        _awaitingOutputStopUntil = 0;
        _outputLossGraceUntil = 0;
        _pendingProcess = null;
        _pendingConfirmationCount = 0;
    }

    private void ResetPosition()
    {
        _positionSeconds = 0;
        _positionTimestamp = Stopwatch.GetTimestamp();
    }

    private double GetCurrentPositionSeconds(long? timestamp = null)
    {
        double position = _positionSeconds;
        if (_isPlaying)
        {
            long now = timestamp ?? Stopwatch.GetTimestamp();
            position += Math.Max(0, Stopwatch.GetElapsedTime(_positionTimestamp, now).TotalSeconds);
        }

        if (_durationSeconds > 0)
            position = Math.Min(position, _durationSeconds);

        return Math.Max(0, position);
    }

    private bool ApplyObservedMetadata()
    {
        if (!_observedMetadata.TryGetValue(_activeBundleIdentifier, out ObservedMetadata? metadata))
            return false;

        bool changed = false;
        if (!string.IsNullOrWhiteSpace(metadata.Title) && _title != metadata.Title)
        {
            _title = metadata.Title;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(metadata.Artist) && _artist != metadata.Artist)
        {
            _artist = metadata.Artist;
            changed = true;
        }

        if (metadata.DurationSeconds > 0
            && Math.Abs(_durationSeconds - metadata.DurationSeconds) > 0.01)
        {
            _durationSeconds = metadata.DurationSeconds;
            changed = true;
        }

        if (metadata.PositionSeconds >= 0
            && Math.Abs(_positionSeconds - metadata.PositionSeconds) > PositionChangeToleranceSeconds)
        {
            _positionSeconds = metadata.PositionSeconds;
            _positionTimestamp = Stopwatch.GetTimestamp();
            changed = true;
        }

        return changed;
    }

    private void PublishState()
    {
        ExternalMediaState next = _isActive
            ? new ExternalMediaState(
                true,
                _activeApplicationName,
                string.IsNullOrWhiteSpace(_activeBundleIdentifier) ? null : _activeBundleIdentifier,
                _title,
                string.IsNullOrWhiteSpace(_artist) ? null : _artist,
                TimeSpan.FromSeconds(GetCurrentPositionSeconds()),
                TimeSpan.FromSeconds(Math.Max(0, _durationSeconds)),
                _isPlaying,
                _mediaRemote is not null,
                _mediaRemote is not null,
                _shuffleEnabled,
                _repeatEnabled)
            : ExternalMediaState.Empty;

        if (next == _state)
            return;

        _state = next;
        _lastReportedPositionSeconds = next.Position.TotalSeconds;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private List<AudioProcess> ReadOutputProcesses()
    {
        List<AudioProcess> processes = new();
        try
        {
            AudioObjectPropertyAddress listAddress = new(
                ProcessObjectListSelector,
                PropertyScopeGlobal,
                ElementMain);
            if (AudioObjectGetPropertyDataSize(
                    SystemObjectId,
                    ref listAddress,
                    0,
                    IntPtr.Zero,
                    out uint size) != 0
                || size < sizeof(uint))
            {
                return processes;
            }

            int count = (int)(size / sizeof(uint));
            uint[] ids = new uint[count];
            int status = AudioObjectGetPropertyDataUInt32Array(
                SystemObjectId,
                ref listAddress,
                0,
                IntPtr.Zero,
                ref size,
                ids);
            if (status != 0)
                return processes;

            count = (int)(size / sizeof(uint));
            for (int index = 0; index < count; index++)
            {
                AudioProcess? process = ResolveOutputProcess(ids[index]);
                if (process is not null)
                    processes.Add(process);
            }
        }
        catch
        {
            // Detection is best-effort; ignore transient CoreAudio failures.
        }

        return processes;
    }

    private AudioProcess? ResolveOutputProcess(uint objectId)
    {
        if (!TryGetUInt32(objectId, ProcessPidSelector, out uint pid) || pid == 0)
            return null;

        if (pid == (uint)Environment.ProcessId)
            return null;

        if (!TryGetUInt32(objectId, ProcessIsRunningOutputSelector, out uint runningOutput)
            || runningOutput == 0)
        {
            return null;
        }

        string rawBundleId = TryGetBundleIdentifier(objectId) ?? string.Empty;
        NSRunningApplication? runningApplication = NSRunningApplication.GetRunningApplication((int)pid);
        if (string.IsNullOrWhiteSpace(rawBundleId) && runningApplication is not null)
            rawBundleId = runningApplication.BundleIdentifier ?? string.Empty;

        if (IsOwnApplication(rawBundleId))
            return null;

        string displayName = ResolveDisplayName(rawBundleId, runningApplication, (int)pid);
        string canonicalBundle = ResolveCanonicalBundleId(rawBundleId);
        if (IsIgnoredAppleProcess(rawBundleId, canonicalBundle))
            return null;

        string identity = string.IsNullOrWhiteSpace(canonicalBundle)
            ? $"pid:{pid}"
            : canonicalBundle;
        string bundle = string.IsNullOrWhiteSpace(canonicalBundle)
            ? rawBundleId
            : canonicalBundle;

        return new AudioProcess((int)pid, bundle, displayName, identity);
    }

    private bool IsOwnApplication(string bundleIdentifier)
    {
        if (string.IsNullOrWhiteSpace(bundleIdentifier))
            return false;

        return bundleIdentifier.StartsWith("com.soundbar", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsIgnoredAppleProcess(string rawBundleId, string canonicalBundleId)
    {
        if (string.IsNullOrWhiteSpace(rawBundleId)
            || !rawBundleId.StartsWith("com.apple.", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (AllowedAppleBundles.Contains(rawBundleId)
            || AllowedAppleBundles.Contains(canonicalBundleId))
        {
            return false;
        }

        return true;
    }

    private static string ResolveCanonicalBundleId(string bundleIdentifier)
    {
        if (string.IsNullOrWhiteSpace(bundleIdentifier))
            return string.Empty;

        if (bundleIdentifier.StartsWith("com.apple.Safari", StringComparison.OrdinalIgnoreCase)
            || bundleIdentifier.StartsWith("com.apple.WebKit.", StringComparison.OrdinalIgnoreCase))
        {
            return "com.apple.Safari";
        }

        if (bundleIdentifier.StartsWith("com.google.Chrome", StringComparison.OrdinalIgnoreCase))
            return "com.google.Chrome";

        if (bundleIdentifier.StartsWith("com.brave.Browser", StringComparison.OrdinalIgnoreCase))
            return "com.brave.Browser";

        if (bundleIdentifier.StartsWith("com.microsoft.edgemac", StringComparison.OrdinalIgnoreCase))
            return "com.microsoft.edgemac";

        if (bundleIdentifier.StartsWith("company.thebrowser.Browser", StringComparison.OrdinalIgnoreCase))
            return "company.thebrowser.Browser";

        if (bundleIdentifier.StartsWith("org.mozilla.firefox", StringComparison.OrdinalIgnoreCase))
            return "org.mozilla.firefox";

        if (bundleIdentifier.StartsWith("com.spotify.client", StringComparison.OrdinalIgnoreCase))
            return SpotifyBundleId;

        return bundleIdentifier;
    }

    private static string ResolveDisplayName(
        string bundleIdentifier,
        NSRunningApplication? runningApplication,
        int pid)
    {
        string canonical = ResolveCanonicalBundleId(bundleIdentifier);
        return canonical switch
        {
            "com.apple.Safari" => "Safari",
            "com.apple.Music" => "Music",
            "com.apple.QuickTimePlayerX" => "QuickTime Player",
            "com.apple.TV" => "TV",
            "com.apple.Podcasts" => "Podcasts",
            "com.apple.iBooksX" => "Books",
            "com.google.Chrome" => "Google Chrome",
            "com.brave.Browser" => "Brave",
            "com.microsoft.edgemac" => "Microsoft Edge",
            "company.thebrowser.Browser" => "Arc",
            "org.mozilla.firefox" => "Firefox",
            "com.spotify.client" => "Spotify",
            _ => ResolveFallbackDisplayName(runningApplication, bundleIdentifier, pid)
        };
    }

    private static string ResolveFallbackDisplayName(
        NSRunningApplication? runningApplication,
        string bundleIdentifier,
        int pid)
    {
        if (!string.IsNullOrWhiteSpace(runningApplication?.LocalizedName))
            return runningApplication.LocalizedName;

        if (!string.IsNullOrWhiteSpace(bundleIdentifier))
            return bundleIdentifier;

        try
        {
            using Process process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch
        {
            return "External audio";
        }
    }

    private bool IsSameApp(AudioProcess process)
    {
        if (!_isActive)
            return false;

        if (!string.IsNullOrWhiteSpace(_activeIdentity)
            && !string.IsNullOrWhiteSpace(process.IdentityKey))
        {
            return string.Equals(_activeIdentity, process.IdentityKey, StringComparison.OrdinalIgnoreCase);
        }

        return _activePid == process.Pid;
    }

    private static bool IsSameProcess(AudioProcess first, AudioProcess second) =>
        string.Equals(first.IdentityKey, second.IdentityKey, StringComparison.OrdinalIgnoreCase)
        && first.Pid == second.Pid;

    private static bool IsProcessRunning(int pid)
    {
        if (pid <= 0)
            return false;

        try
        {
            using Process process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private void OnDistributedNotification(NSNotification notification)
    {
        if (_disposed)
            return;

        if (NSThread.Current.IsMainThread)
            ProcessDistributedNotification(notification);
        else
            NSApplication.SharedApplication.BeginInvokeOnMainThread(
                () => ProcessDistributedNotification(notification));
    }

    private void ProcessDistributedNotification(NSNotification notification)
    {
        if (_disposed)
            return;

        string? bundleId = notification.Name switch
        {
            SpotifyNotification => SpotifyBundleId,
            MusicNotification => MusicBundleId,
            _ => null
        };
        if (bundleId is null)
            return;

        NSDictionary? userInfo = notification.UserInfo;
        if (userInfo is null)
            return;

        string title = GetStringValue(userInfo, "Track Name", "Name") ?? string.Empty;
        string artist = GetStringValue(userInfo, "Artist Name", "Artist") ?? string.Empty;
        double? rawDuration = GetNumberValue(userInfo, "Duration", "Total Time");
        double? rawPosition = GetNumberValue(userInfo, "Playback Position");
        bool durationInMilliseconds = rawDuration is > 10000;
        double durationSeconds = rawDuration is double duration
            ? duration / (durationInMilliseconds ? 1000 : 1)
            : 0;
        double positionSeconds = rawPosition is double position
            ? position / (durationInMilliseconds || (!rawDuration.HasValue && position > 10000) ? 1000 : 1)
            : -1;
        string? playerState = GetStringValue(userInfo, "Player State");

        _observedMetadata[bundleId] = new ObservedMetadata(
            title,
            artist,
            durationSeconds,
            positionSeconds);
        _metadataDirty = false;

        if (_isActive
            && string.Equals(_activeBundleIdentifier, bundleId, StringComparison.OrdinalIgnoreCase))
        {
            bool changed = ApplyObservedMetadata();
            if (!string.IsNullOrWhiteSpace(playerState))
            {
                bool notificationPlaying = playerState.Equals(
                    "Playing",
                    StringComparison.OrdinalIgnoreCase);
                if (_isPlaying != notificationPlaying)
                {
                    _isPlaying = notificationPlaying;
                    _positionTimestamp = Stopwatch.GetTimestamp();
                    if (notificationPlaying)
                    {
                        _pausedByUser = false;
                        _awaitingOutputStopUntil = 0;
                        _outputLossGraceUntil = 0;
                    }

                    changed = true;
                }
            }

            if (changed)
                PublishState();
        }
    }

    private static string? GetStringValue(NSDictionary dictionary, params string[] keys)
    {
        foreach (string key in keys)
        {
            NSObject? value = dictionary.ObjectForKey(new NSString(key));
            if (value is NSString text)
                return text.ToString();

            if (value is not null)
                return value.ToString();
        }

        return null;
    }

    private static double? GetNumberValue(NSDictionary dictionary, params string[] keys)
    {
        foreach (string key in keys)
        {
            NSObject? value = dictionary.ObjectForKey(new NSString(key));
            if (value is NSNumber number)
                return number.DoubleValue;

            if (value is NSString text
                && double.TryParse(
                    text.ToString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static bool TryGetUInt32(uint objectId, uint selector, out uint value)
    {
        value = 0;
        AudioObjectPropertyAddress address = new(selector, PropertyScopeGlobal, ElementMain);
        uint size = sizeof(uint);
        int status = AudioObjectGetPropertyDataUInt32(
            objectId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out value);
        return status == 0 && size == sizeof(uint);
    }

    private static string? TryGetBundleIdentifier(uint objectId)
    {
        AudioObjectPropertyAddress address = new(
            ProcessBundleIdSelector,
            PropertyScopeGlobal,
            ElementMain);
        uint size = (uint)IntPtr.Size;
        int status = AudioObjectGetPropertyDataPointer(
            objectId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out IntPtr bundleRef);
        if (status != 0 || bundleRef == IntPtr.Zero)
            return null;

        try
        {
            byte[] buffer = new byte[512];
            if (!CFStringGetCString(bundleRef, buffer, buffer.Length, Utf8Encoding))
                return null;

            int length = Array.IndexOf(buffer, (byte)0);
            if (length < 0)
                length = buffer.Length;

            return System.Text.Encoding.UTF8.GetString(buffer, 0, length);
        }
        finally
        {
            CFRelease(bundleRef);
        }
    }

    [DllImport(CoreAudioFramework)]
    private static extern int AudioObjectGetPropertyDataSize(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        out uint outDataSize);

    [DllImport(CoreAudioFramework, EntryPoint = "AudioObjectGetPropertyData")]
    private static extern int AudioObjectGetPropertyDataUInt32(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out uint outData);

    [DllImport(CoreAudioFramework, EntryPoint = "AudioObjectGetPropertyData")]
    private static extern int AudioObjectGetPropertyDataUInt32Array(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        [Out] uint[] outData);

    [DllImport(CoreAudioFramework, EntryPoint = "AudioObjectGetPropertyData")]
    private static extern int AudioObjectGetPropertyDataPointer(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out IntPtr outData);

    [DllImport(CoreFoundationFramework)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool CFStringGetCString(
        IntPtr theString,
        byte[] buffer,
        long bufferSize,
        uint encoding);

    [DllImport(CoreFoundationFramework)]
    private static extern void CFRelease(IntPtr cf);

    [StructLayout(LayoutKind.Sequential)]
    private struct AudioObjectPropertyAddress
    {
        public uint Selector;
        public uint Scope;
        public uint Element;

        public AudioObjectPropertyAddress(uint selector, uint scope, uint element)
        {
            Selector = selector;
            Scope = scope;
            Element = element;
        }
    }

    private sealed record AudioProcess(
        int Pid,
        string BundleIdentifier,
        string ApplicationName,
        string IdentityKey);

    private sealed record ObservedMetadata(
        string Title,
        string Artist,
        double DurationSeconds,
        double PositionSeconds);

    private sealed class NotificationObserver : NSObject
    {
        public const string HandleSelector = "handleSoundBarNotification:";

        private readonly Action<NSNotification> _handler;

        public NotificationObserver(Action<NSNotification> handler)
        {
            _handler = handler;
        }

        [Export(HandleSelector)]
        public void HandleNotification(NSNotification notification)
        {
            _handler(notification);
        }
    }
}
