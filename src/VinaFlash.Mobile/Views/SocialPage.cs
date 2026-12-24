using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using VinaFlash.Application.Feed;
using VinaFlash.Application.League;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record SocialData(
    List<FriendStreakDto> Streaks,
    List<GiftInboxItemDto> Gifts,
    int Requests,
    List<FeedItemDto> Feed,
    string? NextCursor,
    List<FriendSuggestionDto> Suggestions,
    List<ScopedLeaderboardEntryDto> Board);

/// <summary>Tab Bạn bè: chuỗi học chung, quà chờ mở, bảng tin phẳng, gợi ý kết bạn, bảng bạn bè.</summary>
public sealed class SocialPage : VfDataPage<SocialData>
{
    private SocialData? _data;
    private bool _busy;

    public SocialPage() : base(AppStrings.TabSocial, AppTab.Social, trailing: HeaderButtons())
    {
    }

    protected override string CacheName => "social";

    private static View HeaderButtons() => new HorizontalStackLayout
    {
        Children =
        {
            new VfIconButton { IconSource = "ic_bell.png", Description = AppStrings.Notifications, Command = new Command(async () => await Shell.Current.GoToAsync("notifications")) },
            new VfIconButton { IconSource = "ic_add_friend.png", Description = AppStrings.AddFriend, Command = new Command(async () => await Shell.Current.GoToAsync("friends")) }
        }
    };

    protected override async Task<Result<SocialData>> FetchAsync()
    {
        var feed = await Api.GetFeedAsync();
        if (!feed.IsSuccess || feed.Value is null)
        {
            return Result<SocialData>.Failure(feed.ErrorCode ?? "ERROR", feed.UserMessage(AppStrings.KhongTaiDuocBangTin));
        }

        // Các phần còn lại lỗi thì chỉ ẩn phần đó
        var streaks = await Api.GetFriendStreaksAsync();
        var gifts = await Api.GetGiftInboxAsync();
        var requests = await Api.GetPendingFriendRequestsAsync();
        var suggestions = await Api.GetFriendSuggestionsAsync();
        var board = await Api.GetScopedLeaderboardAsync(LeaderboardScope.Friends, 5);

        return Result<SocialData>.Success(new SocialData(
            [.. streaks.Value ?? []],
            [.. (gifts.Value ?? []).Where(g => g.Status == GiftStatus.Pending)],
            requests.Value?.Count(r => r.IsIncoming) ?? 0,
            [.. feed.Value.Items],
            feed.Value.HasMore ? feed.Value.NextCursor : null,
            [.. suggestions.Value ?? []],
            [.. board.Value?.Entries ?? []]));
    }

    protected override IReadOnlyList<Func<View>> Rows(SocialData data)
    {
        _data = data;
        var rows = new List<Func<View>> { () => Slots(data.Streaks) };

        if (data.Requests > 0)
        {
            rows.Add(() => Link("ic_add_friend.png", AppStrings.LoiMoiKetBan, "friends", data.Requests));
        }

        if (data.Gifts.Count > 0)
        {
            rows.Add(() => Link("chest_ready.png", AppStrings.CoQuaDangChoMo, "friend-engagement", data.Gifts.Count));
        }

        rows.Add(() => Styled(AppStrings.BangTin, "VfHeading"));
        if (data.Feed.Count == 0)
        {
            rows.Add(() => Card(
                Styled(AppStrings.ChuaCoTinNao, "VfBody"),
                Action(AppStrings.ThemBan, () => Shell.Current.GoToAsync("friends"))));
        }

        foreach (var item in data.Feed) rows.Add(() => FeedRow(item));
        if (data.NextCursor is not null) rows.Add(() => Action(AppStrings.XemThem, LoadMoreAsync, ComponentTone.Neutral));

        if (data.Suggestions.Count > 0)
        {
            rows.Add(() => Styled(AppStrings.GoiYKetBan, "VfHeading"));
            foreach (var person in data.Suggestions) rows.Add(() => SuggestionRow(person));
        }

        if (data.Board.Count > 1)
        {
            rows.Add(() => Styled(AppStrings.BangBanBe, "VfHeading"));
            foreach (var entry in data.Board)
            {
                rows.Add(() => Line(
                    Styled($"{entry.Rank}", "VfHeading"),
                    Styled(entry.IsCurrentUser ? AppStrings.Ban : entry.DisplayName, "VfBody"),
                    Styled($"{entry.Xp} XP", "VfLabel")));
            }
        }

        return rows;
    }

    private static ListRow Link(string icon, string title, string route, int badge) => new()
    {
        IconSource = icon,
        Title = title,
        BadgeCount = badge,
        Command = new Command(async () => await Shell.Current.GoToAsync(route))
    };

    // Luôn đủ 5 ô; ô trống là dấu cộng để mời thêm bạn
    private static View Slots(List<FriendStreakDto> streaks)
    {
        var grid = new Grid();
        for (int i = 0; i < 5; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var friend = i < streaks.Count ? streaks[i] : null;
            grid.Add(new AvatarBubble
            {
                Size = 48,
                DisplayName = friend?.FriendDisplayName,
                Streak = friend?.EffectiveStreak ?? 0,
                Command = new Command(async () => await Shell.Current.GoToAsync(friend is null ? "friends" : "friend-engagement"))
            }, i);
        }

        return grid;
    }

    private View FeedRow(FeedItemDto item)
    {
        var text = Column(
            Styled($"{item.ActorDisplayName} · {Ago(item.CreatedAtUtc)}", "VfCaption"),
            Styled(item.HeadlineText, "VfBody"));

        var heart = new Button
        {
            BackgroundColor = Colors.Transparent,
            Padding = 4,
            MinimumWidthRequest = 56,
            FontFamily = "NunitoExtraBold",
            ImageSource = ReactionIcon(item.MyReaction),
            Text = item.TotalReactions > 0 ? item.TotalReactions.ToString() : ""
        };
        heart.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        SemanticProperties.SetDescription(heart, AppStrings.ThaCamXucNhanGiuDe);

        // MAUI không có sự kiện nhấn giữ: tự đo thời gian giữa lúc nhấn và lúc thả
        var pressedAt = DateTime.MaxValue;
        heart.Pressed += (_, _) => pressedAt = DateTime.UtcNow;
        heart.Clicked += async (_, _) =>
        {
            bool held = DateTime.UtcNow - pressedAt > TimeSpan.FromMilliseconds(450);
            await ReactAsync(item, held);
        };

        var picture = Picture(item.EventType switch
        {
            ActivityEventType.StreakMilestone => "flame.png",
            ActivityEventType.LeaguePromoted => "cup_gold.png",
            ActivityEventType.QuestCompleted => "chest_open.png",
            _ => "flashy_cheer.png"
        }, 40);

        var row = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)]
        };
        row.Add(new AvatarBubble { DisplayName = item.ActorDisplayName, Size = 40 });
        row.Add(text, 1);
        row.Add(picture, 2);
        row.Add(heart, 3);
        return row;
    }

    private static string ReactionIcon(ReactionType? reaction) => reaction switch
    {
        null => "react_like.png",
        ReactionType.Heart => "react_heart.png",
        ReactionType.Celebrate => "react_celebrate.png",
        ReactionType.Fire => "react_fire.png",
        _ => "react_clap.png"
    };

    private static string ReactionName(ReactionType reaction) => reaction switch
    {
        ReactionType.Heart => "Tim",
        ReactionType.Celebrate => AppStrings.ChucMung2,
        ReactionType.Fire => AppStrings.Lua,
        _ => AppStrings.VoTay
    };

    private static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span.TotalMinutes < 60) return string.Format(AppStrings.PhutTruocFormat, Math.Max(1, (int)span.TotalMinutes));
        return span.TotalHours < 24 ? string.Format(AppStrings.GioTruocFormat, (int)span.TotalHours) : string.Format(AppStrings.NgayTruocFormat, (int)span.TotalDays);
    }

    private async Task ReactAsync(FeedItemDto item, bool choose)
    {
        var reaction = item.MyReaction ?? ReactionType.Heart;
        if (choose)
        {
            var options = Enum.GetValues<ReactionType>();
            var labels = options.Select(ReactionName).ToList();
            string? picked = await Dialogs.ChooseAsync(AppStrings.ThaCamXuc, labels,
                icons: options.Select(r => ReactionIcon(r)).ToList());
            int index = picked is null ? -1 : labels.IndexOf(picked);
            if (index < 0) return;
            reaction = options[index];
        }

        var result = await Api.ToggleFeedReactionAsync(item.EventId, reaction);
        if (!result.IsSuccess)
        {
            await Dialogs.AlertAsync(AppStrings.ChuaGuiDuoc, AppStrings.KiemTraKetNoiRoiThu);
            return;
        }

        await ReloadAsync();
    }

    private async Task LoadMoreAsync()
    {
        if (_busy || _data?.NextCursor is not { } cursor) return;
        _busy = true;
        try
        {
            var page = await Api.GetFeedAsync(cursor);
            if (!page.IsSuccess || page.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaTaiDuoc, AppStrings.KiemTraKetNoiRoiThu);
                return;
            }

            Append(_data with
            {
                Feed = [.. _data.Feed, .. page.Value.Items],
                NextCursor = page.Value.HasMore ? page.Value.NextCursor : null
            });
        }
        finally
        {
            _busy = false;
        }
    }

    private View SuggestionRow(FriendSuggestionDto person)
    {
        var add = Action(AppStrings.KetBan2, async () =>
        {
            var result = await Api.SendFriendRequestAsync(person.UserId);
            await Dialogs.AlertAsync(result.IsSuccess ? AppStrings.DaGuiLoiMoi : AppStrings.ChuaGuiDuoc,
                result.IsSuccess ? string.Format(AppStrings.ChoDongYNheFormat, person.DisplayName) : result.UserMessage(AppStrings.BanThuLaiSau));
            if (result.IsSuccess) await ReloadAsync();
        });
        add.WidthRequest = 112;
        return Line(
            new AvatarBubble { DisplayName = person.DisplayName, Size = 40 },
            Column(Styled(person.DisplayName, "VfBody"), Styled(string.Format(AppStrings.BanChungFormat, person.MutualFriends), "VfCaption")),
            add);
    }
}
