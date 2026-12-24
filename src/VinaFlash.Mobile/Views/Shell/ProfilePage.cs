using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Avatar;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Hồ sơ: chỉ xem, không có công tắc hay form (mục 6.7). Phần cần tài khoản ẩn khi là khách.</summary>
public sealed class ProfilePage : VfPage
{
    public ProfilePage()
        : base(AppStrings.Profile, back: true, trailing: new VfIconButton
        {
            IconSource = "ic_settings.png",
            Description = AppStrings.Settings,
            Command = new Command(() => Go("settings"))
        })
    {
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        // Lần đầu chưa có gì để xem: hiện khung xương thay vì màn trắng trong lúc chờ mạng
        if (Body.Count == 0 || Body[0] is EmptyState)
        {
            Body.Clear();
            foreach (double height in new double[] { 120, 40, 72, 72, 72 })
            {
                Body.Add(new SkeletonBox { BoxHeight = height });
            }
        }

        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            Body.Clear();
            Body.Add(new EmptyState
            {
                Mood = FlashyMood.Encourage,
                Title = AppStrings.ChuaTaiDuoc,
                Description = AppStrings.DaCoLoiBanThuLai,
                ActionText = AppStrings.ThuLai2,
                ActionCommand = new Command(async () => await ReloadAsync())
            });
        }
    }

    private async Task LoadAsync()
    {
        var tokens = Service<ITokenStorageService>();
        var api = Service<IApiClient>();
        var stats = await Service<ILocalLearningRepository>().GetProfileStatsAsync();
        var user = await tokens.GetCachedUserAsync();
        bool signedIn = user is not null && !string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync());

        var decks = await Service<IDeckRepository>().GetAllAsync();
        var learned = decks.FirstOrDefault(d => d.Name == VinaFlash.Infrastructure.Local.Repositories.SqliteLearningRepository.LearnedVocabularyDeckName);
        int words = learned is null ? 0 : (await Service<ICardRepository>().GetByDeckIdAsync(learned.Id)).Count;

        var profile = signedIn ? (await api.GetMyCharacterProfileAsync()).Value : null;
        var friends = signedIn ? (await api.GetFriendsAsync()).Value : null;
        var league = signedIn ? (await api.GetMyLeagueOverviewAsync()).Value : null;
        var badges = signedIn ? (await api.GetAchievementsV2Async()).Value : null;
        var streaks = signedIn ? (await api.GetFriendStreaksAsync()).Value : null;

        Body.Clear();

        var character = new Command(() => Go("character"));
        View avatar = profile is null
            ? new Image { Source = "flashy_hello.png", WidthRequest = 120, HeightRequest = 120 }
            : new GraphicsView { Drawable = new AvatarCanvasDrawable { Config = profile.Avatar }, WidthRequest = 120, HeightRequest = 120, InputTransparent = true };
        var tap = new TapGestureRecognizer { Command = character };
        var frame = new Grid { HorizontalOptions = LayoutOptions.Center, Children = { avatar } };
        frame.GestureRecognizers.Add(tap);
        SemanticProperties.SetDescription(frame, AppStrings.ChangeOutfit);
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
            social.Add(Row("tab_social.png", string.Format(AppStrings.ProfileFriends, friends?.Count ?? 0), "friends"));
            social.Add(new VfIconButton { IconSource = "ic_add_friend.png", Description = AppStrings.AddFriend, Command = new Command(() => Go("friends")) }, 1);
            Body.Add(social);
        }

        var tiles = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)], ColumnSpacing = 8, RowSpacing = 8 };
        tiles.Add(Tile("flame.png", stats.CurrentStreak.ToString(), AppStrings.ProfileStreak), 0, 0);
        tiles.Add(Tile("coin.png", stats.TotalXp.ToString(), AppStrings.ProfileXp), 1, 0);
        tiles.Add(Tile("tab_league.png", league?.TierNameVi ?? "—", AppStrings.ProfileRank), 0, 1);
        tiles.Add(Tile("ic_book.png", words.ToString(), AppStrings.ProfileWords), 1, 1);
        Body.Add(tiles);

        if (signedIn)
        {
            Body.Add(new SectionHeader { Title = AppStrings.ProfileBadges });
            var row = new HorizontalStackLayout { Spacing = 12 };
            foreach (var badge in (badges ?? []).Where(b => b.IsUnlocked).OrderByDescending(b => b.AchievedTier).Take(4))
            {
                var name = Centered(badge.Title, "VfCaption");
                name.MaxLines = 2;
                row.Add(new VerticalStackLayout
                {
                    WidthRequest = 88,
                    Spacing = 4,
                    Children = { new Image { Source = BadgesPage.MedalImage(badge.AchievedTier), WidthRequest = 64, HeightRequest = 64 }, name }
                });
            }

            Body.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row });
        }

        Body.Add(Row("tab_league.png", AppStrings.SeeAll + ": " + AppStrings.ProfileBadges, "badges"));
        Body.Add(Row("flashy_thinking.png", AppStrings.ProfileSkills, "personalization"));

        if (streaks is { Count: > 0 })
        {
            Body.Add(new SectionHeader { Title = AppStrings.ProfileFriendStreaks });
            foreach (var streak in streaks)
            {
                Body.Add(Row("flame.png", $"{streak.FriendDisplayName} · {string.Format(AppStrings.StreakDays, streak.EffectiveStreak)}", "friend-engagement"));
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
