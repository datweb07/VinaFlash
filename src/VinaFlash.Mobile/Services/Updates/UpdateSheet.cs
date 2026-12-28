using VinaFlash.Application.Common;
using VinaFlash.Application.Updates;
using VinaFlash.Infrastructure.Local.Updates;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Updates;

/// <summary>Ruột của bảng cập nhật: có gì mới, tải, cài, và nói rõ khi hỏng. Đóng bảng là dừng tải, phần đã tải vẫn giữ.</summary>
public sealed class UpdateSheet : ContentView, IDisposable
{
    private readonly AppUpdates _updates;
    private readonly LatestAppDto? _answer;
    private readonly AppFileDto? _file;
    private readonly bool _required;
    private readonly VerticalStackLayout _stack = new() { Spacing = DesignTokens.Space12 };
    private CancellationTokenSource? _work;
    private bool _mobileDataAllowed;

    public UpdateSheet(AppUpdates updates, LatestAppDto? answer, AppFileDto? file, bool required)
    {
        (_updates, _answer, _file, _required) = (updates, answer, file, required);
        Content = _stack;
        if (required) Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        Ask();
    }

    public void Dispose()
    {
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
        _work?.Cancel();
    }

    public static Label Line(string text) => Styled(text, "VfBody");

    private static Label Styled(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    private void Show(params View[] views)
    {
        _stack.Clear();
        foreach (var view in views) _stack.Add(view);
    }

    private void Ask()
    {
        var views = new List<View>();
        // Lời người quản trị viết và ghi chú phát hành đều hiện như chữ thường
        if (_required) views.Add(Line(AppStrings.CanCapNhatMoTa));
        if (_answer?.Advice?.MessageVi is { Length: > 0 } message) views.Add(Line(message));
        views.AddRange(UpdateNotes.Lines(_answer?.Advice?.NotesVi).Select(Line));
        views.Add(Styled(AppStrings.BanMoiGiuNguyen, "VfCaption"));
        if (_file is not null) views.Add(Styled(string.Format(AppStrings.BanMoiDungLuongFormat, Megabytes), "VfCaption"));
        if (OperatingSystem.IsWindows() && !_updates.FromMicrosoftStore) views.Add(Styled(AppStrings.CuaHangTuCapNhat, "VfCaption"));
        views.Add(new PrimaryButton { Text = AppStrings.CapNhat, Command = Safely.Command(UpdateAsync) });
        views.Add(Later());
        Show([.. views]);
    }

    private string Megabytes => Math.Max(1, Math.Round((_file?.Size ?? 0) / 1048576.0)).ToString("0");

    /// <summary>Mức bắt buộc không có "Để sau", nhưng mất mạng thì luôn đi tiếp được.</summary>
    private View Later() => _required
        ? new ContentView { IsVisible = false }
        : new OutlinedButton { Text = AppStrings.DeSau, IsTextOnly = true, Command = Safely.Command(_updates.CloseAsync) };

    private async Task UpdateAsync()
    {
        if (_updates.FromMicrosoftStore)
        {
            await FromStoreAsync();
            return;
        }

        if (_file is null)
        {
            if (_required) await _updates.SaveProgressAsync();
            await _updates.OpenPageAsync();
            if (!_required) await _updates.CloseAsync();
            return;
        }

        if (!_mobileDataAllowed && OnMobileData)
        {
            Show(Line(string.Format(AppStrings.DungMangDiDongFormat, Megabytes)),
                new PrimaryButton
                {
                    Text = AppStrings.TaiLuon, Command = Safely.Command(async () =>
                    {
                        _mobileDataAllowed = true;
                        await DownloadAsync(_file);
                    })
                },
                new OutlinedButton { Text = AppStrings.ChoWifi, IsTextOnly = true, Command = Safely.Command(_required ? BackAsync : _updates.CloseAsync) });
            return;
        }

        await DownloadAsync(_file);
    }

    private Task BackAsync()
    {
        Ask();
        return Task.CompletedTask;
    }

    private static bool OnMobileData
    {
        get
        {
            var profiles = Connectivity.Current.ConnectionProfiles.ToList();
            return profiles.Contains(ConnectionProfile.Cellular) && !profiles.Contains(ConnectionProfile.WiFi) && !profiles.Contains(ConnectionProfile.Ethernet);
        }
    }

    private async Task DownloadAsync(AppFileDto file)
    {
        using var work = _work = new CancellationTokenSource();
        var (bar, status, progress) = Meter();
        Show(status, bar, new OutlinedButton { Text = AppStrings.DungTai, IsTextOnly = true, Command = new Command(() => _work?.Cancel()) });

        var (outcome, path) = await _updates.DownloadAsync(file, progress, work.Token);
        _work = null;
        switch (outcome)
        {
            case DownloadOutcome.Ready:
                await InstallAsync(file, path!);
                break;
            case DownloadOutcome.Cancelled:
                Ask();
                break;
            case DownloadOutcome.NoSpace:
                Failed(AppStrings.LoiTaiHetCho);
                break;
            case DownloadOutcome.Damaged:
                Failed(AppStrings.LoiTaiTepHong);
                break;
            default:
                Failed(AppStrings.LoiTaiMatMang);
                break;
        }
    }

    private async Task InstallAsync(AppFileDto file, string path)
    {
        Show(Line(AppStrings.DangLuuTienDo));
        await _updates.SaveProgressAsync();
        Show(Line(AppStrings.DangMoBoCai));
        Finish(await _updates.InstallAsync(file, path, _answer!.Version!));
    }

    private async Task FromStoreAsync()
    {
        Show(Line(AppStrings.DangLuuTienDo));
        await _updates.SaveProgressAsync();
        var (bar, status, progress) = Meter();
        Show(status, bar);
        Finish(await _updates.InstallFromStoreAsync(progress));
    }

    private void Finish(InstallResult result)
    {
        switch (result)
        {
            case InstallResult.Started:
                break; // app sắp được thay
            case InstallResult.Cancelled:
                Ask();
                break;
            case InstallResult.NeedsPermission:
                Show(Line(AppStrings.CanChoPhepCai),
                    new PrimaryButton
                    {
                        Text = AppStrings.MoCaiDatMay, Command = new Command(() =>
                        {
                            _updates.OpenPermission();
                            Ask(); // quay lại bấm Cập nhật thì cài luôn, tệp đã có sẵn
                        })
                    }, Later());
                break;
            case InstallResult.NotOurs:
                _updates.DropFiles();
                Failed(AppStrings.LoiCaiTepLa);
                break;
            case InstallResult.Blocked:
                Failed(AppStrings.LoiCaiBiChan);
                break;
            case InstallResult.NoSpace:
                Failed(AppStrings.LoiTaiHetCho);
                break;
            case InstallResult.Incompatible:
                Failed(AppStrings.LoiCaiKhongHop);
                break;
            default:
                Failed(AppStrings.LoiCaiChung);
                break;
        }
    }

    private void Failed(string reason)
    {
        var views = new List<View> { Line(reason), new PrimaryButton { Text = AppStrings.ThuLai, Command = Safely.Command(UpdateAsync) } };
        if (!_updates.FromMicrosoftStore) views.Add(new OutlinedButton { Text = AppStrings.MoTrangTai, Command = Safely.Command(_updates.OpenPageAsync) });
        views.Add(Later());
        Show([.. views]);
    }

    private static (VfProgressBar Bar, Label Status, IProgress<double> Progress) Meter()
    {
        var bar = new VfProgressBar();
        var status = Line(string.Format(AppStrings.DangTaiFormat, 0));
        int shown = 0;
        return (bar, status, new Progress<double>(value =>
        {
            int percent = (int)(Math.Clamp(value, 0, 1) * 100);
            if (percent == shown) return; // đừng vẽ lại hàng nghìn lần
            shown = percent;
            bar.Progress = value;
            status.Text = percent == 100 ? AppStrings.DangKiemTraTep : string.Format(AppStrings.DangTaiFormat, percent);
        }));
    }

    /// <summary>Đang bắt buộc cập nhật mà mất mạng thì mở khóa ngay để người học đi tiếp.</summary>
    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        if (e.NetworkAccess == NetworkAccess.Internet) return;
        MainThread.BeginInvokeOnMainThread(() => Show(Line(AppStrings.HocTiepLuonDuoc),
            new PrimaryButton { Text = AppStrings.HocTiep2, Command = Safely.Command(_updates.CloseAsync) }));
    }
}
