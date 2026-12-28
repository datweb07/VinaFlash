using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using VinaFlash.Mobile.Services.Updates;
using Windows.Services.Store;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>Bản cài từ tệp EXE: chạy bộ cài ở chế độ ít hỏi rồi đóng app. Bộ cài tự mở lại app (xem build/windows/VinaFlash.iss).</summary>
public sealed class SetupInstaller : IUpdateInstaller
{
    /// <summary>Chép tay cả thư mục thì không có tệp gỡ cài: khi đó bộ cài sẽ đặt app ở chỗ khác, nên chỉ mở trang tải.</summary>
    public bool CanInstall { get; } = AppInfo.Current.PackagingModel == AppPackagingModel.Unpackaged && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public string Extension => ".exe";

    public Task<InstallResult> InstallAsync(string path, string version)
    {
        try
        {
            string folder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var started = Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Arguments = $"/SILENT /SP- /NORESTART /CLOSEAPPLICATIONS /VFUPDATE=1 /DIR=\"{folder}\""
            });
            if (started is null) return Task.FromResult(InstallResult.Failed);
        }
        catch (Win32Exception ex)
        {
            // 1223: người dùng bấm không ở câu hỏi của Windows
            return Task.FromResult(ex.NativeErrorCode == 1223 ? InstallResult.Cancelled : InstallResult.Blocked);
        }

        Microsoft.Maui.Controls.Application.Current?.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(600), () => Microsoft.Maui.Controls.Application.Current?.Quit());
        return Task.FromResult(InstallResult.Started);
    }

    public void OpenPermission() { }
}

/// <summary>Bản cài từ Microsoft Store: chỉ tin Store, không tin số phiên bản của máy chủ.</summary>
public sealed class WindowsStoreUpdates : IStoreUpdates
{
    private StoreContext? _store;
    private IReadOnlyList<StorePackageUpdate> _updates = [];

    public bool IsStoreApp { get; } = AppInfo.Current.PackagingModel == AppPackagingModel.Packaged;

    public Task<bool?> HasUpdateAsync() => MainThread.InvokeOnMainThreadAsync<bool?>(async () =>
    {
        if (!IsStoreApp) return false;
        try
        {
            _updates = await Store().GetAppAndOptionalStorePackageUpdatesAsync();
            return _updates.Count > 0;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex.Message);
            return null;
        }
    });

    public Task<InstallResult> InstallAsync(IProgress<double> progress) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        try
        {
            // Store đóng app khi thay gói. Windows chỉ mở lại app đã đăng ký và đã chạy từ một phút trở lên
            _ = RegisterApplicationRestart(null, 0);
            var work = Store().RequestDownloadAndInstallStorePackageUpdatesAsync(_updates);
            work.Progress = (_, status) => progress.Report(status.PackageDownloadProgress);
            var result = await work;
            return result.OverallState switch
            {
                StorePackageUpdateState.Completed => InstallResult.Started,
                StorePackageUpdateState.Canceled => InstallResult.Cancelled,
                _ => InstallResult.Failed
            };
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex.Message);
            return InstallResult.Failed;
        }
    });

    private StoreContext Store()
    {
        if (_store is not null) return _store;
        _store = StoreContext.GetDefault();
        // App máy tính không có cửa sổ mặc định: thiếu dòng này thì hộp hỏi của Store không hiện được
        if (Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView is Microsoft.UI.Xaml.Window window)
        {
            WinRT.Interop.InitializeWithWindow.Initialize(_store, WinRT.Interop.WindowNative.GetWindowHandle(window));
        }

        return _store;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterApplicationRestart(string? commandLine, int flags);
}
