using System.Web;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Mở trang đăng nhập Google bằng trình duyệt thật của máy (Google cấm đăng nhập trong khung web của app) rồi chờ người dùng quay về.
/// </summary>
public static class GoogleBrowser
{
    public const string CannotOpen = "cannot-open";

    /// <summary>App Store buộc app có đăng nhập Google phải có cả đăng nhập Apple, nên bản Apple chưa mở.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsAndroid();

    public readonly record struct Answer(string? Code, string? Error);

    public static async Task<Answer> AskAsync(string apiBaseUrl, string challenge, CancellationToken ct)
    {
#if ANDROID
        var waiting = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting = waiting;
        try
        {
            return await OpenAsync(MainActivity.LinkScheme) ? Read(await waiting.Task.WaitAsync(ct)) : new(null, CannotOpen);
        }
        finally
        {
            if (_waiting == waiting) _waiting = null;
        }
#elif WINDOWS
        using var back = new LoopbackReturn();
        if (!await OpenAsync(back.Port.ToString(System.Globalization.CultureInfo.InvariantCulture))) return new(null, CannotOpen);
        var url = await back.WaitAsync(ct);
        Platforms.Windows.MainWindow.Show();
        return Read(url);
#else
        await Task.CompletedTask;
        return new(null, CannotOpen);
#endif

#pragma warning disable CS8321 // Bản Apple không dùng
        async Task<bool> OpenAsync(string to)
        {
            string url = $"{apiBaseUrl.TrimEnd('/')}/api/auth/google/start?challenge={challenge}&to={to}";
            try
            {
                return await Launcher.Default.OpenAsync(url);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                return false;
            }
        }

        static Answer Read(Uri url)
        {
            var query = HttpUtility.ParseQueryString(url.Query);
            return new(query["code"], query["error"]);
        }
#pragma warning restore CS8321
    }

#if ANDROID
    private static TaskCompletionSource<Uri>? _waiting;

    /// <summary>Không có lượt nào đang chờ thì bỏ qua: liên kết do trang khác tự mở không làm được gì.</summary>
    public static void Returned(Uri url) => _waiting?.TrySetResult(url);
#endif
}
