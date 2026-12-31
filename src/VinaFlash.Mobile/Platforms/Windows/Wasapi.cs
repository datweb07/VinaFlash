using System.Runtime.InteropServices;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>Phần gọi thẳng vào bộ âm thanh của Windows, dùng chung cho micro và tiếng hiệu ứng.</summary>
internal static class Wasapi
{
    public const int Render = 0, Capture = 1;

    /// <summary>Windows tự đổi tần số và số kênh giữa app và thiết bị.</summary>
    public const int AutoConvert = unchecked((int)0x88000000);

    /// <summary>Windows báo mỗi khi loa cần thêm tiếng, chừng 10 ms một lần.</summary>
    public const int EventDriven = 0x00040000;

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    public struct WaveFormat
    {
        public short Tag, Channels;
        public int Rate, BytesPerSecond;
        public short BlockAlign, Bits, Extra;

        public static WaveFormat Mono(int rate) => new() { Tag = 1, Channels = 1, Rate = rate, BytesPerSecond = rate * 2, BlockAlign = 2, Bits = 16 };
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    public class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey
    {
        public Guid Kind;
        public int Id;
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid kind, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access, out nint store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, int flags, long buffer, long period, ref WaveFormat format, nint session);
        [PreserveSig] int GetBufferSize(out int frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int mode, ref WaveFormat format, out nint closest);
        [PreserveSig] int GetMixFormat(out nint format);
        [PreserveSig] int GetDevicePeriod(out long usual, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint handle);
        [PreserveSig] int GetService(ref Guid kind, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

#if VF_DEV || VF_LAB
    [StructLayout(LayoutKind.Sequential)]
    public struct ClientProperties
    {
        public int Size, Offload, Category, Options;
    }

    [ComImport, Guid("726778CD-F60A-4EDA-82DE-E47610CD78AA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioClient2
    {
        // Mười hai ô của IAudioClient, không gọi qua đây
        void Slot0(); void Slot1(); void Slot2(); void Slot3(); void Slot4(); void Slot5();
        void Slot6(); void Slot7(); void Slot8(); void Slot9(); void Slot10(); void Slot11();
        [PreserveSig] int IsOffloadCapable(int category, out int capable);
        [PreserveSig] int SetClientProperties(ref ClientProperties properties);
    }
#endif

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out nint data, out int frames, out int flags, out long position, out long time);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(int frames, out nint data);
        [PreserveSig] int ReleaseBuffer(int frames, int flags);
    }
}
