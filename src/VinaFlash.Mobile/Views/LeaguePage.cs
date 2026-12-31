using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

/// <summary>Tab Giải đấu: danh sách phẳng, vạch thăng và xuống hạng, hàng của tôi ghim đáy khi bị cuộn khuất.</summary>
public sealed class LeaguePage : VfDataPage<LeagueOverviewDto>
{
    private View? _pinned;
    private CollectionView? _list;
    private int _myRow = -1;
    private bool _fresh;
    private Guid? _shown;
    private bool _showing;

    public LeaguePage() : base(AppStrings.TabLeague, AppTab.League)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.KhachGiaiDau, AppStrings.KhachGiaiDau2, GuestPeek.League(), FlashyMood.Cup);

    protected override string CacheName => "league";

    protected override PageShape Shape => PageShape.League;

    protected override async Task<Result<LeagueOverviewDto>> FetchAsync()
    {
        var result = await Api.GetMyLeagueOverviewAsync();
        _fresh = result.IsSuccess; // bản lưu cũ có thể còn phần thưởng đã nhận rồi
        return result;
    }

    protected override IReadOnlyList<Func<View>> Rows(LeagueOverviewDto data)
    {
        _myRow = -1;
        var rows = new List<Func<View>> { () => Header(data) };
        if (data.PendingReward is { } reward)
        {
            rows.Add(() => Card(Styled(AppStrings.KetQuaTuanTruoc, "VfHeading"), Action(AppStrings.XemKetQua, () => ShowResultAsync(reward), ComponentTone.Accent)));
        }

        // Chưa có XP tuần này thì chưa tính là tham gia. Không chèn người chơi giả vào bảng.
        if (data.MyWeeklyXp <= 0)
        {
            rows.Add(() => Card(
                Styled(AppStrings.Hoc1BaiDeVaoGiai, "VfHeading"),
                Action(AppStrings.DiHoc, () => AppShell.Main.GoToAsync("//learn"))));
            return rows;
        }

        string previous = string.Empty;
        foreach (var entry in data.Standings)
        {
            if (entry.Zone == "Demotion" && previous != "Demotion") rows.Add(() => Divider(AppStrings.KhuVucXuongHang, "ButtonDangerFace"));
            if (entry.IsCurrentUser) _myRow = rows.Count;
            rows.Add(() => Standing(entry));

            int index = data.Standings.ToList().IndexOf(entry);
            bool lastPromoted = entry.Zone == "Promotion" &&
                                (index + 1 >= data.Standings.Count || data.Standings[index + 1].Zone != "Promotion");
            if (lastPromoted) rows.Add(() => Divider(AppStrings.KhuVucThangHang, "PrimaryShadowLight"));
            previous = entry.Zone;
        }

        if (data.Standings.Count == 1)
        {
            rows.Add(() => Card(
                Styled(AppStrings.BanLaNguoiDauTien, "VfHeading"),
                Styled(AppStrings.BanLaNguoiDauTienGiaiThich, "VfCaption"),
                Action(AppStrings.MoiBanCungHoc, () => AppShell.Main.GoToAsync("invite"), ComponentTone.Accent)));
        }

        return rows;
    }

    protected override void Undecorate(Grid root)
    {
        if (_pinned is not null) root.Remove(_pinned);
        _pinned = null;
    }

    protected override void Decorate(LeagueOverviewDto data, Grid root, CollectionView list)
    {
        Undecorate(root);
        if (_list != list)
        {
            _list = list;
            list.Scrolled += (_, e) =>
            {
                if (_pinned is not null) _pinned.IsVisible = _myRow < e.FirstVisibleItemIndex || _myRow > e.LastVisibleItemIndex;
            };
        }

        var mine = data.Standings.FirstOrDefault(s => s.IsCurrentUser);
        if (mine is not null && _myRow >= 0)
        {
            _pinned = new ContentView
            {
                Content = Standing(mine),
                Padding = new Thickness(20, 0, 20, 112),
                VerticalOptions = LayoutOptions.End,
                IsVisible = _myRow > 7
            };
            root.Add(_pinned, 0, 3);
        }

        // Máy chủ vừa xác nhận có kết quả tuần: tự mở một lần, sau đó mở lại bằng nút trên bảng
        if (_fresh && data.PendingReward is { } reward && _shown != reward.LeagueMemberId)
        {
            _shown = reward.LeagueMemberId;
            Dispatcher.Dispatch(() => Safely.Run(() => ShowResultAsync(reward)));
        }
    }

    private static string CupOf(LeagueTier tier) => $"cup_{tier.ToString().ToLowerInvariant()}.png";

    private View Header(LeagueOverviewDto data)
    {
        var cup = Picture(CupOf(data.Tier), 112);
        cup.HorizontalOptions = LayoutOptions.Center;
        var name = Styled(data.TierNameVi, "VfTitle");
        name.HorizontalOptions = LayoutOptions.Center;
        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Children = { cup, name, new CountdownLabel { EndsAtUtc = data.EndsAtUtc, HorizontalOptions = LayoutOptions.Center } }
        };
        if (data.IsMyAccountDisqualified)
        {
            var note = Styled(AppStrings.TaiKhoanDangBiTamLoai, "VfCaption");
            note.HorizontalOptions = LayoutOptions.Center;
            stack.Add(note);
        }

        return stack;
    }

    private static View Divider(string text, string color)
    {
        var label = Styled(text, "VfLabel");
        label.HorizontalOptions = LayoutOptions.Center;
        label.TextColor = ThemeTokenHelper.Get(color);
        return label;
    }

    private static View Standing(LeagueStandingEntryDto entry)
    {
        var rank = Styled(entry.Rank > 0 ? entry.Rank.ToString() : "-", "VfHeading");
        rank.WidthRequest = 32;
        var left = new HorizontalStackLayout { Spacing = 8, Children = { rank, new AvatarBubble { DisplayName = entry.DisplayName, UserId = entry.UserId, Avatar = entry.Avatar ?? (entry.IsCurrentUser ? IPlatformApplication.Current!.Services.GetRequiredService<MyAvatar>().Current : null), Size = 48 } } };
        var row = new Border
        {
            Padding = new Thickness(12, 4),
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusSmall },
            Content = Line(left, Styled(entry.DisplayName, "VfBody"), Styled($"{entry.WeeklyXp} XP", "VfLabel"))
        };
        row.BackgroundColor = entry.IsCurrentUser ? ThemeTokenHelper.Themed("SurfaceElevated") : ThemeTokenHelper.Themed("Canvas");
        SemanticProperties.SetDescription(row, string.Format(AppStrings.HangXpFormat, entry.Rank, entry.DisplayName, entry.WeeklyXp));
        return row;
    }

    private async Task ShowResultAsync(PendingLeagueRewardDto reward)
    {
        if (_showing) return;
        _showing = true;
        try
        {
            bool claimed = await Service<ICeremonyLauncher>().ShowLeagueAsync(reward, async () =>
            {
                var result = await Api.ClaimLeagueRewardAsync(reward.LeagueMemberId);
                if (!result.IsSuccess || result.Value is null) return result.UserMessage(AppStrings.KiemTraKetNoiRoiThu);
                await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
                return null;
            });
            if (!claimed) return;
            if (reward.RewardCoins + reward.RewardGems > 0) Toast(string.Format(AppStrings.DaNhanXuKimCuongFormat, reward.RewardCoins, reward.RewardGems));
            await ReloadAsync();
        }
        finally
        {
            _showing = false;
        }
    }
}
