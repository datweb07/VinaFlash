using VinaFlash.Application.Services;
using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Components.PageTransitions.Attach(this);

        // Đăng ký route điều hướng chi tiết
        Routing.RegisterRoute(nameof(DeckDetailPage), typeof(DeckDetailPage));
        Routing.RegisterRoute(nameof(CardEditorPage), typeof(CardEditorPage));
        Routing.RegisterRoute(nameof(StudyPage), typeof(StudyPage));
        Routing.RegisterRoute("lessonplayer", typeof(LessonPlayerPage));
        Routing.RegisterRoute("placement", typeof(PlacementTestPage));
        Routing.RegisterRoute("shop", typeof(ShopPage));
        if (Services.ThisDevice.MaySell)
        {
            Routing.RegisterRoute("topup", typeof(TopUpPage));
            Routing.RegisterRoute("topup-history", typeof(TopUpHistoryPage));
            Routing.RegisterRoute("payment", typeof(PaymentPage));
            Routing.RegisterRoute("plans", typeof(PlansPage));
        }

        Routing.RegisterRoute("shadowing", typeof(ShadowingPage));
        Routing.RegisterRoute("sounds", typeof(SoundsPage));
        Routing.RegisterRoute("unit-guide", typeof(UnitGuidePage));
        Routing.RegisterRoute("sound-quiz", typeof(SoundQuizPage));
        Routing.RegisterRoute("practice-center", typeof(PracticeCenterPage));
        Routing.RegisterRoute("character", typeof(CharacterPage));
        Routing.RegisterRoute("friends", typeof(FriendsPage));
        Routing.RegisterRoute("invite", typeof(InvitePage));
        Routing.RegisterRoute("public-profile", typeof(PublicProfilePage));
        Routing.RegisterRoute("friend-engagement", typeof(FriendEngagementPage));
        Routing.RegisterRoute("seasonal-events", typeof(SeasonalEventsPage));
        Routing.RegisterRoute("personalization", typeof(PersonalizationPage));
        Routing.RegisterRoute("rich-content", typeof(RichContentLibraryPage));
        Routing.RegisterRoute("notifications", typeof(NotificationSettingsPage));
        Routing.RegisterRoute("ai-tutor", typeof(AiTutorPage));
        Routing.RegisterRoute("privacy-compliance", typeof(PrivacyCompliancePage));
        Routing.RegisterRoute("decks", typeof(DecksPage));
        Routing.RegisterRoute("stats", typeof(StatsPage));
        Routing.RegisterRoute("profile", typeof(ProfilePage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
        Routing.RegisterRoute("licenses", typeof(LicensesPage));
        Routing.RegisterRoute("auth", typeof(AuthPage));
        Routing.RegisterRoute("password", typeof(PasswordPage));
        Routing.RegisterRoute("streak", typeof(StreakPage));
        Routing.RegisterRoute("onboarding", typeof(OnboardingPage));
        Routing.RegisterRoute("badges", typeof(BadgesPage));

        // Route của bản cũ: chuyển hướng sang tab mới
        foreach (var (legacy, target) in AppRoutes.Legacy)
        {
            Routing.RegisterRoute(legacy, new RedirectRouteFactory(target));
        }

#if DEBUG || VF_LAB
        Routing.RegisterRoute("reward-playground", typeof(Views.DevTools.RewardPlaygroundPage));
        Routing.RegisterRoute("component-gallery", typeof(Views.DevTools.ComponentGalleryPage));
        Routing.RegisterRoute("effects-lab", typeof(Views.DevTools.EffectsLabPage));
#endif
    }
}
