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
    private ReactionBar? _bar;

    public SocialPage() : base(AppStrings.TabSocial, AppTab.Social, trailing: HeaderButtons())
    {
    }

    protected override string CacheName => "social";

    protected override PageShape Shape => PageShape.Feed;

    private static View HeaderButtons() => new HorizontalStackLayout
    {
        Children =
        {
            new VfIconButton { IconSource = VfIcons.Reminder, Description = AppStrings.Notifications, Command = Safely.Command(async () => await AppShell.Main.GoToAsync("notifications")) },
            new VfIconButton { IconSource = VfIcons.AddFriend, Description = AppStrings.AddFriend, Command = Safely.Command(async () => await AppShell.Main.GoToAsync("friends")) }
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
        var streaksTask = Api.GetFriendStreaksAsync();
        var giftsTask = Api.GetGiftInboxAsync();
        var requestsTask = Api.GetPendingFriendRequestsAsync();
        var suggestionsTask = Api.GetFriendSuggestionsAsync();
        var boardTask = Api.GetScopedLeaderboardAsync(LeaderboardScope.Friends, 5);
        await Task.WhenAll(streaksTask, giftsTask, requestsTask, suggestionsTask, boardTask);
        var (streaks, gifts, requests, suggestions, board) = (streaksTask.Result, giftsTask.Result, requestsTask.Result, suggestionsTask.Result, boardTask.Result);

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
            rows.Add(() => Link(VfIcons.AddFriend, AppStrings.LoiMoiKetBan, "friends?tab=requests", data.Requests));
        }

        if (data.Gifts.Count > 0)
        {
            rows.Add(() => Link(VfIcons.Chest, AppStrings.CoQuaDangChoMo, "friend-engagement", data.Gifts.Count));
        }

        rows.Add(() => Styled(AppStrings.BangTin, "VfHeading"));
        if (data.Feed.Count == 0)
        {
            rows.Add(() => Card(
                Styled(AppStrings.ChuaCoTinNao, "VfBody"),
                Action(AppStrings.ThemBan, () => AppShell.Main.GoToAsync("friends"))));
        }

        foreach (var item in data.Feed) rows.Add(() => FeedRow(item));
        // Còn trang sau: hàng chờ ở cuối; tải hỏng thì đổi thành nút thử lại; hết thì nói đã hết
        if (data.NextCursor is not null) rows.Add(() => _moreFailed ? Action(AppStrings.ThuLai2, RetryMoreAsync, ComponentTone.Neutral) : PageBones.Tail());
        else if (_paged) rows.Add(() => Styled(AppStrings.BanDaXemHet, "VfCaption"));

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
        Command = Safely.Command(async () => await AppShell.Main.GoToAsync(route))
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
                UserId = friend?.FriendUserId ?? Guid.Empty,
                Avatar = friend?.Avatar,
                Streak = friend?.EffectiveStreak ?? 0,
                Command = Safely.Command(async () => await AppShell.Main.GoToAsync(friend is null ? "friends" : "friend-engagement"))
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
            BorderWidth = 0,
            Padding = 4,
            HeightRequest = 44,
            MinimumWidthRequest = 56,
            HorizontalOptions = LayoutOptions.Start,
            FontFamily = "NunitoExtraBold",
            ImageSource = ReactionBar.Icon(item.MyReaction),
            Text = item.TotalReactions > 0 ? item.TotalReactions.ToString() : ""
        };
        heart.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        SemanticProperties.SetDescription(heart, AppStrings.ThaCamXucNhanGiuDe);

        var bar = new ReactionBar(reaction => React(reaction));
        // MAUI không có sự kiện nhấn giữ: còn giữ sau 450 ms thì bung dải cảm xúc ngay dưới ngón tay, không đợi thả
        int press = 0;
        bool held = false;
        heart.Pressed += (_, _) =>
        {
            int mine = ++press;
            held = false;
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(450), () =>
            {
                if (mine != press) return;
                held = true;
                OpenBar(bar);
            });
        };
        heart.Released += (_, _) => press++;
        heart.Clicked += (_, _) =>
        {
            if (!held) React(item.MyReaction ?? ReactionType.Heart);
        };

        // Cùng việc đó cho người không nhấn giữ được
        var more = new VfIconButton
        {
            IconSource = VfIcons.Open,
            Description = AppStrings.ChonCamXuc,
            Command = new Command(() => OpenBar(bar))
        };

        void React(ReactionType reaction)
        {
            // Phản hồi ngay, máy chủ trả lời sau
            Cheer(SoundEffect.Reaction);
            heart.ImageSource = ReactionBar.Icon(item.MyReaction == reaction ? null : reaction);
            _ = Motion.Pulse(heart, 1.3, MotionTokens.Standard);
            _ = ReactAsync(item, reaction, () => heart.ImageSource = ReactionBar.Icon(item.MyReaction));
        }

        var picture = Picture(item.EventType switch
        {
            ActivityEventType.StreakMilestone => VfIcons.Streak,
            ActivityEventType.LeaguePromoted => VfIcons.Cup,
            ActivityEventType.QuestCompleted => VfIcons.ChestOpened,
            _ => "flashy_cheer.png"
        }, 40);

        // Chữ chiếm trọn bề ngang; cảm xúc xuống dòng dưới để tên dài không bị ép thành cột
        var row = new Grid
        {
            ColumnSpacing = 12,
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)],
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)]
        };
        row.Add(new AvatarBubble { DisplayName = item.ActorDisplayName, UserId = item.ActorUserId, Avatar = item.ActorAvatar, Size = 48 });
        row.Add(text, 1);
        row.Add(picture, 2);
        row.Add(new HorizontalStackLayout { Children = { heart, more } }, 1, 1);
        row.Add(bar, 0, 1);
        Grid.SetColumnSpan(bar, 3);
        return new SurfaceCard { Content = row };
    }

    private void OpenBar(ReactionBar bar)
    {
        if (_bar != bar) _ = _bar?.CloseAsync();
        _bar = bar;
        if (bar.IsVisible) _ = bar.CloseAsync();
        else _ = bar.OpenAsync();
    }

    private static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span.TotalMinutes < 60) return string.Format(AppStrings.PhutTruocFormat, Math.Max(1, (int)span.TotalMinutes));
        return span.TotalHours < 24 ? string.Format(AppStrings.GioTruocFormat, (int)span.TotalHours) : string.Format(AppStrings.NgayTruocFormat, (int)span.TotalDays);
    }

    private async Task ReactAsync(FeedItemDto item, ReactionType reaction, Action undo)
    {
        var result = await Api.ToggleFeedReactionAsync(item.EventId, reaction);
        if (!result.IsSuccess)
        {
            undo();
            await Dialogs.AlertAsync(AppStrings.ChuaGuiDuoc, result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
            return;
        }

        await ReloadAsync();
    }

    private bool _moreFailed, _paged;

    protected override Task NearEndAsync() => _moreFailed ? Task.CompletedTask : LoadMoreAsync();

    private Task RetryMoreAsync()
    {
        _moreFailed = false;
        return LoadMoreAsync();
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
                _moreFailed = true;
                Append(_data);
                return;
            }

            _paged = true;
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
            if (result.IsSuccess) Cheer(SoundEffect.Message);
            if (result.IsSuccess) Toast($"{AppStrings.DaGuiLoiMoi}. {string.Format(AppStrings.ChoDongYNheFormat, person.DisplayName)}");
            else await Dialogs.AlertAsync(AppStrings.ChuaGuiDuoc, result.UserMessage(AppStrings.BanThuLaiSau));
            if (result.IsSuccess) await ReloadAsync();
        });
        add.WidthRequest = 112;
        return Line(
            new AvatarBubble { DisplayName = person.DisplayName, UserId = person.UserId, Avatar = person.Avatar, Size = 48 },
            Column(Styled(person.DisplayName, "VfBody"), Styled(string.Format(AppStrings.BanChungFormat, person.MutualFriends), "VfCaption")),
            add);
    }
}
