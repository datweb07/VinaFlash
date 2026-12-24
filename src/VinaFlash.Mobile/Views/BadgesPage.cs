using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record BadgesData(List<Achievement2Dto> Achievements);

/// <summary>Tủ huy hiệu và huân chương, kèm thẻ chia sẻ thành ảnh.</summary>
public sealed class BadgesPage : VfDataPage<BadgesData>
{
    private bool _claiming;

    public BadgesPage() : base(AppStrings.TuHuyHieu, back: true)
    {
    }

    protected override string CacheName => "badges";

    protected override async Task<Result<BadgesData>> FetchAsync()
    {
        var result = await Api.GetAchievementsV2Async();
        return result.IsSuccess && result.Value is not null
            ? Result<BadgesData>.Success(new BadgesData([.. result.Value]))
            : Result<BadgesData>.Failure(result.ErrorCode ?? "ERROR", result.UserMessage(AppStrings.KhongTaiDuocTuHuyHieu));
    }

    protected override IReadOnlyList<Func<View>> Rows(BadgesData data) =>
        data.Achievements.Select(a => (Func<View>)(() => AchievementCard(a))).ToList();

    private static string TierName(Achievement2Dto a) => a.AchievedTier switch
    {
        MedalTier.Diamond => AppStrings.BacKimCuong,
        MedalTier.Gold => AppStrings.BacVang,
        MedalTier.Silver => AppStrings.BacBac,
        MedalTier.Bronze => a.Kind == AchievementKind.Medal ? AppStrings.BacDong : AppStrings.DaMoKhoa,
        _ => AppStrings.ChuaMoKhoa
    };

    /// <summary>Viền theo hạng: đồng, bạc, vàng, kim cương. Chưa mở thì là huy hiệu bạc mờ.</summary>
    public static string MedalImage(MedalTier tier) => tier == MedalTier.None ? "medal_silver.png" : $"medal_{tier.ToString().ToLowerInvariant()}.png";

    private View AchievementCard(Achievement2Dto a)
    {
        var art = Picture(MedalImage(a.AchievedTier), 64);
        art.Opacity = a.IsUnlocked ? 1 : 0.35;
        var views = new List<View>
        {
            Line(art, Column(
                Styled($"{(a.Kind == AchievementKind.Medal ? AppStrings.HuanChuong : AppStrings.HuyHieu)} · {TierName(a)}", "VfLabel"),
                Styled(a.Title, "VfHeading"),
                Styled(a.Description, "VfCaption"))),
            new VfProgressBar
            {
                Progress = a.NextThreshold > 0 ? Math.Clamp((double)a.CurrentValue / a.NextThreshold, 0, 1) : 0,
                Tone = ComponentTone.Accent
            },
            Styled($"{Math.Min(a.CurrentValue, a.NextThreshold)} / {a.NextThreshold}", "VfCaption")
        };
        if (a.CanClaim) views.Add(Action(AppStrings.NhanThuong, () => ClaimAsync(a)));
        if (a.IsUnlocked) views.Add(Action(AppStrings.ChiaSe, () => OpenShare(a), ComponentTone.Neutral));
        return Card([.. views]);
    }

    private Task OpenShare(Achievement2Dto a)
    {
        var card = new SurfaceCard
        {
            Content = new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    Centered(AppStrings.VinaflashThanhTichHocTap, "VfLabel"),
                    new Image { Source = MedalImage(a.AchievedTier), HeightRequest = 120 },
                    Centered(TierName(a), "VfLabel"),
                    Centered(a.Title, "VfTitle"),
                    Centered(a.Description, "VfCaption"),
                    Centered(a.UnlockedAtUtc is { } at ? string.Format(AppStrings.DatNgayFormat, at.ToLocalTime()) : string.Empty, "VfCaption")
                }
            }
        };

        var root = (Grid)Content;
        var overlay = new Grid { ZIndex = 50, Padding = 24 };
        overlay.SetDynamicResource(BackgroundColorProperty, "DialogScrimColor");
        overlay.Add(new VerticalStackLayout
        {
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                card,
                Action(AppStrings.ChiaSeThanhAnh, () => ShareAsync(card)),
                Action(AppStrings.Dong2, () =>
                {
                    root.Remove(overlay);
                    return Task.CompletedTask;
                }, ComponentTone.Neutral)
            }
        });
        root.Add(overlay);
        Grid.SetRowSpan(overlay, 4);
        return Task.CompletedTask;
    }

    private static Label Centered(string text, string style)
    {
        var label = Styled(text, style);
        label.HorizontalTextAlignment = TextAlignment.Center;
        label.HorizontalOptions = LayoutOptions.Center;
        return label;
    }

    private static async Task ShareAsync(View card)
    {
        try
        {
            var capture = await card.CaptureAsync();
            if (capture is null) return;

            string path = Path.Combine(FileSystem.CacheDirectory, $"vinaflash_achievement_{Guid.NewGuid():N}.png");
            await using (var file = File.Create(path))
            {
                await capture.CopyToAsync(file, ScreenshotFormat.Png);
            }

            await Share.Default.RequestAsync(new ShareFileRequest { Title = AppStrings.ChiaSeThanhTichVinaflash, File = new ShareFile(path) });
        }
        catch (Exception ex)
        {
            // Người dùng hủy chia sẻ hoặc nền tảng không hỗ trợ
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private async Task ClaimAsync(Achievement2Dto a)
    {
        if (_claiming) return;
        _claiming = true;
        try
        {
            var result = await Api.ClaimAchievementRewardAsync(a.Id);
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaNhanDuocThuong, result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
                return;
            }

            var claim = result.Value;
            await Service<ILocalWalletRepository>().SaveSnapshotAsync(claim.Wallet);
            var rewards = new List<RewardEvent>();
            if (!claim.IsAlreadyClaimed && a.Kind == AchievementKind.Medal)
            {
                // Xu và kim cương ghi ngay dưới huy hiệu, không bắt bấm qua thêm hai màn nữa
                string loot = claim.CoinsAwarded + claim.GemsAwarded > 0
                    ? string.Format(AppStrings.DaNhanXuKimCuongFormat, claim.CoinsAwarded, claim.GemsAwarded)
                    : AppStrings.DaNhanThuongHuanChuong;
                rewards.Add(RewardEvent.MedalUnlocked(claim.Title, loot, a.AchievedTier));
            }
            else if (claim.CoinsAwarded > 0)
            {
                rewards.Add(new RewardEvent { Type = RewardEventType.CoinsReceived, Title = string.Format(AppStrings.XuFormat, claim.CoinsAwarded), Subtitle = claim.Title, Amount = claim.CoinsAwarded, IconKey = "coin", MergeKey = "claim_coins" });
            }

            if (a.Kind != AchievementKind.Medal && claim.GemsAwarded > 0)
            {
                rewards.Add(new RewardEvent { Type = RewardEventType.GemsReceived, Title = string.Format(AppStrings.KimCuongFormat2, claim.GemsAwarded), Subtitle = claim.Title, Amount = claim.GemsAwarded, IconKey = "gem", MergeKey = "claim_gems" });
            }

            if (rewards.Count > 0) await Service<IRewardQueue>().EnqueueRangeAsync(rewards);
            await ReloadAsync();
        }
        finally
        {
            _claiming = false;
        }
    }
}
