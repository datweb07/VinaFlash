using VinaFlash.Application.Effects;
using static VinaFlash.Mobile.Platforms.Windows.Wasapi;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Nghe Windows báo loa và micro mặc định đổi. Không có phần này thì tiếng đang phát cứ ra loa cũ:
/// cắm tai nghe vào mà tiếng vẫn ở loa máy cho tới khi app nghỉ kêu nửa phút.
/// </summary>
internal sealed class DefaultDevices : IMMNotificationClient
{
    private const int Console = 0;

    // Giữ cả hai suốt đời app: bị dọn đi thì Windows gọi vào chỗ trống
    private static readonly IMMDeviceEnumerator? Source;
    private static readonly DefaultDevices Listener = new();

    public static DefaultDeviceWatch Speaker { get; }
    public static DefaultDeviceWatch Mic { get; }
    public static bool IsListening { get; }

    static DefaultDevices()
    {
        try
        {
            Source = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            Speaker = new(IdOf(Render));
            Mic = new(IdOf(Capture));
            IsListening = Source.RegisterEndpointNotificationCallback(Listener) >= 0;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // không nghe được thì vẫn kêu ra loa lúc mở như trước
            Speaker ??= new();
            Mic ??= new();
        }
    }

    private static string? IdOf(int flow) =>
        Source!.GetDefaultAudioEndpoint(flow, Console, out var device) >= 0 && device.GetId(out string id) >= 0 ? id : null;

    // Windows gọi từ luồng riêng và cấm gọi ngược vào bộ âm thanh ở đây: chỉ ghi nhận rồi về ngay
    public int OnDefaultDeviceChanged(int flow, int role, string? id)
    {
        if (role == Console) (flow == Render ? Speaker : Mic).Changed(id);
        return 0;
    }

    public int OnDeviceStateChanged(string id, int state) => 0;
    public int OnDeviceAdded(string id) => 0;
    public int OnDeviceRemoved(string id) => 0;
    public int OnPropertyValueChanged(string id, PropertyKey key) => 0;
}
