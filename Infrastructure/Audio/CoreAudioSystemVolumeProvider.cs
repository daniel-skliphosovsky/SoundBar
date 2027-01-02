using System.Diagnostics;
using System.Runtime.InteropServices;
using SoundBar.Application.Abstractions;

namespace SoundBar.Infrastructure.Audio;

internal sealed class CoreAudioSystemVolumeProvider : ISystemVolumeProvider
{
    private const string CoreAudioFramework = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string AudioObjectGetPropertyDataEntryPoint = "AudioObjectGetPropertyData";
    private const string AudioObjectSetPropertyDataEntryPoint = "AudioObjectSetPropertyData";
    private const uint SystemObjectId = 1;
    private const uint PropertyScopeGlobal = 0x676C6F62;
    private const uint PropertyScopeOutput = 0x6F757470;
    private const uint ElementMain = 0;
    private const uint DefaultOutputDeviceSelector = 0x644F7574;
    private const uint VirtualMainVolumeSelector = 0x766D7663;
    private const uint VolumeScalarSelector = 0x766F6C6D;
    private const uint MuteSelector = 0x6D757465;
    private const uint MaximumChannelElement = 8;

    private static readonly long RefreshInterval = Stopwatch.Frequency / 10;

    private long _lastRefreshTimestamp;
    private float _cachedVolume = 1f;

    public float Volume
    {
        get
        {
            long now = Stopwatch.GetTimestamp();
            if (_lastRefreshTimestamp != 0 && now - _lastRefreshTimestamp < RefreshInterval)
                return _cachedVolume;

            _lastRefreshTimestamp = now;
            _cachedVolume = ReadVolume();
            return _cachedVolume;
        }
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            _cachedVolume = clamped;
            _lastRefreshTimestamp = Stopwatch.GetTimestamp();

            if (!TryGetDefaultOutputDevice(out uint deviceId))
                return;

            bool applied = TrySetFloat(
                deviceId,
                VirtualMainVolumeSelector,
                PropertyScopeGlobal,
                ElementMain,
                clamped);

            if (!applied)
            {
                applied = TrySetFloat(
                    deviceId,
                    VolumeScalarSelector,
                    PropertyScopeOutput,
                    ElementMain,
                    clamped);
            }

            if (!applied)
            {
                for (uint element = 1; element <= MaximumChannelElement; element++)
                {
                    if (TrySetFloat(
                        deviceId,
                        VolumeScalarSelector,
                        PropertyScopeOutput,
                        element,
                        clamped))
                    {
                        applied = true;
                    }
                }
            }

            if (applied && clamped > 0f)
                TryUnmute(deviceId);
        }
    }

    private static float ReadVolume()
    {
        if (!TryGetDefaultOutputDevice(out uint deviceId))
            return 1f;

        if (TryGetFloat(deviceId, VirtualMainVolumeSelector, PropertyScopeGlobal, ElementMain, out float virtualVolume))
            return ApplyMute(deviceId, virtualVolume);

        if (TryGetFloat(deviceId, VolumeScalarSelector, PropertyScopeOutput, ElementMain, out float mainVolume))
            return ApplyMute(deviceId, mainVolume);

        float sum = 0;
        int count = 0;
        for (uint element = 1; element <= MaximumChannelElement; element++)
        {
            if (!TryGetFloat(deviceId, VolumeScalarSelector, PropertyScopeOutput, element, out float channelVolume))
                continue;

            sum += channelVolume;
            count++;
        }

        return count > 0 ? ApplyMute(deviceId, sum / count) : 1f;
    }

    private static float ApplyMute(uint deviceId, float volume) =>
        IsMuted(deviceId) ? 0f : Math.Clamp(volume, 0f, 1f);

    private static bool IsMuted(uint deviceId)
    {
        if (TryGetUInt32(deviceId, MuteSelector, PropertyScopeOutput, ElementMain, out uint mainMute))
            return mainMute != 0;

        for (uint element = 1; element <= MaximumChannelElement; element++)
        {
            if (TryGetUInt32(deviceId, MuteSelector, PropertyScopeOutput, element, out uint channelMute)
                && channelMute != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetDefaultOutputDevice(out uint deviceId)
    {
        deviceId = 0;
        AudioObjectPropertyAddress address = new(
            DefaultOutputDeviceSelector,
            PropertyScopeGlobal,
            ElementMain);
        uint size = sizeof(uint);
        int status = AudioObjectGetPropertyDataUInt32(
            SystemObjectId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out deviceId);

        return status == 0 && size == sizeof(uint) && deviceId != 0;
    }

    private static bool TryGetFloat(
        uint deviceId,
        uint selector,
        uint scope,
        uint element,
        out float value)
    {
        value = 0;
        AudioObjectPropertyAddress address = new(selector, scope, element);
        if (AudioObjectHasProperty(deviceId, ref address) == 0)
            return false;

        uint size = sizeof(float);
        int status = AudioObjectGetPropertyDataFloat(
            deviceId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out value);

        return status == 0 && size == sizeof(float);
    }

    private static bool TryGetUInt32(
        uint deviceId,
        uint selector,
        uint scope,
        uint element,
        out uint value)
    {
        value = 0;
        AudioObjectPropertyAddress address = new(selector, scope, element);
        if (AudioObjectHasProperty(deviceId, ref address) == 0)
            return false;

        uint size = sizeof(uint);
        int status = AudioObjectGetPropertyDataUInt32(
            deviceId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out value);

        return status == 0 && size == sizeof(uint);
    }

    private static bool TrySetFloat(
        uint deviceId,
        uint selector,
        uint scope,
        uint element,
        float value)
    {
        AudioObjectPropertyAddress address = new(selector, scope, element);
        if (AudioObjectHasProperty(deviceId, ref address) == 0)
            return false;

        uint settableSize = sizeof(byte);
        int settableStatus = AudioObjectIsPropertySettable(
            deviceId,
            ref address,
            out byte settable,
            ref settableSize);
        if (settableStatus != 0 || settableSize != sizeof(byte) || settable == 0)
            return false;

        uint size = sizeof(float);
        int status = AudioObjectSetPropertyData(
            deviceId,
            ref address,
            0,
            IntPtr.Zero,
            size,
            ref value);
        return status == 0;
    }

    private static void TryUnmute(uint deviceId)
    {
        const uint unmuted = 0;
        if (TrySetUInt32(deviceId, MuteSelector, PropertyScopeOutput, ElementMain, unmuted))
            return;

        for (uint element = 1; element <= MaximumChannelElement; element++)
            TrySetUInt32(deviceId, MuteSelector, PropertyScopeOutput, element, unmuted);
    }

    private static bool TrySetUInt32(
        uint deviceId,
        uint selector,
        uint scope,
        uint element,
        uint value)
    {
        AudioObjectPropertyAddress address = new(selector, scope, element);
        if (AudioObjectHasProperty(deviceId, ref address) == 0)
            return false;

        uint settableSize = sizeof(byte);
        int settableStatus = AudioObjectIsPropertySettable(
            deviceId,
            ref address,
            out byte settable,
            ref settableSize);
        if (settableStatus != 0 || settableSize != sizeof(byte) || settable == 0)
            return false;

        uint size = sizeof(uint);
        int status = AudioObjectSetPropertyData(
            deviceId,
            ref address,
            0,
            IntPtr.Zero,
            size,
            ref value);
        return status == 0;
    }

    [DllImport(CoreAudioFramework)]
    private static extern byte AudioObjectHasProperty(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioObjectIsPropertySettable(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        out byte outIsSettable,
        ref uint ioPropertyDataSize);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectSetPropertyDataEntryPoint)]
    private static extern int AudioObjectSetPropertyData(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        uint inDataSize,
        ref float inData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectSetPropertyDataEntryPoint)]
    private static extern int AudioObjectSetPropertyData(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        uint inDataSize,
        ref uint inData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataFloat(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out float outData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataUInt32(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out uint outData);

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
}
