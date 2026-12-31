using System.Net.Http.Json;
using System.Text.Json;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Updates;
using VinaFlash.Infrastructure.Local.Updates;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Config;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Updates;

/// <summary>
/// Báo và cài bản mới. Câu trả lời lần trước được dùng ngay khi mở app, rồi mới hỏi lại máy chủ.
/// Đang học hay đang trả tiền thì đợi về trang chính. Luật nhắc nằm ở <see cref="UpdatePolicy"/>.
/// </summary>
public sealed class AppUpdates
{
    private const string MemoryKey = "update_memory";
    private const string StoreVersion = "store";

#if VF_DEV
    private const bool AllowLocalhost = true;
#else
    private const bool AllowLocalhost = false;
#endif

    private readonly HttpClient _http;
    private readonly IVfOverlayService _overlay;
    private readonly IAppPreferencesService _preferences;
    private readonly IAutoSyncCoordinator _sync;
    private readonly IUpdateInstaller _installer;
    private readonly IStoreUpdates _store;
    private readonly UpdateDownloader _downloader;
    private readonly string? _androidStore = AndroidStore();
    private UpdateMemory _memory = Load();
    private bool _fresh;
    private bool _storeHasUpdate;

    public AppUpdates(HttpClient http, IVfOverlayService overlay, IAppPreferencesService preferences, IAutoSyncCoordinator sync,
        IUpdateInstaller installer, IStoreUpdates store)
    {
        (_http, _overlay, _preferences, _sync, _installer, _store) = (http, overlay, preferences, sync, installer, store);
        // Bộ tải riêng: tệp nằm ngoài máy chủ của app nên không gửi kèm thông tin nào của app
        _downloader = new UpdateDownloader(new HttpClient { Timeout = TimeSpan.FromSeconds(60) }, Path.Combine(AppFolders.Cache, "updates"));
    }

    public static string Current { get; } = AppVersion.Short(AppInfo.Current.VersionString);

    /// <summary>Bản App Store không được tự báo bản mới nên cũng không có nút kiểm tra.</summary>
    public static bool CanCheck =>
#if VF_APPSTORE
        false;
#else
        true;
#endif

    /// <summary>Kết quả vừa đổi: Cài đặt vẽ lại chấm nhỏ.</summary>
    public event Action? Changed;

    /// <summary>Có bản mới mà người dùng cập nhật được ngay lúc này.</summary>
    public bool HasUpdate => _store.IsStoreApp ? _storeHasUpdate : CanOffer && UpdatePolicy.HasUpdate(_memory.Answer, Current, ThisDevice.Platform);

    /// <summary>Bản do cửa hàng quản: chưa thấy cửa hàng có bản mới thì không báo.</summary>
    public bool IsStoreManaged => _store.IsStoreApp || _androidStore is not null;

    private bool CanOffer =>
#if VF_APPSTORE
        false;
#else
        _androidStore is null || UpdatePolicy.StoreLink(_memory.Answer, _androidStore) is not null;
#endif

    /// <summary>Gọi một lần khi cửa sổ vừa mở, chạy song song với việc khác.</summary>
    public async Task StartAsync()
    {
        bool usedBefore = _preferences.OnboardingCompleted;
        bool updated = UpdatePolicy.JustUpdated(_memory.LastRunVersion, Current, usedBefore);
        if (_memory.LastRunVersion != Current) Save(_memory with { LastRunVersion = Current });
        if (updated) await Task.Run(() => _downloader.Clean());

        var asking = RefreshAsync();
        if (!usedBefore)
        {
            await asking;
            return; // lần mở đầu tiên không chen gì cả
        }

        if (updated && Current == AppStrings.CoGiMoiBan)
        {
            await QuietAsync();
            await ShowWhatsNewAsync();
        }

        await OfferAsync();
        await asking;
        await OfferAsync();
    }

    /// <summary>Hỏi lại nguồn bản mới. False khi không hỏi được; điều đã nhớ vẫn giữ nguyên.</summary>
    public async Task<bool> RefreshAsync(CancellationToken ct = default)
    {
#if VF_APPSTORE
        await Task.CompletedTask;
        return true;
#else
        bool? store = _store.IsStoreApp ? await _store.HasUpdateAsync() : null;
        bool asked = await AskServerAsync(ct);
        if (_store.IsStoreApp)
        {
            // Số phiên bản của máy chủ không nói được Store đã phát bản đó hay chưa
            _storeHasUpdate = store == true;
            asked = store is not null;
        }

        MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke());
        return asked;
#endif
    }

    /// <summary>Người dùng tự bấm nên bỏ qua số lần đã nhắc.</summary>
    public async Task OfferNowAsync()
    {
        if (HasUpdate) await ShowAsync(Level() == UpdateLevel.Required);
    }

    private async Task<bool> AskServerAsync(CancellationToken ct)
    {
        try
        {
            var answer = await _http.GetFromJsonAsync<LatestAppDto>(
                $"{ApiConfig.BaseUrl}/api/app/latest?platform={ThisDevice.Platform}&version={Uri.EscapeDataString(Current)}", ct);
            if (answer is null) return false;
            _fresh = true;
            Save(_memory with { Answer = answer });
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return false;
        }
    }

    private UpdateLevel Level()
    {
        if (!HasUpdate) return UpdateLevel.None;
        if (_store.IsStoreApp) return UpdateLevel.Gentle;
        return UpdatePolicy.LevelOf(_memory.Answer, Current, ThisDevice.Platform, _fresh && Online);
    }

    private static bool Online => Connectivity.Current.NetworkAccess == NetworkAccess.Internet;

    private string OfferedVersion => _store.IsStoreApp ? StoreVersion : _memory.Answer?.Version ?? "";

    private async Task OfferAsync()
    {
        while (UpdatePolicy.ShouldAsk(Level(), _memory, OfferedVersion, DateTime.UtcNow))
        {
            await QuietAsync();
            // Trong lúc đợi có thể đã có câu trả lời khác, hoặc người dùng đã tự mở bảng ở Cài đặt
            var level = Level();
            if (!UpdatePolicy.ShouldAsk(level, _memory, OfferedVersion, DateTime.UtcNow)) return;
            await ShowAsync(level == UpdateLevel.Required);
            if (level != UpdateLevel.Required) return;
            await Task.Delay(400);
        }
    }

    /// <summary>Đợi tới khi người dùng đứng ở trang chính và không có gì phủ lên: không chen vào bài học hay lúc trả tiền.</summary>
    private static async Task QuietAsync()
    {
        while (!await MainThread.InvokeOnMainThreadAsync(() => AppShell.Main is { CurrentPage: not null, Navigation: { NavigationStack.Count: <= 1, ModalStack.Count: 0 } }))
        {
            await Task.Delay(700);
        }
    }

    private async Task ShowAsync(bool required)
    {
        Save(_memory.Asked(OfferedVersion, DateTime.UtcNow));
        var answer = _memory.Answer;
        bool plain = _store.IsStoreApp || _androidStore is not null;
        var file = plain || !_installer.CanInstall ? null : UpdatePolicy.PickFile(answer, ThisDevice.Platform, IsArm64, AllowLocalhost);
        string title = _store.IsStoreApp ? AppStrings.CoBanMoiCuaHang : string.Format(AppStrings.CoBanMoiFormat, answer?.Version);
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            using var sheet = new UpdateSheet(this, answer, file, required);
            await _overlay.SheetAsync(required ? AppStrings.CanCapNhatMoiHoc : title, required ? title : null, sheet, required);
        });
    }

    private Task ShowWhatsNewAsync() => MainThread.InvokeOnMainThreadAsync(() =>
    {
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        foreach (string line in AppStrings.CoGiMoiNoiDung.Split('\n')) stack.Add(UpdateSheet.Line(line));
        stack.Add(new PrimaryButton { Text = AppStrings.DaHieu, Command = Safely.Command(() => _overlay.CloseSheetAsync()) });
        return _overlay.SheetAsync(AppStrings.CoGiMoi, null, stack);
    });

    // ----- Việc của bảng cập nhật -----

    internal bool FromMicrosoftStore => _store.IsStoreApp;

    /// <summary>Lưu xong tiến độ rồi mới thay app. Mạng chậm thì đợi tối đa 15 giây: dữ liệu vẫn nằm trên máy.</summary>
    internal async Task SaveProgressAsync()
    {
        try
        {
            await _sync.SyncNowSilentAsync().WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch (TimeoutException)
        {
            System.Diagnostics.Debug.WriteLine("sync timed out before update");
        }
    }

    internal Task<(DownloadOutcome Outcome, string? Path)> DownloadAsync(AppFileDto file, IProgress<double> progress, CancellationToken ct) =>
        Task.Run(() => _downloader.FetchAsync(file, _installer.Extension, progress, ct), CancellationToken.None);

    internal async Task<InstallResult> InstallAsync(AppFileDto file, string path, string version)
    {
        if (!File.Exists(path) || !await Task.Run(() => UpdateDownloader.MatchesAsync(path, file))) return InstallResult.NotOurs;
        return await _installer.InstallAsync(path, version);
    }

    internal Task<InstallResult> InstallFromStoreAsync(IProgress<double> progress) => _store.InstallAsync(progress);

    internal void DropFiles() => _downloader.Clean();

    internal void OpenPermission() => _installer.OpenPermission();

    internal Task CloseAsync() => _overlay.CloseSheetAsync();

    /// <summary>Trang cửa hàng nếu app đến từ cửa hàng, còn lại là trang tải của VinaFlash.</summary>
    internal async Task OpenPageAsync()
    {
        string? link = _androidStore is null ? _memory.Answer?.DownloadUrl : UpdatePolicy.StoreLink(_memory.Answer, _androidStore);
        if (link is not null) await Launcher.Default.TryOpenAsync(link);
    }

    private static bool IsArm64 => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64;

    private static string? AndroidStore()
    {
#if ANDROID && !VF_DEV
        try
        {
            var context = Android.App.Application.Context;
#pragma warning disable CA1422 // Android 10 trở xuống chỉ có cách cũ
            string? installer = OperatingSystem.IsAndroidVersionAtLeast(30)
                ? context.PackageManager?.GetInstallSourceInfo(context.PackageName!).InstallingPackageName
                : context.PackageManager?.GetInstallerPackageName(context.PackageName!);
#pragma warning restore CA1422
            return UpdatePolicy.IsStore(installer) ? installer : null;
        }
        catch (Android.Content.PM.PackageManager.NameNotFoundException)
        {
            return null;
        }
#else
        return null;
#endif
    }

    private static UpdateMemory Load()
    {
        try
        {
            return JsonSerializer.Deserialize<UpdateMemory>(Preferences.Default.Get(MemoryKey, "{}")) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    private void Save(UpdateMemory memory) => Preferences.Default.Set(MemoryKey, JsonSerializer.Serialize(_memory = memory));
}
