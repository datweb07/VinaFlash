using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

/// <summary>Chuỗi ngày (mục 6.6): số ngày, lịch tháng, mốc, khiên và chuỗi học chung.</summary>
public sealed class StreakPage : VfPage
{
    private DateOnly _month;
    private bool _friends;

    public StreakPage() : base(AppStrings.ChuoiNgay, back: true)
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => SafeBuildAsync());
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
        tabs.Add(TabButton(AppStrings.CuaBan, !_friends, false), 0);
        tabs.Add(TabButton(AppStrings.TabSocial, _friends, true), 1);
        Body.Add(tabs);

        if (_friends)
        {
            if (friendStreaks is { Count: > 0 })
            {
                foreach (var friend in friendStreaks)
                {
                    Body.Add(Row(VfIcons.Streak, string.Format(AppStrings.NgayFormat3, friend.FriendDisplayName, friend.EffectiveStreak), "friend-engagement"));
                }
            }
            else
            {
                Body.Add(Centered(signedIn ? AppStrings.ChuaCoChuoiHocChungNao : AppStrings.DangNhapDeHocChungVoi, "VfBody"));
                Body.Add(new PrimaryButton { Text = signedIn ? AppStrings.MoiBan : AppStrings.SignIn, Command = new Command(() => Go(signedIn ? "friend-engagement" : "auth")) });
            }

            return;
        }

        // Đã học hôm nay thì lửa cháy nhẹ, chưa học thì xám và đứng yên
        var flame = new VfLottieView("flame") { WidthRequest = 170, HeightRequest = 170, HorizontalOptions = LayoutOptions.Center };
        Body.Add(flame);
        Body.Add(Centered(string.Format(AppStrings.StreakDays, streak), "VfDisplay"));
        var note = Centered(studiedToday ? AppStrings.TuyetHomNayDaGiuDuoc : AppStrings.HocMotBaiDeGiuChuoi, "VfBody");
        Body.Add(note);

        var preferences = Service<IAppPreferencesService>();
        if (streak > 0 && StreakFreezeNotice.Pending(server?.FreezeDays ?? [], preferences.LastFreezeShown, today) is { } frozen)
        {
            // Ghi nhớ trước khi diễn: mỗi lần dùng khiên chỉ báo đúng một lần
            preferences.LastFreezeShown = frozen;
            _ = ThawAsync(flame, note, studiedToday);
        }
        else
        {
            Rest(flame, studiedToday);
        }

        if (!studiedToday)
        {
            Body.Add(new PrimaryButton { Text = AppStrings.HocNgay, Command = new Command(() => Go("//learn")) });
        }

        Body.Add(new StreakCalendar
        {
            Month = _month,
            StudiedDays = studied.ToHashSet(),
            FrozenDays = (server?.FreezeDays ?? []).ToHashSet(),
            MonthChangedCommand = Safely.Command<DateOnly>(async month =>
            {
                _month = month;
                await SafeBuildAsync();
            })
        });

        Body.Add(new SectionHeader { Title = AppStrings.MocChuoi });
        var milestones = new HorizontalStackLayout { Spacing = 8 };
        int longest = Math.Max(stats.LongestStreak, server?.LongestStreak ?? 0);
        foreach (var goal in StreakMonth.Milestones)
        {
            milestones.Add(new Components.Chip { Text = goal.ToString(), Tone = longest >= goal ? ComponentTone.Warning : ComponentTone.Neutral });
        }

        Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = milestones });

        int freezes = server?.StreakFreezes ?? (await Service<ILocalWalletRepository>().GetCachedWalletAsync()).StreakFreezeCount;
        Body.Add(Row(VfIcons.StreakFreeze, string.Format(AppStrings.KhienDangCoFormat, freezes), "shop"));
        Body.Add(new OutlinedButton { Text = AppStrings.LayThemKhien, Tone = ComponentTone.Accent, Command = new Command(() => Go("shop")) });
    }

    private static void Rest(VfLottieView flame, bool lit)
    {
        if (lit) flame.Loop("idle_on");
        else flame.Hold("idle_off");
    }

    /// <summary>Khiên vừa cứu chuỗi: lửa đóng băng, băng nứt vỡ, lửa cháy lại.</summary>
    private static async Task ThawAsync(VfLottieView flame, Label note, bool lit)
    {
        string usual = note.Text;
        note.Text = AppStrings.KhienDaGiuChuoi;
        SemanticScreenReader.Default.Announce(note.Text);
        await flame.ReadyAsync();
        var thaw = flame.PlayAsync("thaw");
        await Motion.Delay(1033); // khung 62: băng vỡ
        Service<ISoundEffectService>().Play(SoundEffect.StreakIgnite);
        Service<IHapticFeedbackService>().Play(HapticEffect.Milestone);
        await thaw;
        await Task.Delay(1200);
        await Motion.FadeSwap(note, () => note.Text = usual);
        Rest(flame, lit);
    }

    private View TabButton(string text, bool selected, bool friends) => new OutlinedButton
    {
        Text = text,
        IsCompact = true,
        Tone = selected ? ComponentTone.Accent : ComponentTone.Neutral,
        Command = Safely.Command(async () =>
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
