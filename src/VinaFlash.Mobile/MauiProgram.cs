using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Infrastructure.Local;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.Services.Speaking;
using VinaFlash.Mobile.ViewModels;
using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        CrashReports.Start();
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseSkiaSharp()
            .ConfigureMauiHandlers(handlers =>
            {
                handlers.AddHandler<Label, RoomyLabelHandler>();
                handlers.AddHandler<Button, RoomyButtonHandler>();
#if WINDOWS
                handlers.AddHandler<ContentPage, Platforms.Windows.QuietPageHandler>();
#endif
#if VF_APPLE
                handlers.AddHandler<Entry, Platforms.Apple.EnglishEntryHandler>();
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Nunito-Regular.ttf", "NunitoRegular");
                fonts.AddFont("Nunito-SemiBold.ttf", "NunitoSemiBold");
                fonts.AddFont("Nunito-Bold.ttf", "NunitoBold");
                fonts.AddFont("Nunito-ExtraBold.ttf", "NunitoExtraBold");
                fonts.AddFont("Nunito-Black.ttf", "NunitoBlack");
            });

#if WINDOWS
        Platforms.Windows.QuietListItems.Attach();
        Platforms.Windows.PlainTextBox.Attach();
        Platforms.Windows.CanvasSweep.Attach();
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // 1. Đăng ký tầng Application + SQLite Local Infrastructure + Platform Services
        var dbPath = Path.Combine(AppFolders.Data, "vinaflash.db3");
        builder.Services.AddLocalInfrastructure(dbPath);
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        // Máy chủ cần biết hệ máy và phiên bản để trả lời đúng cho từng bản app
        http.DefaultRequestHeaders.Add("X-App-Platform", ThisDevice.Platform);
        http.DefaultRequestHeaders.Add("X-App-Version", AppInfo.Current.VersionString);
        builder.Services.AddSingleton(http);
        builder.Services.AddSingleton<ITokenStorageService, MauiSecureTokenStorageService>();
        builder.Services.AddSingleton<MauiTextToSpeechService>();
        builder.Services.AddSingleton<Application.Speaking.IClipPlayer, ClipPlayer>();
        builder.Services.AddSingleton<ITextToSpeechService>(s => new Application.Speaking.RecordedVoice(
            s.GetRequiredService<MauiTextToSpeechService>(), s.GetRequiredService<Application.Speaking.IClipPlayer>(), s.GetRequiredService<Application.Effects.SoundGate>(),
            () => s.GetRequiredService<IAppPreferencesService>().NaturalVoice, ClipPlayer.OpenBookAsync));
        builder.Services.AddSingleton<IAppPreferencesService, MauiAppPreferencesService>();
        builder.Services.AddSingleton<IDailyReminderService, MauiDailyReminderService>();
        builder.Services.AddSingleton<IAutoSyncCoordinator, AutoSyncCoordinator>();
        builder.Services.AddSingleton<Services.Updates.AppUpdates>();
#if ANDROID
        builder.Services.AddSingleton<Services.Updates.IUpdateInstaller, Platforms.Android.ApkInstaller>();
        builder.Services.AddSingleton<Services.Updates.IStoreUpdates, Services.Updates.NoInstaller>();
#elif WINDOWS
        builder.Services.AddSingleton<Services.Updates.IUpdateInstaller, Platforms.Windows.SetupInstaller>();
        builder.Services.AddSingleton<Services.Updates.IStoreUpdates, Platforms.Windows.WindowsStoreUpdates>();
#else
        builder.Services.AddSingleton<Services.Updates.IUpdateInstaller, Services.Updates.NoInstaller>();
        builder.Services.AddSingleton<Services.Updates.IStoreUpdates, Services.Updates.NoInstaller>();
#endif
        builder.Services.AddSingleton<MyAvatar>();
        builder.Services.AddSingleton<Services.Learner.LearnerGate>();
        builder.Services.AddSingleton<Services.Learner.VoiceBoxStore>();
        builder.Services.AddSingleton<Services.LocalEraser>();
        builder.Services.AddSingleton<VinaFlash.Application.Energy.IBootClock, Services.Energy.BootClock>();
        builder.Services.AddSingleton<Services.Energy.LessonGate>();
        builder.Services.AddSingleton<Services.Plans.PlanStore>();
        builder.Services.AddSingleton<IVfOverlayService, VfOverlayService>();
        builder.Services.AddSingleton<IVfDialogService, VfDialogService>();
        builder.Services.AddSingleton<IReduceMotionService, MauiReduceMotionService>();
        builder.Services.AddSingleton<IHapticFeedbackService, MauiHapticFeedbackService>();
        builder.Services.AddSingleton<VinaFlash.Application.Effects.SoundGate>();
        builder.Services.AddSingleton<ISoundEffectService, MauiSoundEffectService>();
        builder.Services.AddSingleton<IChestLauncher, ChestLauncher>();
        builder.Services.AddSingleton<ICeremonyLauncher, CeremonyLauncher>();
        builder.Services.AddSingleton<IRewardCelebrationHost, RewardCelebrationHost>();
        builder.Services.AddSingleton<ISpeechRecognizer, MauiSpeechRecognizer>();
        builder.Services.AddSingleton<ITempAudioPlaybackService, MauiTempAudioPlaybackService>();
        builder.Services.AddSingleton<OfflineContentPackStore>();

        // 2. Đăng ký Shell & App
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton<App>();

        // 3. Đăng ký ViewModels
        builder.Services.AddSingleton<LearnViewModel>();
        builder.Services.AddSingleton<DecksViewModel>();
        builder.Services.AddSingleton<StatsViewModel>();
        builder.Services.AddTransient<DeckDetailViewModel>();
        builder.Services.AddTransient<CardEditorViewModel>();
        builder.Services.AddTransient<StudyViewModel>();
        builder.Services.AddTransient<LessonPlayerViewModel>();
        builder.Services.AddTransient<PlacementTestViewModel>();
        builder.Services.AddTransient<ShadowingViewModel>();
        builder.Services.AddTransient<PracticeCenterViewModel>();
        builder.Services.AddTransient<CharacterViewModel>();
        builder.Services.AddTransient<PublicProfileViewModel>();
        builder.Services.AddTransient<PersonalizationViewModel>();
        builder.Services.AddTransient<RichContentLibraryViewModel>();
        builder.Services.AddTransient<NotificationSettingsViewModel>();
        builder.Services.AddTransient<AiTutorViewModel>();
        builder.Services.AddTransient<BongViewModel>();
        builder.Services.AddTransient<PrivacyComplianceViewModel>();

        // 4. Đăng ký Views
        builder.Services.AddSingleton<LearnPage>();
        builder.Services.AddTransient<DecksPage>();
        builder.Services.AddTransient<StatsPage>();
        builder.Services.AddSingleton<PracticePage>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddSingleton<IHomeSnapshotService, VinaFlash.Infrastructure.Local.Services.HomeSnapshotService>();
        builder.Services.AddTransient<StreakPage>();
        builder.Services.AddTransient<AuthPage>();
        builder.Services.AddTransient<PasswordPage>();
        builder.Services.AddTransient<OnboardingPage>();
        builder.Services.AddTransient<DeckDetailPage>();
        builder.Services.AddTransient<CardEditorPage>();
        builder.Services.AddTransient<StudyPage>();
        builder.Services.AddTransient<LessonPlayerPage>();
        builder.Services.AddTransient<PlacementTestPage>();
        builder.Services.AddTransient<LeaguePage>();
        builder.Services.AddTransient<ShopPage>();
        builder.Services.AddTransient<ShadowingPage>();
        builder.Services.AddTransient<PracticeCenterPage>();
        builder.Services.AddTransient<CharacterPage>();
        builder.Services.AddTransient<BadgesPage>();
        builder.Services.AddTransient<InvitePage>();
        builder.Services.AddTransient<QuestsPage>();
        builder.Services.AddTransient<FriendsPage>();
        builder.Services.AddTransient<PublicProfilePage>();
        builder.Services.AddTransient<SocialPage>();
        builder.Services.AddTransient<FriendEngagementPage>();
        builder.Services.AddTransient<SeasonalEventsPage>();
        builder.Services.AddTransient<PersonalizationPage>();
        builder.Services.AddTransient<RichContentLibraryPage>();
        builder.Services.AddTransient<NotificationSettingsPage>();
        builder.Services.AddTransient<AiTutorPage>();
        builder.Services.AddTransient<BongPage>();
        builder.Services.AddTransient<PrivacyCompliancePage>();
#if DEBUG || VF_LAB
        builder.Services.AddTransient<Views.DevTools.RewardPlaygroundPage>();
        builder.Services.AddTransient<Views.DevTools.ComponentGalleryPage>();
        builder.Services.AddTransient<Views.DevTools.EffectsLabPage>();
#endif

        ConfigureMinimalistInputHandlers();
        TestId.Attach();

        return builder.Build();
    }

    /// <summary>
    /// Bỏ đường gạch chân mặc định của Android EditText/SearchBar để ô nhập liệu sạch, không bị viền kép.
    /// </summary>
    private static void ConfigureMinimalistInputHandlers()
    {
#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
        {
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
        });
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("OnlySignInAutofills", (handler, entry) => Autofill(handler.PlatformView, (entry as Entry)?.ClassId == SignInField));
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("OnlySignInAutofills", (handler, _) => Autofill(handler.PlatformView, false));

        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
        {
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
        });
#endif
    }

    /// <summary>Ô email, mật khẩu: app giữ mật khẩu của điện thoại được phép điền hộ.</summary>
    internal const string SignInField = "sign-in";

#if ANDROID
    // App giữ mật khẩu bật bảng gợi ý che mất ô trả lời và ô trò chuyện, nên chỉ mời nó ở trang đăng nhập
    private static void Autofill(Android.Views.View field, bool wanted)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26)) field.ImportantForAutofill = wanted ? Android.Views.ImportantForAutofill.Auto : Android.Views.ImportantForAutofill.No;
    }
#endif
}
