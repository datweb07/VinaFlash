using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

/// <summary>Chuỗi ngày (mục 6.6): số ngày, lịch tháng, mốc, khiên và chuỗi học chung.</summary>
public sealed class StreakPage : VfPage
{
    private DateOnly _month;
    private bool _friends;

    public StreakPage() : base("Chuỗi ngày", back: true)
    {
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await SafeBuildAsync();
    }

    private async Task SafeBuildAsync()
    {
        try
        {
            await BuildAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private async Task BuildAsync()
    {
        var learning = Service<ILocalLearningRepository>();
        var api = Service<IApiClient>();
        var stats = await learning.GetProfileStatsAsync();
        var today = new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, stats.TimeZoneId);
        if (_month == default) _month = new DateOnly(today.Year, today.Month, 1);
        bool signedIn = !string.IsNullOrWhiteSpace(await Service<ITokenStorageService>().GetAccessTokenAsync());

        // Lịch trong máy có ngay; máy chủ bổ sung ngày học ở thiết bị khác và ngày dùng khiên
        var studied = (await learning.GetStudyDaysAsync(_month.Year, _month.Month)).ToList();
        var server = signedIn ? (await api.GetStreakCalendarAsync(_month.Year, _month.Month)).Value : null;
        if (server is not null) studied.AddRange(server.StudyDays);
        int streak = Math.Max(stats.CurrentStreak, server?.CurrentStreak ?? 0);
        bool studiedToday = stats.LastStudyDateLocal >= today || server?.StudiedToday == true;
        var friendStreaks = signedIn && _friends ? (await api.GetFriendStreaksAsync()).Value : null;

        Body.Clear();

        var tabs = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 8 };
        tabs.Add(TabButton("Của bạn", !_friends, false), 0);
        tabs.Add(TabButton("Bạn bè", _friends, true), 1);
        Body.Add(tabs);

        if (_friends)
        {
            if (friendStreaks is { Count: > 0 })
            {
                foreach (var friend in friendStreaks)
                {
                    Body.Add(Row("flame.png", $"{friend.FriendDisplayName} · {friend.EffectiveStreak} ngày", "friend-engagement"));
                }
            }
            else
            {
                Body.Add(Centered(signedIn ? "Chưa có chuỗi học chung nào" : "Đăng nhập để học chung với bạn bè", "VfBody"));
                Body.Add(new PrimaryButton { Text = signedIn ? "Mời bạn" : "Đăng nhập", Command = new Command(() => Go(signedIn ? "friend-engagement" : "auth")) });
            }

            return;
        }

        Body.Add(new Image { Source = studiedToday ? "flame.png" : "flame_off.png", WidthRequest = 96, HeightRequest = 96, HorizontalOptions = LayoutOptions.Center });
        Body.Add(Centered($"{streak} ngày", "VfDisplay"));
        Body.Add(Centered(studiedToday ? "Tuyệt! Hôm nay đã giữ được chuỗi." : "Học một bài để giữ chuỗi nhé.", "VfBody"));
        if (!studiedToday)
        {
            Body.Add(new PrimaryButton { Text = "Học ngay", Command = new Command(() => Go("//learn")) });
        }

        Body.Add(new StreakCalendar
        {
            Month = _month,
            StudiedDays = studied.ToHashSet(),
            FrozenDays = (server?.FreezeDays ?? []).ToHashSet(),
            MonthChangedCommand = new Command<DateOnly>(async month =>
            {
                _month = month;
                await SafeBuildAsync();
            })
        });

        Body.Add(new SectionHeader { Title = "Mốc chuỗi" });
        var milestones = new HorizontalStackLayout { Spacing = 8 };
        int longest = Math.Max(stats.LongestStreak, server?.LongestStreak ?? 0);
        foreach (var goal in StreakMonth.Milestones)
        {
            milestones.Add(new Components.Chip { Text = longest >= goal ? $"✓ {goal}" : goal.ToString(), Tone = longest >= goal ? ComponentTone.Warning : ComponentTone.Neutral });
        }

        Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = milestones });

        int freezes = server?.StreakFreezes ?? (await Service<ILocalWalletRepository>().GetCachedWalletAsync()).StreakFreezeCount;
        Body.Add(Row("shield.png", $"Khiên đang có: {freezes}", "shop"));
        Body.Add(new OutlinedButton { Text = "Lấy thêm khiên", Tone = ComponentTone.Accent, Command = new Command(() => Go("shop")) });
    }

    private View TabButton(string text, bool selected, bool friends) => new OutlinedButton
    {
        Text = text,
        IsCompact = true,
        Tone = selected ? ComponentTone.Accent : ComponentTone.Neutral,
        Command = new Command(async () =>
        {
            _friends = friends;
            await SafeBuildAsync();
        })
    };

    private static Label Centered(string text, string style)
    {
        var label = Styled(text, style);
        label.HorizontalTextAlignment = TextAlignment.Center;
        return label;
    }
}
