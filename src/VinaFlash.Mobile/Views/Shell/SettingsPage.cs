using VinaFlash.Application.DTOs;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.Services.Updates;

namespace VinaFlash.Mobile.Views;

/// <summary>Cài đặt, mở từ bánh răng trong Hồ sơ.</summary>
public sealed class SettingsPage : VfPage
{
    private const string TimeZone = "Asia/Ho_Chi_Minh";
    private readonly Label _updateResult = Styled(string.Empty, "VfCaption");
    private ListRow? _updateRow;
    private bool _checking;
    private int _versionTaps;

    public SettingsPage() : base(AppStrings.Settings, back: true)
    {
    }

    private readonly Label _syncTime = Styled(string.Empty, "VfCaption");
    private (string? Email, bool SignedIn, int Goal, int Unread, bool Silent, bool Speaking)? _shown;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Service<AppUpdates>().Changed -= ShowUpdateDot;
        Service<AppUpdates>().Changed += ShowUpdateDot;
        ShowUpdateDot();
        Safely.Run(() => BuildAsync());
    }

    private async Task BuildAsync()
    {
        var tokens = Service<ITokenStorageService>();
        var preferences = Service<IAppPreferencesService>();
        var learning = Service<ILocalLearningRepository>();
        var stats = await learning.GetProfileStatsAsync();
        var user = await tokens.GetCachedUserAsync();
        bool signedIn = user is not null && !string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync());
        var reminder = Service<IDailyReminderService>();

        int unread = signedIn ? (await Service<IHomeSnapshotService>().GetCachedAsync())?.UnreadNotifications ?? 0 : 0;
        bool silent = Service<ISoundEffectService>().IsDeviceSilent;

        // Từ trang con quay lại mà không có gì đổi thì giữ nguyên trang, nếu không chỗ đang cuộn sẽ nhảy về đầu
        var shown = (user?.Email, signedIn, stats.DailyGoalXp, unread, silent, preferences.SpeakingEnabled);
        if (_shown == shown)
        {
            ShowSyncTime();
            return;
        }

        _shown = null; // đang dựng dở thì chưa tính là đã hiện
        Body.Clear();

        Body.Add(new SectionHeader { Title = AppStrings.SectionAccount });
        Body.Add(signedIn ? Styled(user!.Email, "VfBody") : Row(VfIcons.Guest, AppStrings.SignIn, "auth"));
        if (signedIn)
        {
            Body.Add(_syncTime);
            ShowSyncTime();
        }

        Body.Add(new SectionHeader { Title = AppStrings.SectionLearning });
        Body.Add(Styled(AppStrings.DailyGoal, "VfHeading"));
        var goals = new Grid { ColumnSpacing = 8 };
        foreach (var (goal, index) in new[] { 10, 20, 30, 50 }.Select((g, i) => (g, i)))
        {
            goals.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var choice = new OutlinedButton
            {
                Text = string.Format(AppStrings.GoalXp, goal),
                IsCompact = true,
                Command = Safely.Command(async () =>
                {
                    await learning.UpdatePreferencesLocallyAsync(goal, TimeZone);
                    Service<IAutoSyncCoordinator>().ScheduleSync();
                    await BuildAsync();
                })
            };
            choice.Pick(goal == stats.DailyGoalXp);
            goals.Add(choice, index);
        }

        Body.Add(goals);
        Toggle(AppStrings.LuyenNoiBangMicro, preferences.SpeakingEnabled, async enabled =>
        {
            preferences.SpeakingEnabled = enabled;
            if (!signedIn) return;
            var saved = await Service<IApiClient>().UpdateLearningPreferencesAsync(
                new UpdateLearningPreferencesRequest(stats.DailyGoalXp, TimeZone, enabled));
            if (!saved.IsSuccess)
            {
                await Service<IVfDialogService>().AlertAsync(AppStrings.ChuaLuuDuoc,
                    AppStrings.NhiemVuHangNgaySeCap);
            }
        });

        Body.Add(new SectionHeader { Title = AppStrings.Notifications });
        Body.Add(Row(VfIcons.Reminder, AppStrings.NotificationRow, "notifications", unread));

        Body.Add(new SectionHeader { Title = AppStrings.SectionSoundDisplay });
        var app = Microsoft.Maui.Controls.Application.Current!;
        Toggle(AppStrings.Sound, preferences.SoundEnabled, v =>
        {
            preferences.SoundEnabled = v;
            Service<ISoundEffectService>().Play(SoundEffect.Correct);
        });
        if (silent) Body.Add(Styled(AppStrings.MayDangImLang, "VfCaption"));
        ReadingVoice(preferences);
        if (ThisDevice.CanVibrate) Toggle(AppStrings.Haptic, preferences.HapticEnabled, v =>
        {
            preferences.HapticEnabled = v;
            Service<IHapticFeedbackService>().Play(HapticEffect.Milestone);
        });
        Toggle(AppStrings.DarkMode, app.RequestedTheme == AppTheme.Dark, v =>
        {
            preferences.DarkModeOverride = v;
            app.UserAppTheme = v ? AppTheme.Dark : AppTheme.Light;
        });
        Toggle(AppStrings.ReduceMotion, preferences.ReduceMotionEnabled, v => preferences.ReduceMotionEnabled = v);
        Toggle(AppStrings.ManSuKienSauBai, preferences.ShowEventResults, v => preferences.ShowEventResults = v);
        Toggle(AppStrings.HighContrast, preferences.HighContrastEnabled, v =>
        {
            preferences.HighContrastEnabled = v;
            DesignTheme.SetHighContrast(v);
        });

        Body.Add(new SectionHeader { Title = AppStrings.SectionPrivacy });
        Body.Add(Row(VfIcons.ProfileVisibility, AppStrings.ProfileVisibilityRow, "friends?tab=privacy"));
        Body.Add(Row(VfIcons.Privacy, AppStrings.PrivacyRow, "privacy-compliance"));
        if (signedIn)
        {
            Body.Add(Row(VfIcons.Password, AppStrings.DoiMatKhau2, "password?mode=change"));
            Body.Add(new OutlinedButton
            {
                Text = AppStrings.DangXuatMoiThietBi, IsTextOnly = true, Tone = ComponentTone.Error,
                Command = Safely.Command(async () => await SignOutEverywhereAsync())
            });
        }

        // Lấy địa chỉ web từ máy chủ; chưa cấu hình hoặc mất mạng thì không hiện liên kết chết
        var web = (await Service<IApiClient>().GetAuthFeaturesAsync()).Value?.WebUrl;
        if (web is not null)
        {
            Body.Add(LinkButton(AppStrings.ChinhSachQuyenRiengTuWeb, $"{web}/privacy"));
            Body.Add(LinkButton(AppStrings.TrangYeuCauXoaTaiKhoan, $"{web}/delete-account"));
        }

        Body.Add(new SectionHeader { Title = AppStrings.SectionAbout });
        if (web is not null) Body.Add(LinkButton(AppStrings.GuiGopY, $"{web}/feedback"));
        Body.Add(Row(VfIcons.Licenses, AppStrings.GiayPhepNguonMo, "licenses"));
        AddVersion();

        if (signedIn)
        {
            Body.Add(new PrimaryButton { Text = AppStrings.SignOut, Tone = ComponentTone.Error, Command = Safely.Command(async () => await SignOutAsync()) });
        }

        // Chưa lấy được địa chỉ web thì lần sau dựng lại để có đủ liên kết
        if (web is not null) _shown = shown;
    }

    private void AddVersion()
    {
        Body.Add(new SectionHeader { Title = AppStrings.PhienBan });
        var version = Styled(string.Format(AppStrings.Version, AppUpdates.Current), "VfCaption");
        version.MinimumHeightRequest = 48;
        Body.Add(VfComponent.Touchable(version, version.Text, async () => await OnVersionTappedAsync()));
        if (!AppUpdates.CanCheck) return;
        _updateRow = new ListRow { IconSource = VfIcons.AppUpdate, Title = AppStrings.KiemTraBanMoi, Command = Safely.Command(CheckUpdateAsync) };
        Body.Add(_updateRow);
        _updateResult.IsVisible = false;
        Body.Add(_updateResult);
        ShowUpdateDot();
    }

    private void ShowUpdateDot()
    {
        if (_updateRow is not null) _updateRow.BadgeCount = Service<AppUpdates>().HasUpdate ? 1 : 0;
    }

    /// <summary>Người dùng tự hỏi thì phải có câu trả lời rõ ràng, kể cả khi mất mạng.</summary>
    private async Task CheckUpdateAsync()
    {
        if (_checking) return;
        _checking = true;
        try
        {
            var updates = Service<AppUpdates>();
            _updateResult.Text = AppStrings.DangKiemTra;
            _updateResult.IsVisible = true;
            bool asked = await updates.RefreshAsync();
            _updateResult.Text = updates.HasUpdate ? AppStrings.CoBanMoiCuaHang
                : !asked ? AppStrings.KhongKiemTraDuoc
                : updates.IsStoreManaged ? AppStrings.BanNayDoCuaHang
                : AppStrings.DangDungBanMoiNhat;
            SemanticScreenReader.Default.Announce(_updateResult.Text);
            await updates.OfferNowAsync();
        }
        finally
        {
            _checking = false;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Service<AppUpdates>().Changed -= ShowUpdateDot;
    }

    private void ShowSyncTime()
    {
        var synced = Service<ISyncService>().LastSyncedAtUtc;
        _syncTime.IsVisible = synced is not null;
        if (synced is { } at) _syncTime.Text = string.Format(AppStrings.UpdatedAt, at.ToLocalTime().ToString("HH:mm"));
    }

    /// <summary>Chọn xong nghe thử ngay một câu bằng giọng vừa chọn.</summary>
    private void ReadingVoice(IAppPreferencesService preferences)
    {
        const string sample = "Good night and sleep well.";
        Body.Add(Styled(AppStrings.GiongDoc, "VfHeading"));
        var row = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        var choices = new List<(OutlinedButton Button, bool Natural)>();
        foreach (var (text, natural) in new[] { (AppStrings.GiongTuNhien, true), (AppStrings.GiongCuaMay, false) })
        {
            var button = new OutlinedButton
            {
                Text = text, IsCompact = true,
                Command = Safely.Command(async () =>
                {
                    preferences.NaturalVoice = natural;
                    Mark();
                    await Service<ITextToSpeechService>().SpeakAsync(sample);
                })
            };
            row.Add(button, choices.Count);
            choices.Add((button, natural));
        }

        Mark();
        Body.Add(row);
        Body.Add(Styled(AppStrings.GiongDocMoTa, "VfCaption"));

        void Mark() => choices.ForEach(c => c.Button.Pick(c.Natural == preferences.NaturalVoice));
    }

    private void Toggle(string title, bool value, Func<bool, Task> changed) => Toggle(title, value, on => Safely.Run(() => changed(on)));

    private void Toggle(string title, bool value, Action<bool> changed)
    {
        var toggle = new VfToggleSwitch { Label = title, IsToggled = value, VerticalOptions = LayoutOptions.Center };
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == VfToggleSwitch.IsToggledProperty.PropertyName) changed(toggle.IsToggled);
        };

        var row = new Grid { MinimumHeightRequest = 56, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 12 };
        var label = Styled(title, "VfHeading");
        label.VerticalOptions = LayoutOptions.Center;
        row.Add(label);
        row.Add(toggle, 1);
        Body.Add(row);
    }

    /// <summary>Công cụ phát triển: chạm 7 lần vào số phiên bản, chỉ có ở bản debug.</summary>
    private async Task OnVersionTappedAsync()
    {
        if (++_versionTaps < 7) return;
        _versionTaps = 0;
#if DEBUG || VF_LAB
        await Task.CompletedTask;
        Go("effects-lab");
#else
        await Task.CompletedTask;
#endif
    }

    private static OutlinedButton LinkButton(string text, string url) => new()
    {
        Text = text, IsTextOnly = true, Tone = ComponentTone.Accent,
        Command = Safely.Command(async () => await Launcher.Default.OpenAsync(url))
    };

    private async Task SignOutEverywhereAsync()
    {
        var dialogs = Service<IVfDialogService>();
        if (!await dialogs.ConfirmAsync(AppStrings.DangXuatMoiThietBi2,
                AppStrings.MoiDienThoaiVaMayTinh,
                AppStrings.DangXuatTatCa, AppStrings.Cancel, isDanger: true))
        {
            return;
        }

        var result = await Service<IApiClient>().LogoutEverywhereAsync();
        if (!result.IsSuccess)
        {
            await dialogs.AlertAsync(AppStrings.ChuaDangXuatDuoc, AppStrings.KiemTraKetNoiMangRoi);
            return;
        }

        await Service<ITokenStorageService>().ClearSessionAsync();
        await Service<IHomeSnapshotService>().ClearAsync();
        await Service<VinaFlash.Application.Energy.IEnergyClient>().SignOutAsync();
        Service<Services.Plans.PlanStore>().SignOut();
        await BuildAsync();
    }

    private async Task SignOutAsync()
    {
        if (!await Service<IVfDialogService>().ConfirmAsync(
                AppStrings.SignOutQuestion, AppStrings.SignOutDetail, AppStrings.SignOut, AppStrings.Cancel, isDanger: true))
        {
            return;
        }

        var tokens = Service<ITokenStorageService>();
        try
        {
            var refresh = await tokens.GetRefreshTokenAsync();
            if (!string.IsNullOrWhiteSpace(refresh)) await Service<IApiClient>().LogoutAsync(refresh);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        await tokens.ClearSessionAsync();
        await Service<IHomeSnapshotService>().ClearAsync();
        await Service<VinaFlash.Application.Energy.IEnergyClient>().SignOutAsync();
        Service<Services.Plans.PlanStore>().SignOut();
        await BuildAsync();
    }
}
