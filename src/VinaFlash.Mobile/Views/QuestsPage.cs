using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Events;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

public sealed record QuestsData(
    List<QuestProgressDto> Quests,
    List<FriendsQuestDto> FriendQuests,
    List<SeasonalEventSummaryDto> Events);

/// <summary>Tab Nhiệm vụ. Nguồn nhiệm vụ duy nhất là api/quests.</summary>
public sealed class QuestsPage : VfDataPage<QuestsData>
{
    public QuestsPage() : base(AppStrings.TabQuests, AppTab.Quests)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.KhachNhiemVu, AppStrings.KhachNhiemVu2, GuestPeek.Quests(), FlashyMood.Gift);

    protected override string CacheName => "quests";

    protected override PageShape Shape => PageShape.Quests;

    protected override async Task<Result<QuestsData>> FetchAsync()
    {
        var quests = await Api.GetQuestsAsync();
        if (!quests.IsSuccess || quests.Value is null)
        {
            return Result<QuestsData>.Failure(quests.ErrorCode ?? "ERROR", quests.UserMessage(AppStrings.KhongTaiDuocNhiemVu));
        }

        // Hai phần phụ: lỗi (chưa đủ tuổi, máy chủ cũ) thì chỉ ẩn phần đó
        var (friendsTask, eventsTask) = (Api.GetActiveFriendsQuestsAsync(), Api.GetActiveSeasonalEventsAsync());
        await Task.WhenAll(friendsTask, eventsTask);
        var (friends, events) = (friendsTask.Result, eventsTask.Result);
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
                IconSource = VfIcons.Chest,
                EventName = ev.Name,
                EndsAtUtc = ev.EndsAtUtc,
                Command = Safely.Command(async () => await AppShell.Main.GoToAsync("seasonal-events"))
            });
        }

        rows.Add(() => Styled(AppStrings.QuestsFriends, "VfHeading"));
        if (data.FriendQuests.Count == 0)
        {
            rows.Add(() => new ListRow
            {
                IconSource = VfIcons.AddFriend,
                Title = AppStrings.MoiBanCungLamNhiemVu,
                Command = Safely.Command(async () => await AppShell.Main.GoToAsync("friend-engagement"))
            });
        }
        else
        {
            foreach (var quest in data.FriendQuests) rows.Add(() => FriendCard(quest));
        }

        AddSection(rows, AppStrings.NhiemVuHangNgay, data.Quests.Where(q => q.Period == QuestPeriod.Daily));
        AddSection(rows, AppStrings.NhiemVuTuan, data.Quests.Where(q => q.Period == QuestPeriod.Weekly));
        AddSection(rows, AppStrings.ThemTrongThang, monthly.Skip(1));

        rows.Add(() => new ListRow
        {
            IconSource = VfIcons.Badges,
            Title = AppStrings.TuHuyHieu,
            Command = Safely.Command(async () => await AppShell.Main.GoToAsync("badges"))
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
        Command = Safely.Command(async () => await ClaimAsync(Service<IChestLauncher>().OpenQuestAsync(quest.QuestId)))
    };

    private View MonthCard(QuestProgressDto quest)
    {
        var today = DateTime.Today;
        int daysLeft = DateTime.DaysInMonth(today.Year, today.Month) - today.Day + 1;
        var card = new Border
        {
            Padding = 16,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    Styled(string.Format(AppStrings.NhiemVuThangConNgayFormat, today.Month, daysLeft), "VfLabel"),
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
        people.Add(new AvatarBubble { DisplayName = AppStrings.Toi2, Avatar = Service<MyAvatar>().Current, Size = 48 });
        var title = Styled(quest.Title, "VfBody");
        title.HorizontalTextAlignment = TextAlignment.Center;
        people.Add(title, 1);
        people.Add(new AvatarBubble { DisplayName = quest.PartnerDisplayName, UserId = quest.PartnerUserId, Avatar = quest.PartnerAvatar, Size = 48 }, 2);

        var views = new List<View>
        {
            people,
            bar,
            Styled(string.Format(AppStrings.BanXpXpFormat, quest.MyXp, quest.PartnerDisplayName, quest.PartnerXp), "VfCaption")
        };

        if (quest.IsCompleted && !quest.IsClaimed)
        {
            views.Add(Action(AppStrings.NhanThuong, () => ClaimAsync(Service<IChestLauncher>().OpenFriendQuestAsync(quest.QuestId))));
        }
        else if (!quest.IsCompleted)
        {
            var buttons = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
            buttons.Add(Action(AppStrings.NhacNhe, () => NudgeAsync(quest.PartnerUserId), ComponentTone.Neutral));
            buttons.Add(Action(AppStrings.TangQua, () => AppShell.Main.GoToAsync("friend-engagement"), ComponentTone.Accent), 1);
            views.Add(buttons);
        }

        return Card([.. views]);
    }

    private async Task NudgeAsync(Guid friendId)
    {
        var result = await Api.NudgeFriendAsync(friendId);
        if (result.IsSuccess) Cheer(SoundEffect.Message);
        if (result.IsSuccess) Toast(result.Value!.Message);
        else await Dialogs.AlertAsync(AppStrings.ChuaNhacDuoc, result.UserMessage(AppStrings.BanThuLaiSauNhe));
    }

    private async Task ClaimAsync(Task<bool> opening)
    {
        if (await opening) await ReloadAsync();
    }
}
