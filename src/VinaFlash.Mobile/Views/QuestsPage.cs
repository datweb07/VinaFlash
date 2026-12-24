using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Events;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record QuestsData(
    List<QuestProgressDto> Quests,
    List<FriendsQuestDto> FriendQuests,
    List<SeasonalEventSummaryDto> Events);

/// <summary>Tab Nhiệm vụ. Nguồn nhiệm vụ duy nhất là api/quests.</summary>
public sealed class QuestsPage : VfDataPage<QuestsData>
{
    private bool _claiming;

    public QuestsPage() : base("Nhiệm vụ", AppTab.Quests)
    {
    }

    protected override string CacheName => "quests";

    protected override async Task<Result<QuestsData>> FetchAsync()
    {
        var quests = await Api.GetQuestsAsync();
        if (!quests.IsSuccess || quests.Value is null)
        {
            return Result<QuestsData>.Failure(quests.ErrorCode ?? "ERROR", quests.ErrorMessage ?? "Không tải được nhiệm vụ.");
        }

        // Hai phần phụ: lỗi (chưa đủ tuổi, máy chủ cũ) thì chỉ ẩn phần đó
        var friends = await Api.GetActiveFriendsQuestsAsync();
        var events = await Api.GetActiveSeasonalEventsAsync();
        return Result<QuestsData>.Success(new QuestsData(
            [.. quests.Value],
            [.. friends.Value ?? []],
            [.. events.Value?.ActiveEvents ?? []]));
    }

    protected override IReadOnlyList<Func<View>> Rows(QuestsData data)
    {
        var rows = new List<Func<View>>();
        var monthly = data.Quests.Where(q => q.Period == QuestPeriod.Monthly).ToList();
        if (monthly.Count > 0) rows.Add(() => MonthCard(monthly[0]));

        foreach (var ev in data.Events.Where(e => !e.IsEmergencyDisabled).Take(1))
        {
            rows.Add(() => new EventBadge
            {
                IconSource = "chest_ready.png",
                EventName = ev.Name,
                EndsAtUtc = ev.EndsAtUtc,
                Command = new Command(async () => await Shell.Current.GoToAsync("seasonal-events"))
            });
        }

        rows.Add(() => Styled("Nhiệm vụ bạn bè", "VfHeading"));
        if (data.FriendQuests.Count == 0)
        {
            rows.Add(() => new ListRow
            {
                IconSource = "ic_add_friend.png",
                Title = "Mời bạn cùng làm nhiệm vụ",
                Command = new Command(async () => await Shell.Current.GoToAsync("friend-engagement"))
            });
        }
        else
        {
            foreach (var quest in data.FriendQuests) rows.Add(() => FriendCard(quest));
        }

        AddSection(rows, "Nhiệm vụ hằng ngày", data.Quests.Where(q => q.Period == QuestPeriod.Daily));
        AddSection(rows, "Nhiệm vụ tuần", data.Quests.Where(q => q.Period == QuestPeriod.Weekly));
        AddSection(rows, "Thêm trong tháng", monthly.Skip(1));

        rows.Add(() => new ListRow
        {
            IconSource = "cup_gold.png",
            Title = "Tủ huy hiệu",
            Command = new Command(async () => await Shell.Current.GoToAsync("badges"))
        });
        return rows;
    }

    private void AddSection(List<Func<View>> rows, string title, IEnumerable<QuestProgressDto> quests)
    {
        var list = quests.ToList();
        if (list.Count == 0) return;
        rows.Add(() => Styled(title, "VfHeading"));
        foreach (var quest in list) rows.Add(() => Card(Progress(quest)));
    }

    // Rương sẵn sàng thì chạm thẳng vào rương để nhận, không thêm nút
    private ProgressWithChest Progress(QuestProgressDto quest) => new()
    {
        Title = quest.Title,
        Current = quest.CurrentValue,
        Target = quest.TargetValue,
        IsClaimed = quest.IsClaimed,
        Command = new Command(async () => await ClaimAsync(() => Api.ClaimQuestRewardAsync(quest.QuestId)))
    };

    private View MonthCard(QuestProgressDto quest)
    {
        var today = DateTime.Today;
        int daysLeft = DateTime.DaysInMonth(today.Year, today.Month) - today.Day + 1;
        var card = new Border
        {
            Padding = 16,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 20 },
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    Styled($"NHIỆM VỤ THÁNG {today.Month} · CÒN {daysLeft} NGÀY", "VfLabel"),
                    Card(Progress(quest))
                }
            }
        };
        card.SetDynamicResource(BackgroundColorProperty, "AchievementLight");
        ((Label)((VerticalStackLayout)card.Content).Children[0]).TextColor = ThemeTokenHelper.Get("OnColor");
        return card;
    }

    private View FriendCard(FriendsQuestDto quest)
    {
        var bar = new DualProgressBar
        {
            MyValue = quest.MyXp,
            PartnerValue = quest.PartnerXp,
            Target = quest.TargetXp,
            PartnerName = quest.PartnerDisplayName
        };
        var people = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        people.Add(new AvatarBubble { DisplayName = "Tôi", Size = 40 });
        var title = Styled(quest.Title, "VfBody");
        title.HorizontalTextAlignment = TextAlignment.Center;
        people.Add(title, 1);
        people.Add(new AvatarBubble { DisplayName = quest.PartnerDisplayName, Size = 40 }, 2);

        var views = new List<View>
        {
            people,
            bar,
            Styled($"Bạn {quest.MyXp} XP · {quest.PartnerDisplayName} {quest.PartnerXp} XP", "VfCaption")
        };

        if (quest.IsCompleted && !quest.IsClaimed)
        {
            views.Add(Action("NHẬN THƯỞNG", () => ClaimFriendAsync(quest.QuestId)));
        }
        else if (!quest.IsCompleted)
        {
            var buttons = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
            buttons.Add(Action("NHẮC NHẸ", () => NudgeAsync(quest.PartnerUserId), ComponentTone.Neutral));
            buttons.Add(Action("TẶNG QUÀ", () => Shell.Current.GoToAsync("friend-engagement"), ComponentTone.Accent), 1);
            views.Add(buttons);
        }

        return Card([.. views]);
    }

    private async Task NudgeAsync(Guid friendId)
    {
        var result = await Api.NudgeFriendAsync(friendId);
        await Dialogs.AlertAsync(result.IsSuccess ? "Đã nhắc bạn ấy" : "Chưa nhắc được",
            result.IsSuccess ? result.Value!.Message : result.ErrorMessage ?? "Bạn thử lại sau nhé.");
    }

    private async Task ClaimAsync(Func<Task<Result<ClaimRewardResponseDto>>> claim)
    {
        if (_claiming) return;
        _claiming = true;
        try
        {
            var result = await claim();
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync("Chưa nhận được thưởng", result.ErrorMessage ?? "Bạn thử lại sau nhé.");
                return;
            }

            await CelebrateAsync(result.Value.Wallet, result.Value.CoinsAwarded, result.Value.GemsAwarded, result.Value.Title);
            await ReloadAsync();
        }
        finally
        {
            _claiming = false;
        }
    }

    private async Task ClaimFriendAsync(Guid questId)
    {
        var result = await Api.ClaimFriendsQuestAsync(questId);
        if (!result.IsSuccess || result.Value is null)
        {
            await Dialogs.AlertAsync("Chưa nhận được thưởng", result.ErrorMessage ?? "Bạn thử lại sau nhé.");
            return;
        }

        await CelebrateAsync(result.Value.Wallet, result.Value.CoinsAwarded, result.Value.GemsAwarded, "Nhiệm vụ bạn bè");
        await ReloadAsync();
    }

    private static async Task CelebrateAsync(Application.Economy.WalletDto wallet, int coins, int gems, string title)
    {
        await Service<ILocalWalletRepository>().SaveSnapshotAsync(wallet);
        var rewards = new List<RewardEvent>();
        if (coins > 0)
        {
            rewards.Add(new RewardEvent { Type = RewardEventType.CoinsReceived, Title = $"+{coins} Xu", Subtitle = title, Amount = coins, IconKey = "coin", MergeKey = "claim_coins" });
        }

        if (gems > 0)
        {
            rewards.Add(new RewardEvent { Type = RewardEventType.GemsReceived, Title = $"+{gems} Kim cương", Subtitle = title, Amount = gems, IconKey = "gem", MergeKey = "claim_gems" });
        }

        if (rewards.Count > 0) await Service<IRewardQueue>().EnqueueRangeAsync(rewards);
    }
}
