using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Đăng ký route điều hướng chi tiết
        Routing.RegisterRoute(nameof(DeckDetailPage), typeof(DeckDetailPage));
        Routing.RegisterRoute(nameof(CardEditorPage), typeof(CardEditorPage));
        Routing.RegisterRoute(nameof(StudyPage), typeof(StudyPage));
        Routing.RegisterRoute("lessonplayer", typeof(LessonPlayerPage));
        Routing.RegisterRoute("placement", typeof(PlacementTestPage));
        Routing.RegisterRoute("leaderboard", typeof(LeaderboardPage));
        Routing.RegisterRoute("shop", typeof(ShopPage));
        Routing.RegisterRoute("shadowing", typeof(ShadowingPage));
        Routing.RegisterRoute("practice-center", typeof(PracticeCenterPage));
        Routing.RegisterRoute("character", typeof(CharacterPage));
        Routing.RegisterRoute("trophy-quests", typeof(TrophyAndQuestsPage));
        Routing.RegisterRoute("friends", typeof(FriendsPage));
        Routing.RegisterRoute("public-profile", typeof(PublicProfilePage));
        Routing.RegisterRoute("feed", typeof(FeedPage));
        Routing.RegisterRoute("friend-engagement", typeof(FriendEngagementPage));
        Routing.RegisterRoute("seasonal-events", typeof(SeasonalEventsPage));
        Routing.RegisterRoute("personalization", typeof(PersonalizationPage));
        Routing.RegisterRoute("rich-content", typeof(RichContentLibraryPage));
        Routing.RegisterRoute("notifications", typeof(NotificationSettingsPage));
        Routing.RegisterRoute("ai-tutor", typeof(AiTutorPage));
        Routing.RegisterRoute("privacy-compliance", typeof(PrivacyCompliancePage));
#if DEBUG
        Routing.RegisterRoute("reward-playground", typeof(Views.Debug.RewardPlaygroundPage));
        Routing.RegisterRoute("component-gallery", typeof(Views.Debug.ComponentGalleryPage));
#endif
    }
}
