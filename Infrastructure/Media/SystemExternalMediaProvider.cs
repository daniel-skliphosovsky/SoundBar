using System.Diagnostics;
using System.Runtime.InteropServices;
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
    private static readonly long SystemLookupIntervalTicks = Stopwatch.Frequency / 2;
    private static readonly long PauseOutputGraceTicks = Stopwatch.Frequency * 3 / 2;
    private const double PositionReportIntervalSeconds = 0.2;
    private const double PositionChangeToleranceSeconds = 0.02;
    private const double SkipIntervalSeconds = 10;
    private const int InitialOutputConfirmationCount = 2;
    private const string MusicBundleId = "com.apple.Music";
    private const string SafariBundleId = "com.apple.Safari";
    private const string QuickTimeBundleId = "com.apple.QuickTimePlayerX";
    private const string TvBundleId = "com.apple.TV";
    private const string PodcastsBundleId = "com.apple.Podcasts";
    private const string BooksBundleId = "com.apple.iBooksX";
    private const string WebKitContentBundleId = "com.apple.WebKit.WebContent";
    private const string WebKitBundlePrefix = "com.apple.WebKit.";
    private const string AppleBundlePrefix = "com.apple.";
    private const string ChromeBundleId = "com.google.Chrome";
    private const string BraveBundleId = "com.brave.Browser";
    private const string EdgeBundleId = "com.microsoft.edgemac";
    private const string ArcBundleId = "company.thebrowser.Browser";
    private const string FirefoxBundleId = "org.mozilla.firefox";
    private const string SpotifyBundleId = "com.spotify.client";
    private const string OwnBundlePrefix = "com.soundbar";
    private const string PidIdentityPrefix = "pid:";
    private const string SafariDisplayName = "Safari";
    private const string MusicDisplayName = "Music";
    private const string QuickTimeDisplayName = "QuickTime Player";
    private const string TvDisplayName = "TV";
    private const string PodcastsDisplayName = "Podcasts";
    private const string BooksDisplayName = "Books";
    private const string ChromeDisplayName = "Google Chrome";
    private const string BraveDisplayName = "Brave";
    private const string EdgeDisplayName = "Microsoft Edge";
    private const string ArcDisplayName = "Arc";
    private const string FirefoxDisplayName = "Firefox";
    private const string SpotifyDisplayName = "Spotify";
    private const string FallbackDisplayName = "External audio";
    private const string AudioObjectGetPropertyDataEntryPoint = "AudioObjectGetPropertyData";

    private static readonly HashSet<string> AllowedAppleBundles = new(StringComparer.OrdinalIgnoreCase)
    {
        MusicBundleId,
        SafariBundleId,
        QuickTimeBundleId,
        TvBundleId,
        PodcastsBundleId,
        BooksBundleId,
        WebKitContentBundleId
    };

    private readonly MediaRemoteClient? _mediaRemote;
    private readonly SystemNowPlayingReader _nowPlayingReader = new();

    private ExternalMediaState _state = ExternalMediaState.Empty;
    private long _lastDetectionTimestamp;
    private long _lastSystemLookupTimestamp;
    private bool _systemLookupInFlight;
    private string _systemMediaIdentity = string.Empty;
    private byte[]? _artwork;
    private long _sessionGeneration;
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
    private bool _localPlaybackActive;
    private bool _pausedByUser;
    private bool _shuffleEnabled;
    private bool _repeatEnabled;
    private AudioProcess? _pendingProcess;
    private int _pendingConfirmationCount;
    private bool _disposed;

    public SystemExternalMediaProvider()
    {
        _mediaRemote = MediaRemoteClient.TryCreate();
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
            if (!_localPlaybackActive)
                changed = DetectOutputProcess() || changed;
        }

        if (_isActive && !IsProcessRunning(_activePid))
        {
            ClearActiveSession();
            changed = true;
        }

        MaybeRefreshSystemMetadata();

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

    public void SetLocalPlaybackActive(bool active)
    {
        if (_disposed || _localPlaybackActive == active)
            return;

        _localPlaybackActive = active;
        if (active)
        {
            _pendingProcess = null;
            _pendingConfirmationCount = 0;
            if (_isActive)
            {
                _mediaRemote?.SendCommand(MediaRemoteClient.StopCommand);
                ClearActiveSession();
                PublishState();
            }
            else
            {
                _pausedByUser = false;
                _awaitingOutputStopUntil = 0;
                _outputLossGraceUntil = 0;
            }
        }
        else
        {
            _lastDetectionTimestamp = 0;
        }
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
        _positionSeconds = GetCurrentPositionSeconds() + SkipIntervalSeconds;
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
        _positionSeconds = Math.Max(0, GetCurrentPositionSeconds() - SkipIntervalSeconds);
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
        _state = ExternalMediaState.Empty;
    }

    private bool DetectOutputProcess()
    {
        if (_localPlaybackActive)
            return false;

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
            _lastSystemLookupTimestamp = 0;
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
        _sessionGeneration++;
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
        _artwork = null;
        _systemMediaIdentity = string.Empty;
        _lastSystemLookupTimestamp = 0;
        _shuffleEnabled = false;
        _repeatEnabled = false;
        _pausedByUser = false;
        _awaitingOutputStopUntil = 0;
        _outputLossGraceUntil = 0;
        _pendingProcess = null;
        _pendingConfirmationCount = 0;
    }

    private void ClearActiveSession()
    {
        _sessionGeneration++;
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
        _artwork = null;
        _systemMediaIdentity = string.Empty;
        _lastSystemLookupTimestamp = 0;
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

    private void MaybeRefreshSystemMetadata()
    {
        if (!_isActive
            || _systemLookupInFlight
            || _localPlaybackActive
            || !_nowPlayingReader.IsAvailable)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        if (_lastSystemLookupTimestamp != 0
            && now - _lastSystemLookupTimestamp < SystemLookupIntervalTicks)
        {
            return;
        }

        _lastSystemLookupTimestamp = now;
        _systemLookupInFlight = true;
        long generation = _sessionGeneration;
        _ = LookupSystemMetadataAsync(generation);
    }

    private async Task LookupSystemMetadataAsync(long generation)
    {
        SystemNowPlayingInfo? info = await _nowPlayingReader
            .ReadAsync()
            .ConfigureAwait(false);
        NSApplication.SharedApplication.BeginInvokeOnMainThread(
            () => OnSystemMetadataLookupCompleted(generation, info));
    }

    private void OnSystemMetadataLookupCompleted(
        long generation,
        SystemNowPlayingInfo? info)
    {
        _systemLookupInFlight = false;
        if (_disposed)
            return;

        if (generation != _sessionGeneration)
        {
            _lastSystemLookupTimestamp = 0;
            return;
        }

        _lastSystemLookupTimestamp = Stopwatch.GetTimestamp();
        if (info is null || !_isActive || _localPlaybackActive)
            return;

        if (ApplySystemMetadata(info, Stopwatch.GetTimestamp()))
            PublishState();
    }

    private bool MatchesActiveSession(SystemNowPlayingInfo info)
    {
        if (info.ProcessIdentifier > 0 && info.ProcessIdentifier == _activePid)
            return true;

        string reportedBundle = !string.IsNullOrWhiteSpace(info.ParentBundleIdentifier)
            ? info.ParentBundleIdentifier
            : info.BundleIdentifier ?? string.Empty;
        string canonical = ResolveCanonicalBundleId(reportedBundle);
        if (string.IsNullOrWhiteSpace(canonical))
            return true;

        return string.Equals(
            canonical,
            _activeBundleIdentifier,
            StringComparison.OrdinalIgnoreCase);
    }

    private bool ApplySystemMetadata(SystemNowPlayingInfo info, long now)
    {
        if (!MatchesActiveSession(info))
            return false;

        bool changed = false;
        bool newMedia = !string.Equals(
            info.Identity,
            _systemMediaIdentity,
            StringComparison.Ordinal);
        if (newMedia)
        {
            _systemMediaIdentity = info.Identity;
            _title = info.Title;
            _artist = info.Artist ?? string.Empty;
            _durationSeconds = info.DurationSeconds;
            _artwork = info.Artwork;
            _positionSeconds = info.ElapsedTimeSeconds;
            _positionTimestamp = now;
            changed = true;
        }
        else
        {
            if (_title != info.Title)
            {
                _title = info.Title;
                changed = true;
            }

            string artist = info.Artist ?? string.Empty;
            if (_artist != artist)
            {
                _artist = artist;
                changed = true;
            }

            if (info.DurationSeconds > 0
                && Math.Abs(_durationSeconds - info.DurationSeconds) > 0.01)
            {
                _durationSeconds = info.DurationSeconds;
                changed = true;
            }

            if (info.Artwork is not null && !ReferenceEquals(_artwork, info.Artwork))
            {
                _artwork = info.Artwork;
                changed = true;
            }

            double position = GetCurrentPositionSeconds(now);
            if (Math.Abs(position - info.ElapsedTimeSeconds) > PositionChangeToleranceSeconds)
            {
                _positionSeconds = info.ElapsedTimeSeconds;
                _positionTimestamp = now;
                changed = true;
            }
        }

        if (_isPlaying != info.Playing)
        {
            _isPlaying = info.Playing;
            _positionSeconds = info.ElapsedTimeSeconds;
            _positionTimestamp = now;
            if (info.Playing)
            {
                _pausedByUser = false;
                _awaitingOutputStopUntil = 0;
                _outputLossGraceUntil = 0;
            }
            else
            {
                _pausedByUser = true;
                _awaitingOutputStopUntil = now + PauseOutputGraceTicks;
            }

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
            {
                Artwork = _artwork
            }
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
            ? $"{PidIdentityPrefix}{pid}"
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

        return bundleIdentifier.StartsWith(OwnBundlePrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsIgnoredAppleProcess(string rawBundleId, string canonicalBundleId)
    {
        if (string.IsNullOrWhiteSpace(rawBundleId)
            || !rawBundleId.StartsWith(AppleBundlePrefix, StringComparison.OrdinalIgnoreCase))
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

        if (bundleIdentifier.StartsWith(SafariBundleId, StringComparison.OrdinalIgnoreCase)
            || bundleIdentifier.StartsWith(WebKitBundlePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return SafariBundleId;
        }

        if (bundleIdentifier.StartsWith(ChromeBundleId, StringComparison.OrdinalIgnoreCase))
            return ChromeBundleId;

        if (bundleIdentifier.StartsWith(BraveBundleId, StringComparison.OrdinalIgnoreCase))
            return BraveBundleId;

        if (bundleIdentifier.StartsWith(EdgeBundleId, StringComparison.OrdinalIgnoreCase))
            return EdgeBundleId;

        if (bundleIdentifier.StartsWith(ArcBundleId, StringComparison.OrdinalIgnoreCase))
            return ArcBundleId;

        if (bundleIdentifier.StartsWith(FirefoxBundleId, StringComparison.OrdinalIgnoreCase))
            return FirefoxBundleId;

        if (bundleIdentifier.StartsWith(SpotifyBundleId, StringComparison.OrdinalIgnoreCase))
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
            SafariBundleId => SafariDisplayName,
            MusicBundleId => MusicDisplayName,
            QuickTimeBundleId => QuickTimeDisplayName,
            TvBundleId => TvDisplayName,
            PodcastsBundleId => PodcastsDisplayName,
            BooksBundleId => BooksDisplayName,
            ChromeBundleId => ChromeDisplayName,
            BraveBundleId => BraveDisplayName,
            EdgeBundleId => EdgeDisplayName,
            ArcBundleId => ArcDisplayName,
            FirefoxBundleId => FirefoxDisplayName,
            SpotifyBundleId => SpotifyDisplayName,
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
            return FallbackDisplayName;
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

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataUInt32(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out uint outData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataUInt32Array(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        [Out] uint[] outData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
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
}
