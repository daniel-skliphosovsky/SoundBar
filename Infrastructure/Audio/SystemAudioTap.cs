using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SoundBar.Infrastructure.Audio;

internal sealed unsafe class SystemAudioTap : IDisposable
{
    private const string CoreAudioFramework = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string CoreFoundationFramework = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";
    private const uint SystemObjectId = 1;
    private const uint ScopeGlobal = 0x676C6F62;
    private const uint ElementMain = 0;
    private const uint DefaultSystemOutputSelector = 0x734F7574;
    private const uint DeviceUidSelector = 0x75696420;
    private const uint TapFormatSelector = 0x74666D74;
    private const uint Utf8Encoding = 0x08000100;
    private const int RingCapacityFrames = 1 << 14;
    private const int RingMask = RingCapacityFrames - 1;
    private const int RingChannels = 2;
    private const uint FormatFlagIsFloat = 1;
    private const uint FormatFlagIsBigEndian = 2;
    private const uint FormatFlagIsNonInterleaved = 32;
    private const string TapName = "SoundBar System Audio Tap";
    private const string CatTapDescriptionClass = "CATapDescription";
    private const string NsArrayClass = "NSArray";
    private const string NsUuidClass = "NSUUID";
    private const string NsMutableDictionaryClass = "NSMutableDictionary";
    private const string NsMutableArrayClass = "NSMutableArray";
    private const string NsNumberClass = "NSNumber";
    private const string AllocSelector = "alloc";
    private const string InitSelector = "init";
    private const string ReleaseSelector = "release";
    private const string InitGlobalTapSelector = "initStereoGlobalTapButExcludeProcesses:";
    private const string InitWithUuidStringSelector = "initWithUUIDString:";
    private const string SetUuidSelector = "setUUID:";
    private const string SetPrivateSelector = "setPrivate:";
    private const string SetNameSelector = "setName:";
    private const string SetObjectForKeySelector = "setObject:forKey:";
    private const string AddObjectSelector = "addObject:";
    private const string InitWithBoolSelector = "initWithBool:";
    private const string DescriptionNameKey = "name";
    private const string DescriptionUidKey = "uid";
    private const string DescriptionMasterKey = "master";
    private const string DescriptionPrivateKey = "private";
    private const string DescriptionStackedKey = "stacked";
    private const string DescriptionTapAutoStartKey = "tapautostart";
    private const string DescriptionSubDevicesKey = "subdevices";
    private const string DescriptionTapsKey = "taps";
    private const string DescriptionDriftKey = "drift";
    private const string ObjCMsgSendEntryPoint = "objc_msgSend";
    private const string AudioObjectGetPropertyDataEntryPoint = "AudioObjectGetPropertyData";
    private const string GuidFormatN = "N";

    private static readonly IntPtr SelAlloc = sel_registerName(AllocSelector);
    private static readonly IntPtr SelInit = sel_registerName(InitSelector);
    private static readonly IntPtr SelRelease = sel_registerName(ReleaseSelector);
    private static readonly IntPtr SelInitGlobalTap = sel_registerName(InitGlobalTapSelector);
    private static readonly IntPtr SelInitWithUuidString = sel_registerName(InitWithUuidStringSelector);
    private static readonly IntPtr SelSetUuid = sel_registerName(SetUuidSelector);
    private static readonly IntPtr SelSetPrivate = sel_registerName(SetPrivateSelector);
    private static readonly IntPtr SelSetName = sel_registerName(SetNameSelector);
    private static readonly IntPtr SelSetObjectForKey = sel_registerName(SetObjectForKeySelector);
    private static readonly IntPtr SelAddObject = sel_registerName(AddObjectSelector);
    private static readonly IntPtr SelInitWithBool = sel_registerName(InitWithBoolSelector);

    private readonly object _controlSync = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly float* _ring;

    private long _writeFrame;
    private double _sampleRate = 48000;
    private int _sourceChannels = 2;
    private int _bytesPerSample = 4;
    private bool _isBigEndian;
    private bool _isNonInterleaved;
    private volatile bool _isRunning;
    private bool _desiredActive;
    private bool _disposed;
    private uint _tapId;
    private uint _aggregateDeviceId;
    private IntPtr _ioProcId;
    private GCHandle _clientHandle;

    public SystemAudioTap()
    {
        _ring = (float*)NativeMemory.AllocZeroed(
            (nuint)(RingCapacityFrames * RingChannels * sizeof(float)));
    }

    public bool IsRunning => _isRunning;

    public double SampleRate => _sampleRate;

    public void SetActive(bool active)
    {
        lock (_controlSync)
        {
            if (_disposed || _desiredActive == active)
                return;

            _desiredActive = active;
        }

        _ = Task.Run(ApplyDesiredState);
    }

    public int ReadLatest(float[] left, float[] right, int windowFrames, out long endFrame)
    {
        long write = Volatile.Read(ref _writeFrame);
        endFrame = write;
        int frames = (int)Math.Min(Math.Min(windowFrames, write), RingCapacityFrames);
        int offset = windowFrames - frames;
        if (offset > 0)
        {
            Array.Clear(left, 0, offset);
            Array.Clear(right, 0, offset);
        }

        for (int index = 0; index < frames; index++)
        {
            long position = write - frames + index;
            int ringIndex = (int)(position & RingMask);
            left[offset + index] = _ring[ringIndex * RingChannels];
            right[offset + index] = _ring[ringIndex * RingChannels + 1];
        }

        return frames;
    }

    public void Dispose()
    {
        lock (_controlSync)
        {
            if (_disposed)
                return;

            _disposed = true;
            _desiredActive = false;
        }

        _ = Task.Run(() =>
        {
            _operationGate.Wait();
            try
            {
                StopCore();
            }
            finally
            {
                _operationGate.Release();
                NativeMemory.Free(_ring);
            }
        });
    }

    private void ApplyDesiredState()
    {
        _operationGate.Wait();
        try
        {
            bool active;
            lock (_controlSync)
                active = _desiredActive;

            if (active)
            {
                if (!_isRunning)
                    StartCore();
            }
            else if (_isRunning)
            {
                StopCore();
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private void StartCore()
    {
        IntPtr description = IntPtr.Zero;
        IntPtr uuid = IntPtr.Zero;
        IntPtr uuidString = IntPtr.Zero;
        IntPtr emptyArray = IntPtr.Zero;
        IntPtr name = IntPtr.Zero;
        IntPtr outputUid = IntPtr.Zero;
        IntPtr tapUidString = IntPtr.Zero;
        IntPtr aggregateDescription = IntPtr.Zero;
        bool descriptionAllocated = false;
        bool uuidAllocated = false;
        bool emptyArrayAllocated = false;

        try
        {
            if (!TryReadDefaultOutputDevice(out uint outputDeviceId))
                return;
            if (!TryReadDeviceUid(outputDeviceId, out outputUid))
                return;

            IntPtr catClass = objc_getClass(CatTapDescriptionClass);
            IntPtr arrayClass = objc_getClass(NsArrayClass);
            IntPtr uuidClass = objc_getClass(NsUuidClass);
            if (catClass == IntPtr.Zero || arrayClass == IntPtr.Zero || uuidClass == IntPtr.Zero)
                return;

            emptyArray = MsgSend0(arrayClass, SelAlloc);
            emptyArrayAllocated = emptyArray != IntPtr.Zero;
            emptyArray = MsgSend0(emptyArray, SelInit);
            description = MsgSend0(catClass, SelAlloc);
            descriptionAllocated = description != IntPtr.Zero;
            description = MsgSend1Ptr(description, SelInitGlobalTap, emptyArray);
            if (description == IntPtr.Zero)
                return;

            string tapUid = Guid.NewGuid().ToString().ToUpperInvariant();
            uuidString = CreateCFString(tapUid);
            uuid = MsgSend0(uuidClass, SelAlloc);
            uuidAllocated = uuid != IntPtr.Zero;
            uuid = MsgSend1Ptr(uuid, SelInitWithUuidString, uuidString);
            if (uuid == IntPtr.Zero)
                return;

            MsgSendVoid1Ptr(description, SelSetUuid, uuid);
            MsgSendVoidByte(description, SelSetPrivate, 1);
            name = CreateCFString(TapName);
            MsgSendVoid1Ptr(description, SelSetName, name);

            int status = AudioHardwareCreateProcessTap(description, out _tapId);
            if (status != 0 || _tapId == 0)
                return;

            if (!TryReadTapFormat(_tapId, out AudioStreamBasicDescription format))
                return;
            if (format.SampleRate <= 0
                || format.ChannelsPerFrame == 0
                || format.BytesPerFrame == 0
                || (format.FormatFlags & FormatFlagIsFloat) == 0
                || format.BitsPerChannel != 32)
            {
                return;
            }

            _sampleRate = format.SampleRate;
            _sourceChannels = (int)format.ChannelsPerFrame;
            _bytesPerSample = (int)(format.BitsPerChannel / 8);
            _isBigEndian = (format.FormatFlags & FormatFlagIsBigEndian) != 0;
            _isNonInterleaved = (format.FormatFlags & FormatFlagIsNonInterleaved) != 0;
            Interlocked.Exchange(ref _writeFrame, 0);

            aggregateDescription = BuildAggregateDescription(
                outputUid,
                tapUid,
                out tapUidString);
            if (aggregateDescription == IntPtr.Zero)
                return;

            status = AudioHardwareCreateAggregateDevice(aggregateDescription, out _aggregateDeviceId);
            if (status != 0 || _aggregateDeviceId == 0)
            {
                _aggregateDeviceId = 0;
                return;
            }

            ReleaseObj(aggregateDescription);
            aggregateDescription = IntPtr.Zero;

            _clientHandle = GCHandle.Alloc(this, GCHandleType.Normal);
            IntPtr ioProc = (IntPtr)(delegate* unmanaged[Cdecl]<
                uint, IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, int>)&IOProcCallback;
            status = AudioDeviceCreateIOProcID(
                _aggregateDeviceId,
                ioProc,
                GCHandle.ToIntPtr(_clientHandle),
                out _ioProcId);
            if (status != 0 || _ioProcId == IntPtr.Zero)
            {
                _ioProcId = IntPtr.Zero;
                return;
            }

            status = AudioDeviceStart(_aggregateDeviceId, _ioProcId);
            if (status != 0)
                return;

            _isRunning = true;
        }
        finally
        {
            if (outputUid != IntPtr.Zero)
                CFRelease(outputUid);
            if (tapUidString != IntPtr.Zero)
                CFRelease(tapUidString);
            if (aggregateDescription != IntPtr.Zero)
                ReleaseObj(aggregateDescription);
            if (name != IntPtr.Zero)
                CFRelease(name);
            if (uuidString != IntPtr.Zero)
                CFRelease(uuidString);
            if (uuidAllocated && uuid != IntPtr.Zero)
                ReleaseObj(uuid);
            if (emptyArrayAllocated && emptyArray != IntPtr.Zero)
                ReleaseObj(emptyArray);
            if (descriptionAllocated && description != IntPtr.Zero)
                ReleaseObj(description);
            if (!_isRunning)
                StopCore();
        }
    }

    private void StopCore()
    {
        _isRunning = false;
        if (_aggregateDeviceId != 0)
        {
            if (_ioProcId != IntPtr.Zero)
            {
                AudioDeviceStop(_aggregateDeviceId, _ioProcId);
                AudioDeviceDestroyIOProcID(_aggregateDeviceId, _ioProcId);
                _ioProcId = IntPtr.Zero;
            }

            AudioHardwareDestroyAggregateDevice(_aggregateDeviceId);
            _aggregateDeviceId = 0;
        }

        if (_tapId != 0)
        {
            AudioHardwareDestroyProcessTap(_tapId);
            _tapId = 0;
        }

        if (_clientHandle.IsAllocated)
            _clientHandle.Free();
        Interlocked.Exchange(ref _writeFrame, 0);
    }

    private static IntPtr BuildAggregateDescription(
        IntPtr outputUid,
        string tapUid,
        out IntPtr tapUidString)
    {
        tapUidString = CreateCFString(tapUid);
        if (tapUidString == IntPtr.Zero)
            return IntPtr.Zero;

        IntPtr description = CreateMutableDictionary();
        if (description == IntPtr.Zero)
            return IntPtr.Zero;

        IntPtr value = CreateCFString(TapName);
        SetObject(description, DescriptionNameKey, value);
        CFRelease(value);
        value = CreateCFString(Guid.NewGuid().ToString(GuidFormatN));
        SetObject(description, DescriptionUidKey, value);
        CFRelease(value);
        SetObject(description, DescriptionMasterKey, outputUid);

        IntPtr flag = CreateBoolNumber(true);
        SetObject(description, DescriptionPrivateKey, flag);
        ReleaseObj(flag);

        flag = CreateBoolNumber(false);
        SetObject(description, DescriptionStackedKey, flag);
        ReleaseObj(flag);

        flag = CreateBoolNumber(true);
        SetObject(description, DescriptionTapAutoStartKey, flag);
        ReleaseObj(flag);

        IntPtr subDevice = CreateMutableDictionary();
        SetObject(subDevice, DescriptionUidKey, outputUid);
        IntPtr subDeviceList = CreateMutableArray();
        MsgSendVoid1Ptr(subDeviceList, SelAddObject, subDevice);
        ReleaseObj(subDevice);
        SetObject(description, DescriptionSubDevicesKey, subDeviceList);
        ReleaseObj(subDeviceList);

        IntPtr tapItem = CreateMutableDictionary();
        SetObject(tapItem, DescriptionUidKey, tapUidString);
        flag = CreateBoolNumber(true);
        SetObject(tapItem, DescriptionDriftKey, flag);
        ReleaseObj(flag);
        IntPtr tapList = CreateMutableArray();
        MsgSendVoid1Ptr(tapList, SelAddObject, tapItem);
        ReleaseObj(tapItem);
        SetObject(description, DescriptionTapsKey, tapList);
        ReleaseObj(tapList);
        return description;
    }

    private static IntPtr CreateMutableDictionary()
    {
        IntPtr dictionaryClass = objc_getClass(NsMutableDictionaryClass);
        if (dictionaryClass == IntPtr.Zero)
            return IntPtr.Zero;

        return MsgSend0(MsgSend0(dictionaryClass, SelAlloc), SelInit);
    }

    private static IntPtr CreateMutableArray()
    {
        IntPtr arrayClass = objc_getClass(NsMutableArrayClass);
        if (arrayClass == IntPtr.Zero)
            return IntPtr.Zero;

        return MsgSend0(MsgSend0(arrayClass, SelAlloc), SelInit);
    }

    private static void SetObject(IntPtr dictionary, string key, IntPtr value)
    {
        if (value == IntPtr.Zero)
            return;

        IntPtr keyRef = CreateCFString(key);
        MsgSendVoid2Ptr(dictionary, SelSetObjectForKey, value, keyRef);
        CFRelease(keyRef);
    }

    private static IntPtr CreateBoolNumber(bool value)
    {
        IntPtr numberClass = objc_getClass(NsNumberClass);
        IntPtr number = MsgSend0(numberClass, SelAlloc);
        return MsgSendPtrByte(number, SelInitWithBool, (byte)(value ? 1 : 0));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int IOProcCallback(
        uint inDevice,
        IntPtr inNow,
        IntPtr inInputData,
        IntPtr inInputTime,
        IntPtr outOutputData,
        IntPtr inOutputTime,
        IntPtr inClientData)
    {
        if (inInputData != IntPtr.Zero && inClientData != IntPtr.Zero)
        {
            if (GCHandle.FromIntPtr(inClientData).Target is SystemAudioTap tap)
                tap.HandleInput(inInputData);
        }

        return 0;
    }

    private void HandleInput(IntPtr inputData)
    {
        int bufferCount = Marshal.ReadInt32(inputData);
        if (bufferCount <= 0)
            return;

        IntPtr buffers = inputData + 8;
        int dataSize = Marshal.ReadInt32(buffers + 4);
        int frames = _isNonInterleaved
            ? dataSize / _bytesPerSample
            : dataSize / (_bytesPerSample * _sourceChannels);
        if (frames <= 0)
            return;

        int startFrame = frames > RingCapacityFrames ? frames - RingCapacityFrames : 0;
        long write = Volatile.Read(ref _writeFrame);
        long outputFrame = write;
        IntPtr firstData = Marshal.ReadIntPtr(buffers + 8);
        IntPtr secondData = bufferCount > 1
            ? Marshal.ReadIntPtr(buffers + 16 + 8)
            : IntPtr.Zero;

        for (int frame = startFrame; frame < frames; frame++)
        {
            float left;
            float right;
            if (_isNonInterleaved)
            {
                left = ReadFloat(firstData + frame * _bytesPerSample);
                right = secondData != IntPtr.Zero
                    ? ReadFloat(secondData + frame * _bytesPerSample)
                    : left;
            }
            else
            {
                IntPtr framePtr = firstData + frame * _sourceChannels * _bytesPerSample;
                left = ReadFloat(framePtr);
                right = _sourceChannels > 1
                    ? ReadFloat(framePtr + _bytesPerSample)
                    : left;
            }

            int ringIndex = (int)(outputFrame & RingMask);
            _ring[ringIndex * RingChannels] = left;
            _ring[ringIndex * RingChannels + 1] = right;
            outputFrame++;
        }

        Volatile.Write(ref _writeFrame, outputFrame);
    }

    private float ReadFloat(IntPtr pointer)
    {
        int bits = *(int*)pointer;
        if (_isBigEndian)
            bits = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(bits);

        return BitConverter.Int32BitsToSingle(bits);
    }

    private static bool TryReadDefaultOutputDevice(out uint deviceId)
    {
        AudioObjectPropertyAddress address = new(DefaultSystemOutputSelector, ScopeGlobal, ElementMain);
        uint size = sizeof(uint);
        int status = AudioObjectGetPropertyDataUInt32(
            SystemObjectId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out deviceId);
        return status == 0 && deviceId != 0;
    }

    private static bool TryReadDeviceUid(uint deviceId, out IntPtr uid)
    {
        AudioObjectPropertyAddress address = new(DeviceUidSelector, ScopeGlobal, ElementMain);
        uint size = (uint)IntPtr.Size;
        int status = AudioObjectGetPropertyDataPointer(
            deviceId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out uid);
        return status == 0 && uid != IntPtr.Zero;
    }

    private static bool TryReadTapFormat(uint tapId, out AudioStreamBasicDescription format)
    {
        AudioObjectPropertyAddress address = new(TapFormatSelector, ScopeGlobal, ElementMain);
        uint size = (uint)Marshal.SizeOf<AudioStreamBasicDescription>();
        int status = AudioObjectGetPropertyDataStruct(
            tapId,
            ref address,
            0,
            IntPtr.Zero,
            ref size,
            out format);
        return status == 0 && size >= Marshal.SizeOf<AudioStreamBasicDescription>();
    }

    private static IntPtr CreateCFString(string value)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(value);
        return CFStringCreateWithBytes(IntPtr.Zero, bytes, bytes.Length, Utf8Encoding, 0);
    }

    private static void ReleaseObj(IntPtr obj)
    {
        if (obj != IntPtr.Zero)
            MsgSendVoid0(obj, SelRelease);
    }

    [DllImport(ObjectiveCLibrary)]
    private static extern IntPtr objc_getClass(string name);

    [DllImport(ObjectiveCLibrary)]
    private static extern IntPtr sel_registerName(string name);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern IntPtr MsgSend0(IntPtr receiver, IntPtr selector);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern IntPtr MsgSend1Ptr(IntPtr receiver, IntPtr selector, IntPtr arg);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern IntPtr MsgSendPtrByte(IntPtr receiver, IntPtr selector, byte arg);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern void MsgSendVoid0(IntPtr receiver, IntPtr selector);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern void MsgSendVoid1Ptr(IntPtr receiver, IntPtr selector, IntPtr arg);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern void MsgSendVoid2Ptr(
        IntPtr receiver,
        IntPtr selector,
        IntPtr arg1,
        IntPtr arg2);

    [DllImport(ObjectiveCLibrary, EntryPoint = ObjCMsgSendEntryPoint)]
    private static extern void MsgSendVoidByte(IntPtr receiver, IntPtr selector, byte arg);

    [DllImport(CoreFoundationFramework)]
    private static extern IntPtr CFStringCreateWithBytes(
        IntPtr alloc,
        byte[] bytes,
        long numBytes,
        uint encoding,
        byte isExternalRepresentation);

    [DllImport(CoreFoundationFramework)]
    private static extern void CFRelease(IntPtr cf);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioHardwareCreateProcessTap(
        IntPtr inDescription,
        out uint outTapID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioHardwareDestroyProcessTap(uint inTapID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioHardwareCreateAggregateDevice(
        IntPtr inDescription,
        out uint outDeviceID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioHardwareDestroyAggregateDevice(uint inDeviceID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioDeviceCreateIOProcID(
        uint inDevice,
        IntPtr inProc,
        IntPtr inClientData,
        out IntPtr outIOProcID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioDeviceDestroyIOProcID(uint inDevice, IntPtr inIOProcID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioDeviceStart(uint inDevice, IntPtr inProcID);

    [DllImport(CoreAudioFramework)]
    private static extern int AudioDeviceStop(uint inDevice, IntPtr inProcID);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataUInt32(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out uint outData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataPointer(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out IntPtr outData);

    [DllImport(CoreAudioFramework, EntryPoint = AudioObjectGetPropertyDataEntryPoint)]
    private static extern int AudioObjectGetPropertyDataStruct(
        uint inObjectID,
        ref AudioObjectPropertyAddress inAddress,
        uint inQualifierDataSize,
        IntPtr inQualifierData,
        ref uint ioDataSize,
        out AudioStreamBasicDescription outData);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct AudioStreamBasicDescription
    {
        public double SampleRate;
        public uint FormatID;
        public uint FormatFlags;
        public uint BytesPerPacket;
        public uint FramesPerPacket;
        public uint BytesPerFrame;
        public uint ChannelsPerFrame;
        public uint BitsPerChannel;
        public uint Reserved;
    }
}
