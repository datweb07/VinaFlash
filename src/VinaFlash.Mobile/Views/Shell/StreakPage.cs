using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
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
        var hero = new Grid { HorizontalOptions = LayoutOptions.Center, Children = { flame } };
        Body.Add(hero);
        Body.Add(Centered(string.Format(AppStrings.StreakDays, streak), "VfDisplay"));
        var note = Centered(studiedToday ? AppStrings.TuyetHomNayDaGiuDuoc : AppStrings.HocMotBaiDeGiuChuoi, "VfBody");
        Body.Add(note);

        var preferences = Service<IAppPreferencesService>();
        if (streak > 0 && StreakFreezeNotice.Pending(server?.FreezeDays ?? [], preferences.LastFreezeShown, today) is { } frozen)
        {
            // Ghi nhớ trước khi diễn: mỗi lần dùng khiên chỉ báo đúng một lần
            preferences.LastFreezeShown = frozen;
            _ = GuardAsync(hero, flame, note, studiedToday);
        }
        else
        {
            Rest(flame, studiedToday);
        }

        if (!studiedToday)
        {
            Body.Add(new PrimaryButton { Text = AppStrings.HocNgay, Command = new Command(() => Go("//learn")) });
        }

        if (signedIn && Service<Services.Plans.PlanStore>().Mine.StreakRepairsPerMonth > 0
            && (await api.GetStreakRepairAsync()).Value is { Repairable: > 0, RepairsLeft: > 0 } repair)
        {
            Body.Add(new SurfaceCard
            {
                Content = new VerticalStackLayout
                {
                    Spacing = DesignTokens.Space8,
                    Children =
                    {
                        Styled(string.Format(AppStrings.SuaChuoiFormat, repair.Repairable), "VfHeading"),
                        Styled(string.Format(AppStrings.SuaChuoiConFormat, repair.RepairsLeft), "VfCaption"),
                        new PrimaryButton
                        {
                            Text = AppStrings.SuaChuoi, Tone = ComponentTone.Warning,
                            Command = Safely.Command(async () =>
                            {
                                var done = await api.RepairStreakAsync();
                                if (!done.IsSuccess)
                                {
                                    Toast(done.UserMessage(AppStrings.BanThuLaiSau), ToastTone.Error);
                                    return;
                                }

                                Service<ISoundEffectService>().Play(SoundEffect.StreakIgnite);
                                await Service<IHomeSnapshotService>().RefreshAsync(force: true);
                                await SafeBuildAsync();
                            })
                        }
                    }
                }
            });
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
        int next = StreakMonth.NextGoal(streak);
        Body.Add(new ProgressWithChest { Title = string.Format(AppStrings.MucTieuNgayFormat, next), Current = streak, Target = next, HasChest = false });
        Body.Add(Styled(string.Format(AppStrings.ConNgayNuaFormat, next - streak), "VfCaption"));

        var milestones = new HorizontalStackLayout { Spacing = 8 };
        int longest = Math.Max(stats.LongestStreak, server?.LongestStreak ?? 0);
        foreach (var goal in StreakMonth.Milestones)
        {
            milestones.Add(Milestone(goal, reached: longest >= goal, isNext: goal == next));
        }

        Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = milestones });

        int freezes = server?.StreakFreezes ?? (await Service<ILocalWalletRepository>().GetCachedWalletAsync()).StreakFreezeCount;
        Body.Add(Row(VfIcons.StreakFreeze, string.Format(AppStrings.KhienDangCoFormat, freezes), "shop"));
        Body.Add(new OutlinedButton { Text = AppStrings.LayThemKhien, Tone = ComponentTone.Accent, Command = new Command(() => Go("shop")) });
    }

    /// <summary>Một mốc trên đường: ngọn lửa đã cháy hoặc còn tắt, mốc sắp tới có viền nổi.</summary>
    private static View Milestone(int goal, bool reached, bool isNext)
    {
        var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(reached ? ComponentTone.Warning : isNext ? ComponentTone.Accent : ComponentTone.Neutral);
        var number = Styled(goal.ToString(), "VfHeading");
        number.TextColor = strong;
        number.HorizontalOptions = LayoutOptions.Center;
        var card = new Border
        {
            WidthRequest = 72, Padding = new Thickness(DesignTokens.Space4, DesignTokens.Space8),
            BackgroundColor = soft, Stroke = new SolidColorBrush(border), StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            Content = new VerticalStackLayout
            {
                Spacing = 2,
                Children = { new Image { Source = reached ? VfIcons.Streak : VfIcons.StreakOff, WidthRequest = 36, HeightRequest = 36 }, number }
            }
        };
        SemanticProperties.SetDescription(card, string.Format(reached ? AppStrings.MocDaQuaFormat : AppStrings.MocChuaQuaFormat, goal));
        return card;
    }

    private static void Rest(VfLottieView flame, bool lit)
    {
        if (lit) flame.Loop("idle_on", rests: true);
        else flame.Hold("idle_off");
    }

    /// <summary>Khiên vừa cứu chuỗi: gió thổi lửa rạp xuống, khiên áp vào chắn, lửa đứng thẳng lại.</summary>
    private static async Task GuardAsync(Grid hero, VfLottieView flame, Label note, bool lit)
    {
        string usual = note.Text;
        note.Text = AppStrings.KhienDaGiuChuoi;
        Announcer.Say(note.Text);
        var shield = new VfLottieView("shield") { WidthRequest = 170, HeightRequest = 170 };
        flame.Opacity = 0;
        hero.Add(shield);
        await shield.ReadyAsync();
        var guard = shield.PlayAsync("guard");
        await Motion.Delay(717); // khung 43: khiên áp vào
        Service<ISoundEffectService>().Play(SoundEffect.StreakIgnite);
        Service<IHapticFeedbackService>().Play(HapticEffect.Milestone);
        await guard;
        await Task.Delay(1200);
        await Motion.FadeSwap(note, () => note.Text = usual);
        Rest(flame, lit);
        await Task.WhenAll(Motion.Fade(shield, 0), Motion.Fade(flame, 1));
        hero.Remove(shield);
    }

    private View TabButton(string text, bool selected, bool friends) => new OutlinedButton
    {
        Text = text,
        IsCompact = true,
        IsChoice = true,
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
