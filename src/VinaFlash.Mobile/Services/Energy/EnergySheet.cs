using VinaFlash.Application.Common;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Plans;

namespace VinaFlash.Mobile.Services.Energy;

/// <summary>
/// Bảng năng lượng. Hết năng lượng thì nói rõ khi nào đầy lại, và lối miễn phí (ôn tập) to ngang lối trả bằng xu.
/// Không đếm ngược, không trách.
/// </summary>
public static class EnergySheet
{
    private const string IntroKey = "vf_energy_intro";

    public static async Task ShowAsync(bool ranOut = false)
    {
        var client = Service<IEnergyClient>();
        var energy = await client.GetAsync();
        if (!energy.Enabled) return;
        bool signedIn = !string.IsNullOrWhiteSpace(await Service<ITokenStorageService>().GetAccessTokenAsync());

        var jar = new EnergyJar(104) { HorizontalOptions = LayoutOptions.Center };
        var number = Line(string.Empty, "VfTitle");
        var detail = Line(string.Empty, "VfBody");
        void Show(EnergyDto now)
        {
            jar.Show(now);
            number.Text = now.IsUnlimited ? AppStrings.HocKhongGioiHan : string.Format(AppStrings.NangLuongFormat, now.Balance);
            detail.Text = Explain(now);
        }

        Show(energy);
        jar.Ripple();
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { jar, number, detail } };
        if (!energy.IsUnlimited)
        {
            stack.Add(new PrimaryButton
            {
                Text = energy.PracticeRewardsLeft > 0 ? string.Format(AppStrings.OnTapNhanFormat, energy.PracticeReward) : AppStrings.OnTapMienPhi,
                Command = Safely.Command(() => LeaveAsync("//practice"))
            });
            stack.Add(Line(energy.PracticeRewardsLeft > 0
                ? string.Format(AppStrings.OnTapConLuotFormat, energy.PracticeRewardsLeft)
                : AppStrings.OnTapVanGiuChuoi, "VfCaption"));
            if (signedIn && energy.RefillsLeft > 0)
            {
                stack.Add(Refill(CurrencyType.Coin, energy.RefillCoins, AppStrings.LamDayBangXuFormat));
                stack.Add(Refill(CurrencyType.Gem, energy.RefillGems, AppStrings.LamDayBangKimCuongFormat));
            }

            if (signedIn && Service<PlanStore>().Sells)
            {
                stack.Add(new OutlinedButton { Text = AppStrings.XemGoiKhongGioiHan, IsTextOnly = true, Command = Safely.Command(() => LeaveAsync("plans")) });
            }
        }

        await Service<IVfOverlayService>().SheetAsync(ranOut ? AppStrings.HetNangLuong : AppStrings.NangLuong,
            ranOut ? AppStrings.HetNangLuongMoTa : null, stack);

        View Refill(CurrencyType currency, int price, string format)
        {
            // Bấm lại sau khi mất mạng phải dùng đúng mã cũ, không thì trả tiền hai lần
            var key = Guid.NewGuid();
            bool busy = false;
            return new PrimaryButton
            {
                Tone = ComponentTone.Accent,
                Text = string.Format(format, price),
                Command = Safely.Command(async () =>
                {
                    if (busy) return;
                    busy = true;
                    try
                    {
                        var bought = await client.BuyAsync(currency, key);
                        if (bought.Value is not { } now)
                        {
                            Service<IVfOverlayService>().Toast(bought.UserMessage(AppStrings.BanThuLaiSau), ToastTone.Error);
                            return;
                        }

                        Service<ISoundEffectService>().Play(SoundEffect.EnergyFill);
                        Service<IHapticFeedbackService>().Play(HapticEffect.Success);
                        Show(now);
                        _ = Service<IHomeSnapshotService>().RefreshAsync(force: true);
                        var wallet = Service<IApiClient>().GetWalletAsync();
                        await Task.Delay((int)MotionTokens.Progress + 400);
                        await Service<IVfOverlayService>().CloseSheetAsync();
                        // Số xu trên thanh đầu trang phải trừ ngay, không đợi lần mở trang sau
                        if ((await wallet).Value is { } left) await Service<ILocalWalletRepository>().SaveSnapshotAsync(left);
                    }
                    finally
                    {
                        busy = false;
                    }
                })
            };
        }
    }

    /// <summary>Một lần duy nhất cho mỗi máy: nói năng lượng là gì và tuần này học thoải mái.</summary>
    public static async Task IntroduceAsync()
    {
        if (Preferences.Default.Get(IntroKey, false)) return;
        var energy = await Service<IEnergyClient>().GetAsync();
        if (!energy.Enabled) return;
        Preferences.Default.Set(IntroKey, true);

        var jar = new EnergyJar(104) { HorizontalOptions = LayoutOptions.Center };
        jar.Show(energy);
        jar.Ripple();
        var stack = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children = { jar, Line(string.Format(AppStrings.NangLuongLaGiFormat, energy.LessonCost, energy.Max), "VfBody") }
        };
        if (energy is { IsUnlimited: true, UnlimitedUntilUtc: { } until })
        {
            stack.Add(Line(string.Format(AppStrings.HocThoaiMaiDenFormat, until.ToLocalTime().ToString("HH:mm, dd/MM")), "VfHeading"));
        }

        stack.Add(Line(AppStrings.NangLuongLoiHua, "VfCaption"));
        stack.Add(new PrimaryButton { Text = AppStrings.DaHieu, Command = Safely.Command(() => Service<IVfOverlayService>().CloseSheetAsync()) });
        await Service<IVfOverlayService>().SheetAsync(AppStrings.NangLuongGioiThieu, null, stack);
    }

    /// <summary>Đọc cho trình đọc màn hình và ghi dưới bình.</summary>
    public static string Explain(EnergyDto energy)
    {
        if (energy.IsUnlimited)
        {
            string until = energy.UnlimitedUntilUtc is { } end ? string.Format(AppStrings.DenHetNgayFormat, end.ToLocalTime().ToString("HH:mm, dd/MM/yyyy")) : string.Empty;
            return energy.Unlimited == UnlimitedReason.Plan ? $"{AppStrings.GoiChoHocThoaiMai} {until}".Trim() : $"{AppStrings.TuanLamQuen} {until}".Trim();
        }

        string cost = string.Format(AppStrings.MoiBaiMoiTonFormat, energy.LessonCost);
        if (energy.Balance >= energy.Max) return $"{cost} {AppStrings.BinhDangDay}";
        var refill = energy.NextRefillAtUtc.ToLocalTime();
        string when = refill.Date == DateTime.Now.Date ? refill.ToString("HH:mm") : string.Format(AppStrings.GioNgayMaiFormat, refill.ToString("HH:mm"));
        return $"{cost} {string.Format(AppStrings.DayLaiLucFormat, when)}";
    }

    private static async Task LeaveAsync(string route)
    {
        await Service<IVfOverlayService>().CloseSheetAsync();
        await AppShell.Main.GoToAsync(route);
    }

    private static Label Line(string text, string style)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(VisualElement.StyleProperty, style);
        return label;
    }

    private static T Service<T>() where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();
}

/// <summary>Hỏi trước khi thoát bài: hai lựa chọn ngang nhau, nói rõ năng lượng có được trả lại không.</summary>
public static class LeaveLessonSheet
{
    public static async Task<bool> AskAsync(string note)
    {
        var overlays = IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>();
        bool leave = false;
        var stack = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children =
            {
                new FlashyView(96, FlashyMood.Wave) { HorizontalOptions = LayoutOptions.Center },
                new PrimaryButton { Text = AppStrings.HocTiep, Command = Safely.Command(() => overlays.CloseSheetAsync()) },
                new PrimaryButton
                {
                    Text = AppStrings.ThoatBai, Tone = ComponentTone.Accent,
                    Command = Safely.Command(async () =>
                    {
                        leave = true;
                        await overlays.CloseSheetAsync();
                    })
                }
            }
        };
        await overlays.SheetAsync(AppStrings.NghiMotLat, note, stack);
        return leave;
    }
}
