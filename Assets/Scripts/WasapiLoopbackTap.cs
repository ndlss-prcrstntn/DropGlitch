#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// Records the default playback device with WASAPI loopback.
/// No virtual cable: whatever is coming out of the speakers or headphones.
/// COM objects live only on the capture thread.
/// </summary>
public sealed class WasapiLoopbackTap : IDisposable
{
    const int ERender = 0;
    const int EConsole = 0;
    const int EMultimedia = 1;
    const uint ClsCtxAll = 23;
    const uint StreamFlagsLoopback = 0x00020000;
    const uint BufferSilent = 0x2;
    const int AudclntEBufferSizeNotAligned = unchecked((int)0x88890019);
    const int RpcEChangedMode = unchecked((int)0x80010106);
    const int ReftimesPerSec = 10_000_000;

    readonly object _gate = new object();
    float[] _ring = new float[8192];
    int _write;
    int _filled;
    int _pending;
    int _frames;

    volatile bool _stop;
    volatile bool _running;
    volatile string _error;
    volatile string _formatDescription;
    volatile float _peak;
    Thread _thread;

    public bool IsRunning => _running;
    public bool IsAlive => _thread != null && _thread.IsAlive;
    public string Error => _error;
    public string FormatDescription => _formatDescription;
    public float Peak => _peak;
    public int FramesCaptured => _frames;

    public void Start()
    {
        if (_thread != null && _thread.IsAlive)
            return;

        _stop = false;
        _error = null;
        _thread = new Thread(ThreadMain)
        {
            IsBackground = true,
            Name = "DropGlitchWasapi"
        };
        _thread.Start();
    }

    public void Restart()
    {
        Dispose();
        Start();
    }

    public void Dispose()
    {
        _stop = true;
        Thread thread = _thread;
        if (thread != null && thread.IsAlive && Thread.CurrentThread != thread)
            thread.Join(2000);
        if (thread == null || !thread.IsAlive)
            _thread = null;
        _running = false;
    }

    public bool TryCopyLatest(float[] dest, out float rms)
    {
        rms = 0f;
        if (dest == null || dest.Length == 0)
            return false;

        lock (_gate)
        {
            if (_filled < dest.Length || _pending < dest.Length / 2)
                return false;

            int start = _write - dest.Length;
            if (start < 0)
                start += _ring.Length;

            double sum = 0;
            for (int i = 0; i < dest.Length; i++)
            {
                float s = _ring[(start + i) % _ring.Length];
                dest[i] = s;
                sum += s * s;
            }

            _pending = 0;
            rms = (float)Math.Sqrt(sum / dest.Length);
            return true;
        }
    }

    void ThreadMain()
    {
        int init = CoInitializeEx(IntPtr.Zero, 0);
        bool uninit = init != RpcEChangedMode;
        try
        {
            while (!_stop)
            {
                string error = null;
                try
                {
                    error = RunSession();
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                _running = false;
                if (_stop || error == null)
                    break;

                _error = error;
                Thread.Sleep(800);
            }
        }
        finally
        {
            _running = false;
            if (uninit)
                CoUninitialize();
        }
    }

    string RunSession()
    {
        IMMDeviceEnumerator enumerator = null;
        IMMDevice device = null;
        IAudioClient client = null;
        IAudioCaptureClient capture = null;
        IntPtr mixFormat = IntPtr.Zero;
        bool started = false;

        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            int hr = enumerator.GetDefaultAudioEndpoint(ERender, EConsole, out device);
            if (hr < 0)
                hr = enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out device);
            if (hr < 0)
                return Explain(hr);

            string friendly = TryFriendlyName(device);
            var iidClient = typeof(IAudioClient).GUID;
            hr = device.Activate(ref iidClient, ClsCtxAll, IntPtr.Zero, out client);
            if (hr < 0)
                return Explain(hr);

            hr = client.GetMixFormat(out mixFormat);
            if (hr < 0 || mixFormat == IntPtr.Zero)
                return Explain(hr);

            ReadMixFormat(mixFormat, out int channels, out int sampleRate, out int bits, out int blockAlign, out bool isFloat);
            if (channels < 1 || sampleRate < 8000 || blockAlign < 1)
                return UiText.T("bad_format");

            long duration = ReftimesPerSec / 10;
            hr = client.Initialize(0, StreamFlagsLoopback, duration, 0, mixFormat, IntPtr.Zero);
            if (hr == AudclntEBufferSizeNotAligned)
            {
                hr = client.GetBufferSize(out uint bufferFrames);
                if (hr < 0)
                    return Explain(hr);

                duration = (long)(ReftimesPerSec * (double)bufferFrames / sampleRate);
                SafeRelease(ref client);
                hr = device.Activate(ref iidClient, ClsCtxAll, IntPtr.Zero, out client);
                if (hr < 0)
                    return Explain(hr);
                hr = client.Initialize(0, StreamFlagsLoopback, duration, 0, mixFormat, IntPtr.Zero);
            }

            if (hr < 0)
                return Explain(hr);

            var iidCapture = typeof(IAudioCaptureClient).GUID;
            hr = client.GetService(ref iidCapture, out capture);
            if (hr < 0)
                return Explain(hr);

            hr = client.Start();
            if (hr < 0)
                return Explain(hr);
            started = true;

            _formatDescription = string.IsNullOrEmpty(friendly)
                ? "WASAPI " + sampleRate + " Hz · " + channels + " ch"
                : "WASAPI · " + friendly + " · " + sampleRate + " Hz";
            _error = null;
            _running = true;

            var bytes = new byte[blockAlign * 1024];
            var mono = new float[1024];
            int sampleBytes = Math.Max(1, bits / 8);

            while (!_stop)
            {
                hr = capture.GetNextPacketSize(out uint packet);
                if (hr < 0)
                    return Explain(hr);
                if (packet == 0)
                {
                    Thread.Sleep(5);
                    continue;
                }

                hr = capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _);
                if (hr < 0)
                    return Explain(hr);

                try
                {
                    int n = (int)frames;
                    if (n <= 0)
                        continue;
                    if (mono.Length < n)
                        mono = new float[n];

                    bool silent = (flags & BufferSilent) != 0 || data == IntPtr.Zero;
                    if (silent)
                    {
                        Array.Clear(mono, 0, n);
                    }
                    else
                    {
                        int nbytes = n * blockAlign;
                        if (bytes.Length < nbytes)
                            bytes = new byte[nbytes];
                        Marshal.Copy(data, bytes, 0, nbytes);
                        Decode(bytes, mono, n, channels, sampleBytes, blockAlign, isFloat, bits);
                    }

                    Write(mono, n);
                    Interlocked.Add(ref _frames, n);
                }
                finally
                {
                    capture.ReleaseBuffer(frames);
                }
            }

            return null;
        }
        finally
        {
            if (started && client != null)
            {
                try { client.Stop(); }
                catch { /* shutting down */ }
            }

            if (mixFormat != IntPtr.Zero)
                CoTaskMemFree(mixFormat);
            SafeRelease(ref capture);
            SafeRelease(ref client);
            SafeRelease(ref device);
            SafeRelease(ref enumerator);
        }
    }

    static void Decode(byte[] bytes, float[] mono, int frames, int channels, int sampleBytes, int blockAlign, bool isFloat, int bits)
    {
        for (int i = 0; i < frames; i++)
        {
            int frame = i * blockAlign;
            float sum = 0f;
            for (int c = 0; c < channels; c++)
            {
                int o = frame + c * sampleBytes;
                if (o + sampleBytes > bytes.Length)
                    break;
                sum += SampleAt(bytes, o, isFloat, bits);
            }

            mono[i] = sum / channels;
        }
    }

    static float SampleAt(byte[] bytes, int o, bool isFloat, int bits)
    {
        if (isFloat && bits >= 32)
            return BitConverter.ToSingle(bytes, o);
        if (bits <= 16)
            return BitConverter.ToInt16(bytes, o) / 32768f;
        if (bits >= 32)
            return BitConverter.ToInt32(bytes, o) / 2147483648f;

        int s = bytes[o] | (bytes[o + 1] << 8) | (bytes[o + 2] << 16);
        if ((s & 0x800000) != 0)
            s |= unchecked((int)0xFF000000);
        return s / 8388608f;
    }

    void Write(float[] mono, int count)
    {
        lock (_gate)
        {
            float peak = _peak;
            for (int i = 0; i < count; i++)
            {
                float s = mono[i];
                float a = s >= 0f ? s : -s;
                if (a > peak)
                    peak = a;
                _ring[_write] = s;
                _write++;
                if (_write >= _ring.Length)
                    _write = 0;
                if (_filled < _ring.Length)
                    _filled++;
            }

            _pending += count;
            if (_pending > _ring.Length)
                _pending = _ring.Length;
            _peak = peak;
        }
    }

    static void ReadMixFormat(IntPtr p, out int channels, out int sampleRate, out int bits, out int blockAlign, out bool isFloat)
    {
        ushort tag = (ushort)Marshal.ReadInt16(p, 0);
        channels = Marshal.ReadInt16(p, 2);
        sampleRate = Marshal.ReadInt32(p, 4);
        blockAlign = (ushort)Marshal.ReadInt16(p, 12);
        bits = (ushort)Marshal.ReadInt16(p, 14);
        int cbSize = (ushort)Marshal.ReadInt16(p, 16);
        isFloat = tag == 3;

        if (tag == 0xFFFE && cbSize >= 22)
        {
            int data1 = Marshal.ReadInt32(p, 24);
            isFloat = data1 == 3;
            if (data1 != 1 && data1 != 3)
                throw new NotSupportedException(UiText.T("wasapi_subtype"));
        }
        else if (tag != 1 && tag != 3)
        {
            throw new NotSupportedException(UiText.F("wasapi_tag", tag));
        }

        if (bits <= 0 && channels > 0)
            bits = blockAlign / channels * 8;
    }

    static string TryFriendlyName(IMMDevice device)
    {
        IPropertyStore store = null;
        try
        {
            int hr = device.OpenPropertyStore(0, out store);
            if (hr < 0 || store == null)
                return null;

            var key = new PropertyKey
            {
                fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
                pid = 14
            };
            var value = new PropVariant();
            hr = store.GetValue(ref key, ref value);
            if (hr < 0 || value.vt != 31 || value.ptr == IntPtr.Zero)
            {
                if (value.vt != 0)
                    PropVariantClear(ref value);
                return null;
            }

            string name = Marshal.PtrToStringUni(value.ptr);
            PropVariantClear(ref value);
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }
        catch
        {
            return null;
        }
        finally
        {
            if (store != null)
                Marshal.ReleaseComObject(store);
        }
    }

    static string Explain(int hr)
    {
        switch (hr)
        {
            case unchecked((int)0x80070490):
                return UiText.T("no_device");
            case unchecked((int)0x88890004):
                return UiText.T("device_gone");
            case unchecked((int)0x88890008):
                return UiText.T("format_refused");
            case unchecked((int)0x88890010):
                return UiText.T("audio_service");
            default:
                return UiText.F("loopback_fail", hr.ToString("X8"));
        }
    }

    static void SafeRelease<T>(ref T com) where T : class
    {
        if (com == null)
            return;
        try { Marshal.ReleaseComObject(com); }
        catch { /* already gone */ }
        com = null;
    }

    [DllImport("ole32.dll")]
    static extern int CoInitializeEx(IntPtr reserved, uint coInit);

    [DllImport("ole32.dll")]
    static extern void CoUninitialize();

    [DllImport("ole32.dll")]
    static extern void CoTaskMemFree(IntPtr ptr);

    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref PropVariant pvar);

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, out IAudioClient client);
        [PreserveSig] int OpenPropertyStore(uint stgmAccess, out IPropertyStore store);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out uint state);
    }

    [ComImport]
    [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint numBufferFrames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint numPaddingFrames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr deviceFormat);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, out IAudioCaptureClient service);
    }

    [ComImport]
    [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint numFrames, out uint flags, out long devicePosition, out long qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint numFrames);
        [PreserveSig] int GetNextPacketSize(out uint numFrames);
    }

    [ComImport]
    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr ptr;
    }
}
#endif
