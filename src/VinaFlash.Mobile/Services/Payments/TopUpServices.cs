using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Payments;

/// <summary>Nhớ đơn đang chờ tiền. Đóng app rồi mở lại vẫn thấy kết quả.</summary>
public static class PendingTopUp
{
    private const string Key = "topup_pending";
    private static readonly TimeSpan Forget = TimeSpan.FromDays(1);

    public static void Remember(Guid orderId) => Preferences.Default.Set(Key, $"{orderId:N}|{DateTime.UtcNow.Ticks}");

    public static void Clear(Guid orderId)
    {
        if (Preferences.Default.Get(Key, "").StartsWith(orderId.ToString("N"), StringComparison.Ordinal)) Preferences.Default.Remove(Key);
    }

    /// <summary>Gọi khi mở hoặc quay lại app. Đơn đã trả thì mở màn kết quả, trừ khi màn đó đang mở sẵn.</summary>
    public static async Task ShowResultIfPaidAsync(IApiClient api)
    {
        if (!ThisDevice.MaySell) return;
        string[] saved = Preferences.Default.Get(Key, "").Split('|');
        if (saved.Length != 2 || !Guid.TryParse(saved[0], out var id) || !long.TryParse(saved[1], out long ticks)) return;
        if (Views.PaymentPage.Showing == id) return;

        var order = await api.GetPaymentOrderAsync(id);
        if (order.Value?.Status == PaymentOrderStatus.Paid)
        {
            Preferences.Default.Remove(Key);
            App.OpenRoute($"payment?order={id:N}");
        }
        else if (order.ErrorCode == "HTTP_404" || DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc) > Forget)
        {
            Preferences.Default.Remove(Key);
        }
    }
}

/// <summary>Danh sách app ngân hàng: bản mới từ VietQR, lưu lại một tuần, mất mạng thì dùng bản có sẵn trong app.</summary>
public static class BankAppStore
{
    private const string RecentKey = "bank_recent";
    private const string BundledFile = "bank-apps.json";
    private static readonly TimeSpan Fresh = TimeSpan.FromDays(7);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

    public static IReadOnlyList<string> Recent => Preferences.Default.Get(RecentKey, "").Split(',', StringSplitOptions.RemoveEmptyEntries);

    public static void Used(string appId) => Preferences.Default.Set(RecentKey, string.Join(',', Recent.Where(id => id != appId).Prepend(appId).Take(3)));

    public static async Task<IReadOnlyList<BankApp>> GetAsync()
    {
        string cache = Path.Combine(AppFolders.Cache, BundledFile);
        try
        {
            if (File.Exists(cache) && DateTime.UtcNow - File.GetLastWriteTimeUtc(cache) < Fresh && BankApps.Parse(await File.ReadAllTextAsync(cache)) is { Count: > 0 } saved) return saved;
            string json = await Http.GetStringAsync(ThisDevice.IsApple ? BankApps.AppleListUrl : BankApps.ListUrl);
            if (BankApps.Parse(json) is { Count: > 0 } latest)
            {
                await File.WriteAllTextAsync(cache, json);
                return latest;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        using var reader = new StreamReader(await FileSystem.OpenAppPackageFileAsync(BundledFile));
        return BankApps.Parse(await reader.ReadToEndAsync());
    }
}

/// <summary>Lưu và chia sẻ ảnh mã QR.</summary>
public static class QrFiles
{
    /// <summary>Lưu vào thư viện ảnh. Trả về false nếu máy quá cũ hoặc không cho lưu, bên gọi chuyển sang chia sẻ.</summary>
    public static async Task<bool> SaveAsync(string payload, string code)
    {
        byte[] png = QrImage.Png(payload, 20);
        string name = $"VinaFlash-{code}.png";
        try
        {
#if ANDROID
            // Từ Android 10 thêm ảnh của chính mình không cần xin quyền đọc thư viện
            if (!OperatingSystem.IsAndroidVersionAtLeast(29)) return false;
            var resolver = Android.App.Application.Context.ContentResolver!;
            using var values = new Android.Content.ContentValues();
            values.Put(Android.Provider.MediaStore.IMediaColumns.DisplayName, name);
            values.Put(Android.Provider.MediaStore.IMediaColumns.MimeType, "image/png");
            values.Put(Android.Provider.MediaStore.IMediaColumns.RelativePath, "Pictures/VinaFlash");
            var uri = resolver.Insert(Android.Provider.MediaStore.Images.Media.ExternalContentUri!, values);
            if (uri is null) return false;
            await using var stream = resolver.OpenOutputStream(uri);
            if (stream is null) return false;
            await stream.WriteAsync(png);
            return true;
#elif IOS
            return await Platforms.Apple.PhotoSaver.SaveAsync(png);
#else
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "VinaFlash");
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(Path.Combine(folder, name), png);
            return true;
#endif
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return false;
        }
    }

    public static async Task ShareAsync(string payload, string code)
    {
        string path = Path.Combine(AppFolders.Cache, $"VinaFlash-{code}.png");
        await File.WriteAllBytesAsync(path, QrImage.Png(payload, 20));
        await Share.Default.RequestAsync(new ShareFileRequest { Title = AppStrings.NhoTraHo, File = new ShareFile(path, "image/png") });
    }
}

/// <summary>"Tôi cần hỗ trợ": luôn chép sẵn mã đơn, rồi mở kênh hỗ trợ mà máy chủ đã khai.</summary>
public static class TopUpSupport
{
    public static async Task AskAsync(IApiClient api, IVfOverlayService overlays, string code)
    {
        await Clipboard.Default.SetTextAsync(code);
        overlays.Toast(string.Format(AppStrings.DaChepMaDonFormat, code));
        string? contact = (await api.GetTopUpCatalogAsync()).Value?.SupportContact;
        string? link = contact switch
        {
            null or "" => (await api.GetAuthFeaturesAsync()).Value?.WebUrl is { } web ? $"{web}/feedback" : null,
            _ when contact.StartsWith("https://", StringComparison.Ordinal) => contact,
            _ when contact.Contains('@') => $"mailto:{contact}?subject={Uri.EscapeDataString($"VinaFlash {code}")}",
            _ => null
        };
        if (link is not null) await Launcher.Default.TryOpenAsync(link);
        else if (!string.IsNullOrEmpty(contact)) overlays.Toast(contact);
    }
}
