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

    public SocialPage() : base("Bạn bè", AppTab.Social, trailing: HeaderButtons())
    {
    }

    protected override string CacheName => "social";

    private static View HeaderButtons() => new HorizontalStackLayout
    {
        Children =
        {
            new VfIconButton { IconSource = "ic_bell.png", Description = "Thông báo", Command = new Command(async () => await Shell.Current.GoToAsync("notifications")) },
            new VfIconButton { IconSource = "ic_add_friend.png", Description = "Thêm bạn", Command = new Command(async () => await Shell.Current.GoToAsync("friends")) }
        }
    };

    protected override async Task<Result<SocialData>> FetchAsync()
    {
        var feed = await Api.GetFeedAsync();
        if (!feed.IsSuccess || feed.Value is null)
        {
            return Result<SocialData>.Failure(feed.ErrorCode ?? "ERROR", feed.ErrorMessage ?? "Không tải được bảng tin.");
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
            rows.Add(() => Link("ic_add_friend.png", "Lời mời kết bạn", "friends", data.Requests));
        }

        if (data.Gifts.Count > 0)
        {
            rows.Add(() => Link("chest_ready.png", "Có quà đang chờ mở", "friend-engagement", data.Gifts.Count));
        }

        rows.Add(() => Styled("Bảng tin", "VfHeading"));
        if (data.Feed.Count == 0)
        {
            rows.Add(() => Card(
                Styled("Chưa có tin nào", "VfBody"),
                Action("THÊM BẠN", () => Shell.Current.GoToAsync("friends"))));
        }

        foreach (var item in data.Feed) rows.Add(() => FeedRow(item));
        if (data.NextCursor is not null) rows.Add(() => Action("XEM THÊM", LoadMoreAsync, ComponentTone.Neutral));

        if (data.Suggestions.Count > 0)
        {
            rows.Add(() => Styled("Gợi ý kết bạn", "VfHeading"));
            foreach (var person in data.Suggestions) rows.Add(() => SuggestionRow(person));
        }

        if (data.Board.Count > 1)
        {
            rows.Add(() => Styled("Bảng bạn bè", "VfHeading"));
            foreach (var entry in data.Board)
            {
                rows.Add(() => Line(
                    Styled($"{entry.Rank}", "VfHeading"),
                    Styled(entry.IsCurrentUser ? "Bạn" : entry.DisplayName, "VfBody"),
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
            Text = $"{Emoji(item.MyReaction)} {(item.TotalReactions > 0 ? item.TotalReactions : "")}"
        };
        heart.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        SemanticProperties.SetDescription(heart, "Thả cảm xúc. Nhấn giữ để chọn cảm xúc khác.");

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

    private static string Emoji(ReactionType? reaction) => reaction switch
    {
        null => "\u2661",
        ReactionType.Heart => "❤️",
        ReactionType.Celebrate => "🎉",
        ReactionType.Fire => "🔥",
        _ => "👏"
    };

    private static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span.TotalMinutes < 60) return $"{Math.Max(1, (int)span.TotalMinutes)} phút trước";
        return span.TotalHours < 24 ? $"{(int)span.TotalHours} giờ trước" : $"{(int)span.TotalDays} ngày trước";
    }

    private async Task ReactAsync(FeedItemDto item, bool choose)
    {
        var reaction = item.MyReaction ?? ReactionType.Heart;
        if (choose)
        {
            var options = Enum.GetValues<ReactionType>();
            var labels = options.Select(r => Emoji(r)).ToList();
            string? picked = await Dialogs.ChooseAsync("Thả cảm xúc", labels);
            int index = picked is null ? -1 : labels.IndexOf(picked);
            if (index < 0) return;
            reaction = options[index];
        }

        var result = await Api.ToggleFeedReactionAsync(item.EventId, reaction);
        if (!result.IsSuccess)
        {
            await Dialogs.AlertAsync("Chưa gửi được", "Kiểm tra kết nối rồi thử lại nhé.");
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
                await Dialogs.AlertAsync("Chưa tải được", "Kiểm tra kết nối rồi thử lại nhé.");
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
        var add = Action("KẾT BẠN", async () =>
        {
            var result = await Api.SendFriendRequestAsync(person.UserId);
            await Dialogs.AlertAsync(result.IsSuccess ? "Đã gửi lời mời" : "Chưa gửi được",
                result.IsSuccess ? $"Chờ {person.DisplayName} đồng ý nhé." : result.ErrorMessage ?? "Bạn thử lại sau.");
            if (result.IsSuccess) await ReloadAsync();
        });
        add.WidthRequest = 112;
        return Line(
            new AvatarBubble { DisplayName = person.DisplayName, Size = 40 },
            Column(Styled(person.DisplayName, "VfBody"), Styled($"{person.MutualFriends} bạn chung", "VfCaption")),
            add);
    }
}
