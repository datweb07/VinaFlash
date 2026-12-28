using System.Reflection;
using VinaFlash.Application.Diagnostics;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Lỗi làm app dừng được ghi ra tệp, lần mở sau mới gửi: lúc app đang sập thì không kịp dùng mạng.
/// Không có địa chỉ Sentry lúc build thì cả lớp này không làm gì.
/// </summary>
public static class CrashReports
{
    private static readonly ErrorReporter Reporter = new(
        typeof(CrashReports).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "SentryDsn")?.Value,
        $"vinaflash@{AppInfo.Current.VersionString}+{AppInfo.Current.BuildString}", "production", DeviceInfo.Current.Platform.ToString().ToLowerInvariant());

    private static string Pending => Path.Combine(AppFolders.Cache, "last-crash.txt");

    public static void Start()
    {
        if (!Reporter.IsConfigured) return;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Save(e.ExceptionObject as Exception, "domain");
        TaskScheduler.UnobservedTaskException += (_, e) => Save(e.Exception.GetBaseException(), "task");
#if ANDROID
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => Save(e.Exception, "android");
#elif VF_APPLE
        ObjCRuntime.Runtime.MarshalManagedException += (_, e) => Save(e.Exception, "apple");
#endif
        _ = SendPendingAsync();
    }

    public static void Save(Exception? error, string where)
    {
        if (error is null || !Reporter.IsConfigured) return;
        try
        {
            File.WriteAllText(Pending, Reporter.Describe(error, where));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Đang sập mà không ghi được thì bỏ qua
        }
    }

    private static async Task SendPendingAsync()
    {
        try
        {
            if (File.Exists(Pending) && await Reporter.SendAsync(await File.ReadAllTextAsync(Pending))) File.Delete(Pending);
        }
        catch (IOException)
        {
            // Lần mở sau thử lại
        }
    }
}
