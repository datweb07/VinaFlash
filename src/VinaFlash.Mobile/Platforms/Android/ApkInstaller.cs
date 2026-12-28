using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using VinaFlash.Application.Common;
using VinaFlash.Mobile.Services.Updates;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>
/// Cài đè APK bằng PackageInstaller. Quyền REQUEST_INSTALL_PACKAGES chỉ có trong bản tải từ web (cờ VF_SELFUPDATE);
/// bản gửi cửa hàng không có cờ nên không có quyền và không đi vào đây.
/// </summary>
public sealed class ApkInstaller : IUpdateInstaller
{
    private static Context Context => global::Android.App.Application.Context;

    internal static TaskCompletionSource<InstallResult>? Waiting { get; private set; }

#if VF_SELFUPDATE
    public bool CanInstall => true;
#else
    public bool CanInstall => false;
#endif

    public string Extension => ".apk";

    public async Task<InstallResult> InstallAsync(string path, string version)
    {
        if (!await Task.Run(() => IsOurs(path, version))) return InstallResult.NotOurs;
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && Context.PackageManager?.CanRequestPackageInstalls() != true) return InstallResult.NeedsPermission;

        Waiting?.TrySetResult(InstallResult.Cancelled);
        var waiting = Waiting = new TaskCompletionSource<InstallResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await Task.Run(() => Commit(path));
        }
        catch (Exception ex) when (ex is Java.Lang.Throwable or IOException)
        {
            global::Android.Util.Log.Warn("VinaFlash", ex.ToString());
            return InstallResult.Failed;
        }

        return await waiting.Task;
    }

    public void OpenPermission()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        var intent = new Intent(Settings.ActionManageUnknownAppSources, global::Android.Net.Uri.Parse("package:" + Context.PackageName));
        intent.AddFlags(ActivityFlags.NewTask);
        Context.StartActivity(intent);
    }

    private static void Commit(string path)
    {
        var installer = Context.PackageManager!.PackageInstaller;
        var options = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
        options.SetAppPackageName(Context.PackageName);
        int id = installer.CreateSession(options);
        try
        {
            using var session = installer.OpenSession(id);
            using (var input = File.OpenRead(path))
            using (var output = session.OpenWrite("vinaflash", 0, input.Length))
            {
                input.CopyTo(output);
                session.Fsync(output);
            }

            var flags = PendingIntentFlags.UpdateCurrent;
            // Hệ thống phải ghi kết quả vào intent này nên nó không được khóa cứng
            if (OperatingSystem.IsAndroidVersionAtLeast(31)) flags |= PendingIntentFlags.Mutable;
            session.Commit(PendingIntent.GetBroadcast(Context, id, new Intent(Context, typeof(InstallReceiver)), flags)!.IntentSender);
        }
        catch
        {
            installer.AbandonSession(id);
            throw;
        }
    }

    /// <summary>Đúng tên gói, đúng chữ ký của bản đang chạy, và mới hơn bản đang chạy.</summary>
    private static bool IsOurs(string path, string version)
    {
#pragma warning disable CA1422, CS0618 // Android mới có hàm khác, hàm này vẫn chạy trên mọi đời máy
        var manager = Context.PackageManager!;
        var fresh = manager.GetPackageArchiveInfo(path, PackageInfoFlags.Signatures);
        var mine = manager.GetPackageInfo(Context.PackageName!, PackageInfoFlags.Signatures);
        if (fresh is null || mine is null || fresh.PackageName != Context.PackageName) return false;
        if (!Signers(fresh).SetEquals(Signers(mine)) || Signers(fresh).Count == 0) return false;
        return fresh.VersionName == version && AppVersion.IsNewer(fresh.VersionName, mine.VersionName) && Code(fresh) >= Code(mine);

        static HashSet<string> Signers(PackageInfo info) => (info.Signatures ?? []).Select(s => s.ToCharsString() ?? "").ToHashSet();
        static long Code(PackageInfo info) => OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
#pragma warning restore CA1422, CS0618
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class InstallReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        var status = (PackageInstallStatus)(intent?.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure) ?? (int)PackageInstallStatus.Failure);
        if (status == PackageInstallStatus.PendingUserAction)
        {
#pragma warning disable CA1422, CS0618
            if (intent!.GetParcelableExtra(Intent.ExtraIntent) is Intent ask)
#pragma warning restore CA1422, CS0618
            {
                ask.AddFlags(ActivityFlags.NewTask);
                context!.StartActivity(ask);
            }

            return;
        }

        global::Android.Util.Log.Info("VinaFlash", $"install {status}: {intent?.GetStringExtra(PackageInstaller.ExtraStatusMessage)}");
        ApkInstaller.Waiting?.TrySetResult(status switch
        {
            PackageInstallStatus.Success => InstallResult.Started,
            PackageInstallStatus.FailureAborted => InstallResult.Cancelled,
            PackageInstallStatus.FailureBlocked => InstallResult.Blocked,
            PackageInstallStatus.FailureStorage => InstallResult.NoSpace,
            PackageInstallStatus.FailureInvalid or PackageInstallStatus.FailureConflict or PackageInstallStatus.FailureIncompatible => InstallResult.Incompatible,
            _ => InstallResult.Failed
        });
    }
}
