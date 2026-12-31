using VinaFlash.Application.Services;
using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile;

public partial class AppShell : Shell
{
    /// <summary>
    /// Khung chính của app. Không dùng Shell.Current: khi cửa sổ Bắt chữ trên Windows đang ở trên cùng thì nó ném lỗi
    /// ở mọi việc đang chạy của cửa sổ chính. Máy chỉ có một cửa sổ thì hai cách như nhau.
    /// </summary>
    public static Shell Main => Microsoft.Maui.Controls.Application.Current?.Windows.Select(w => w.Page).OfType<Shell>().FirstOrDefault()!;

    public AppShell()
    {
        InitializeComponent();
        Components.PageTransitions.Attach(this);
#if ANDROID
        // Có bàn phím rời thì Android tô sáng khung đang giữ tiêu điểm: khung này to bằng cả app nên mọi trang trắng đục đi
        HandlerChanged += (_, _) =>
        {
            if (Handler?.PlatformView is Android.Views.View frame && OperatingSystem.IsAndroidVersionAtLeast(26)) frame.DefaultFocusHighlightEnabled = false;
        };
#endif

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
        Routing.RegisterRoute("ai-tutor", typeof(BongPage));
        Routing.RegisterRoute("roleplay", typeof(AiTutorPage));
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
        Routing.RegisterRoute("growing-stories", typeof(GrowingStoriesPage));
        Routing.RegisterRoute("growing-story", typeof(GrowingStoryPage));
        Routing.RegisterRoute("events", typeof(EventsPage));
        Routing.RegisterRoute("event", typeof(EventPage));
        Routing.RegisterRoute("phao", typeof(PhaoPage));
        Routing.RegisterRoute("cando", typeof(CanDoPage));
        Routing.RegisterRoute("capture", typeof(CapturePage));
        Routing.RegisterRoute("first-minute", typeof(FirstMinutePage));
        Routing.RegisterRoute("heard-as", typeof(HeardAsPage));
        Routing.RegisterRoute("real-ear", typeof(RealEarPage));
        Routing.RegisterRoute("comeback", typeof(ComebackPage));
        Routing.RegisterRoute("voice-box", typeof(VoiceBoxPage));
        Routing.RegisterRoute("pair", typeof(PairPage));
        Routing.RegisterRoute("corner", typeof(CornerPage));
        Routing.RegisterRoute("teach", typeof(TeachPage));
        Routing.RegisterRoute("nghe-diary", typeof(DiaryPageView));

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

    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds(700);
    private string _opened = "";
    private DateTime _openedAt;

    /// <summary>Bấm đúp vào một dòng chỉ mở trang đó một lần, không bắt người dùng lui hai lần.</summary>
    protected override void OnNavigating(ShellNavigatingEventArgs args)
    {
        base.OnNavigating(args);
        if (args.Source != ShellNavigationSource.Push) return;
        string page = args.Target.Location.OriginalString.Split('/')[^1];
        if (args.CanCancel && page == _opened && DateTime.UtcNow - _openedAt < DoubleClick) args.Cancel();
        (_opened, _openedAt) = (page, DateTime.UtcNow);
    }

    // Trang mở lần đầu dựng lâu: tính từ lúc hiện xong, vì cú bấm thứ hai vẫn đang xếp hàng ở trang cũ
    protected override void OnNavigated(ShellNavigatedEventArgs args)
    {
        base.OnNavigated(args);
        if (args.Source == ShellNavigationSource.Push) _openedAt = DateTime.UtcNow;
        if (Navigation.NavigationStack.Count <= 1) Services.Tidying.WhenAtRest();
        else Services.Tidying.Cancel();
    }
}
