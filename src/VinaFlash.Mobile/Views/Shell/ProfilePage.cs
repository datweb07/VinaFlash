using VinaFlash.Application.Avatar;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Avatar;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Hồ sơ: chỉ xem, không có công tắc hay form (mục 6.7). Phần cần tài khoản ẩn khi là khách.</summary>
public sealed class ProfilePage : VfPage
{
    public ProfilePage()
        : this(new VfIconButton
        {
            IconSource = VfIcons.Settings,
            Description = AppStrings.Settings,
            Command = new Command(() => Go("settings"))
        })
    {
    }

    private readonly VfIconButton _settings;

    private ProfilePage(VfIconButton settings) : base(AppStrings.Profile, back: true, trailing: settings) => _settings = settings;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _settings.BadgeCount = Service<Services.Updates.AppUpdates>().HasUpdate ? 1 : 0;
        Safely.Run(() => ReloadAsync());
    }

    // Tài khoản mà trang đang hiện. Khách là Guid.Empty
    private Guid? _shownFor;
    private int _turn;

    private async Task ReloadAsync()
    {
        var who = (await Service<ITokenStorageService>().GetCachedUserAsync())?.Id ?? Guid.Empty;
        // Chưa có gì để xem, hoặc vừa đăng nhập, đăng xuất: hiện khung xương trong lúc chờ mạng, đừng để lại trang của người trước
        if (Body.Count == 0 || Body[0] is EmptyState || _shownFor != who)
        {
            Body.Clear();
            var bones = PageBones.For(PageShape.Profile);
            bones.Margin = new Thickness(-DesignTokens.Space20, 0); // thân trang đã có lề sẵn
            Body.Add(bones);
        }

        _shownFor = who;
        int turn = ++_turn;
        try
        {
            await LoadAsync(turn);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (turn != _turn) return;
            Body.Clear();
            Body.Add(new EmptyState
            {
                Mood = FlashyMood.Encourage,
                Title = AppStrings.ChuaTaiDuoc,
                Description = AppStrings.DaCoLoiBanThuLai,
                ActionText = AppStrings.ThuLai2,
                ActionCommand = Safely.Command(async () => await ReloadAsync())
            });
        }
    }

    private async Task LoadAsync(int turn)
    {
        var tokens = Service<ITokenStorageService>();
        var api = Service<IApiClient>();
        var stats = await Service<ILocalLearningRepository>().GetProfileStatsAsync();
        var user = await tokens.GetCachedUserAsync();
        bool signedIn = user is not null && !string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync());

        var decks = await Service<IDeckRepository>().GetAllAsync();
        var learned = decks.FirstOrDefault(d => d.Name == VinaFlash.Infrastructure.Local.Repositories.SqliteLearningRepository.LearnedVocabularyDeckName);
        int words = learned is null ? 0 : (await Service<ICardRepository>().GetByDeckIdAsync(learned.Id)).Count;

        // Hỏi cùng lúc: hỏi lần lượt thì trang chờ gấp năm lần
        var (profileTask, friendsTask, leagueTask, badgesTask, streaksTask) = signedIn
            ? (api.GetMyCharacterProfileAsync(), api.GetFriendsAsync(), api.GetMyLeagueOverviewAsync(), api.GetAchievementsV2Async(), api.GetFriendStreaksAsync())
            : default;
        if (signedIn) await Task.WhenAll(profileTask!, friendsTask!, leagueTask!, badgesTask!, streaksTask!);
        var (profile, friends, league, badges, streaks) = signedIn
            ? (profileTask!.Result.Value, friendsTask!.Result.Value, leagueTask!.Result.Value, badgesTask!.Result.Value, streaksTask!.Result.Value)
            : default;
        if (turn != _turn) return; // đã có lượt tải mới hơn

        Body.Clear();

        var character = new Command(() => Go("character"));
        if (profile is not null) await Service<MyAvatar>().SaveAsync(profile.Avatar);
        View avatar = signedIn
            ? new AvatarView(profile?.Avatar ?? Service<MyAvatar>().Current ?? AvatarDefaults.For(user!.Id), 136, alive: true)
            : new FlashyView(136, FlashyMood.Read);
        var frame = VfComponent.Touchable(avatar, AppStrings.ChangeOutfit, () => character.Execute(null));
        frame.HorizontalOptions = LayoutOptions.Center;
        Body.Add(frame);
        Body.Add(new OutlinedButton { Text = AppStrings.ChangeOutfit, Tone = ComponentTone.Accent, IsCompact = true, Command = character, HorizontalOptions = LayoutOptions.Center });

        Body.Add(Centered(signedIn ? user!.DisplayName : AppStrings.Guest, "VfTitle"));
        if (profile is not null)
        {
            Body.Add(Centered($"@{profile.Username} · {string.Format(AppStrings.ProfileJoined, profile.JoinedAtUtc.ToLocalTime().ToString("M/yyyy"))}", "VfCaption"));
        }

        if (!signedIn)
        {
            Body.Add(Centered(AppStrings.GuestHint, "VfCaption"));
            Body.Add(new PrimaryButton { Text = AppStrings.SignUp, Command = new Command(() => Go("auth?mode=register")) });
        }
        else
        {
            var social = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
            social.Add(Row(VfIcons.Friends, string.Format(AppStrings.ProfileFriends, friends?.Count ?? 0), "friends"));
            social.Add(new VfIconButton { IconSource = VfIcons.AddFriend, Description = AppStrings.AddFriend, Command = new Command(() => Go("friends")) }, 1);
            Body.Add(social);
        }

        var tiles = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)], ColumnSpacing = 8, RowSpacing = 8 };
        // Cùng nguồn với trang Nhân vật; còn lượt học chưa gửi thì số trên máy mới là số đúng
        var (streak, xp) = profile is not null && stats.UnsyncedAttemptsCount == 0
            ? (profile.CurrentStreak, profile.TotalXp)
            : (stats.CurrentStreak, stats.TotalXp);
        tiles.Add(Tile(VfIcons.Streak, streak.ToString(), AppStrings.ProfileStreak), 0, 0);
        tiles.Add(Tile(VfIcons.Xp, xp.ToString(), AppStrings.ProfileXp), 1, 0);
        tiles.Add(Tile(VfIcons.League, league?.TierNameVi ?? "—", AppStrings.ProfileRank), 0, 1);
        tiles.Add(Tile(VfIcons.LearnedWords, words.ToString(), AppStrings.ProfileWords), 1, 1);
        // Số lần dùng thật đứng cạnh chuỗi ngày, không kèm phần thưởng nào
        if (Service<Services.Learner.LearnerGate>().IsOn(VinaFlash.Application.Learner.LearnerFeatures.CanDo))
        {
            tiles.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            int uses = await Service<VinaFlash.Application.Learner.CanDo.CanDoService>().RealUsesAsync();
            var real = VfComponent.Touchable(Tile(VfIcons.RealUse, uses.ToString(), AppStrings.LanDungThat), $"{AppStrings.LanDungThat}: {uses}. {AppStrings.SoLamDuoc}", () => Go("cando"));
            tiles.Add(real, 0, 2);
            Grid.SetColumnSpan(real, 2);
        }

        Body.Add(tiles);

        if (signedIn)
        {
            Body.Add(new SectionHeader { Title = AppStrings.ProfileBadges });
            var row = new HorizontalStackLayout { Spacing = 12 };
            foreach (var badge in (badges ?? []).Where(b => b.IsUnlocked).OrderByDescending(b => b.AchievedTier).Take(4))
            {
                var name = Centered(badge.Title, "VfCaption");
                name.MaxLines = 3;
                row.Add(new VerticalStackLayout
                {
                    WidthRequest = 104,
                    Spacing = 4,
                    Children = { new MedalView(badge.AchievedTier, badge.RuleType, 72), name }
                });
            }

            Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row });
        }

        var plans = Service<Services.Plans.PlanStore>();
        if (plans.Sells || (ThisDevice.MaySell && plans.Mine.Tier != VinaFlash.Domain.Enums.PlanTier.Free)) Body.Add(Row(VfIcons.Plan, AppStrings.GoiHoc, "plans"));
        if (plans.Mine.ProCosmetics)
        {
            Body.Add(new ListRow { IconSource = VfIcons.Outfit, Title = AppStrings.AoCuaFlashy, Command = Safely.Command(Services.Plans.FlashyOutfit.ChooseAsync) });
        }

        Body.Add(Row(VfIcons.Badges, AppStrings.SeeAllBadges, "badges"));
        Body.Add(Row(VfIcons.Skills, AppStrings.ProfileSkills, "personalization"));

        if (streaks is { Count: > 0 })
        {
            Body.Add(new SectionHeader { Title = AppStrings.ProfileFriendStreaks });
            foreach (var shared in streaks)
            {
                Body.Add(Row(VfIcons.Streak, $"{shared.FriendDisplayName} · {string.Format(AppStrings.StreakDays, shared.EffectiveStreak)}", "friend-engagement"));
            }
        }
    }

    private static Label Centered(string text, string style)
    {
        var label = Styled(text, style);
        label.HorizontalTextAlignment = TextAlignment.Center;
        return label;
    }

    private static View Tile(string icon, string value, string caption)
    {
        var card = new SurfaceCard
        {
            Content = new VerticalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    new Image { Source = icon, WidthRequest = 28, HeightRequest = 28, HorizontalOptions = LayoutOptions.Start },
                    Styled(value, "VfHeading"),
                    Styled(caption, "VfCaption")
                }
            }
        };
        SemanticProperties.SetDescription(card, $"{caption}: {value}");
        return card;
    }
}
