using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

/// <summary>Tab Giải đấu: danh sách phẳng, vạch thăng và xuống hạng, hàng của tôi ghim đáy khi bị cuộn khuất.</summary>
public sealed class LeaguePage : VfDataPage<LeagueOverviewDto>
{
    private View? _pinned;
    private View? _result;
    private CollectionView? _list;
    private int _myRow = -1;
    private bool _claiming;

    public LeaguePage() : base(AppStrings.TabLeague, AppTab.League)
    {
    }

    protected override string CacheName => "league";

    protected override Task<Result<LeagueOverviewDto>> FetchAsync() => Api.GetMyLeagueOverviewAsync();

    protected override IReadOnlyList<Func<View>> Rows(LeagueOverviewDto data)
    {
        _myRow = -1;
        var rows = new List<Func<View>> { () => Header(data) };

        // Chưa có XP tuần này thì chưa tính là tham gia. Không chèn người chơi giả vào bảng.
        if (data.MyWeeklyXp <= 0)
        {
            rows.Add(() => Card(
                Styled(AppStrings.Hoc1BaiDeVaoGiai, "VfHeading"),
                Action(AppStrings.DiHoc, () => Shell.Current.GoToAsync("//learn"))));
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

        return rows;
    }

    protected override void Decorate(LeagueOverviewDto data, Grid root, CollectionView list)
    {
        if (_pinned is not null) root.Remove(_pinned);
        if (_result is not null) root.Remove(_result);
        _pinned = _result = null;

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

        if (data.PendingReward is { } reward)
        {
            _result = WeekResult(reward);
            root.Add(_result);
            Grid.SetRowSpan(_result, 4);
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
        var left = new HorizontalStackLayout { Spacing = 8, Children = { rank, new AvatarBubble { DisplayName = entry.DisplayName, Size = 40 } } };
        var row = new Border
        {
            Padding = new Thickness(12, 4),
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = Line(left, Styled(entry.DisplayName, "VfBody"), Styled($"{entry.WeeklyXp} XP", "VfLabel"))
        };
        row.BackgroundColor = entry.IsCurrentUser ? ThemeTokenHelper.Themed("SurfaceElevated") : ThemeTokenHelper.Themed("Canvas");
        SemanticProperties.SetDescription(row, string.Format(AppStrings.HangXpFormat, entry.Rank, entry.DisplayName, entry.WeeklyXp));
        return row;
    }

    private View WeekResult(PendingLeagueRewardDto reward)
    {
        string headline = reward.Outcome switch
        {
            LeagueOutcome.Promoted => AppStrings.BanDaThangHang,
            LeagueOutcome.Demoted => AppStrings.TuanNayBanXuongHang,
            _ => AppStrings.BanDaGiuHang
        };
        var cup = Picture(CupOf(reward.NextTier), 160);
        var title = Styled(headline, "VfTitle");
        var detail = Styled(string.Format(AppStrings.VeDichHangXuKimCuongFormat, reward.FinalRank, reward.RewardCoins, reward.RewardGems), "VfBody");
        foreach (var view in new View[] { cup, title, detail }) view.HorizontalOptions = LayoutOptions.Center;

        var page = new Grid
        {
            Padding = 32,
            ZIndex = 50,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 16,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { cup, title, detail, Action(AppStrings.NhanThuong, () => ClaimAsync(reward)) }
                }
            }
        };
        page.BackgroundColor = ThemeTokenHelper.Themed("Canvas");
        return page;
    }

    private async Task ClaimAsync(PendingLeagueRewardDto reward)
    {
        if (_claiming) return;
        _claiming = true;
        try
        {
            var result = await Api.ClaimLeagueRewardAsync(reward.LeagueMemberId);
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaNhanDuocThuong, result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
                return;
            }

            await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
            if (_result is not null) _result.IsVisible = false;
            await ReloadAsync();
        }
        finally
        {
            _claiming = false;
        }
    }
}
