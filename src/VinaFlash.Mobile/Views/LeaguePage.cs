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

    public LeaguePage() : base("Giải đấu", AppTab.League)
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
                Styled("Học 1 bài để vào giải tuần này", "VfHeading"),
                Action("ĐI HỌC", () => Shell.Current.GoToAsync("//learn"))));
            return rows;
        }

        string previous = string.Empty;
        foreach (var entry in data.Standings)
        {
            if (entry.Zone == "Demotion" && previous != "Demotion") rows.Add(() => Divider("KHU VỰC XUỐNG HẠNG", "ButtonDangerFace"));
            if (entry.IsCurrentUser) _myRow = rows.Count;
            rows.Add(() => Standing(entry));

            int index = data.Standings.ToList().IndexOf(entry);
            bool lastPromoted = entry.Zone == "Promotion" &&
                                (index + 1 >= data.Standings.Count || data.Standings[index + 1].Zone != "Promotion");
            if (lastPromoted) rows.Add(() => Divider("KHU VỰC THĂNG HẠNG", "PrimaryShadowLight"));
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
            var note = Styled("Tài khoản đang bị tạm loại khỏi giải tuần này.", "VfCaption");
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
        SemanticProperties.SetDescription(row, $"Hạng {entry.Rank}, {entry.DisplayName}, {entry.WeeklyXp} XP");
        return row;
    }

    private View WeekResult(PendingLeagueRewardDto reward)
    {
        string headline = reward.Outcome switch
        {
            LeagueOutcome.Promoted => "Bạn đã thăng hạng!",
            LeagueOutcome.Demoted => "Tuần này bạn xuống hạng",
            _ => "Bạn đã giữ hạng"
        };
        var cup = Picture(CupOf(reward.NextTier), 160);
        var title = Styled(headline, "VfTitle");
        var detail = Styled($"Về đích hạng {reward.FinalRank} · +{reward.RewardCoins} xu · +{reward.RewardGems} kim cương", "VfBody");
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
                    Children = { cup, title, detail, Action("NHẬN THƯỞNG", () => ClaimAsync(reward)) }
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
                await Dialogs.AlertAsync("Chưa nhận được thưởng", result.ErrorMessage ?? "Kiểm tra kết nối rồi thử lại nhé.");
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
