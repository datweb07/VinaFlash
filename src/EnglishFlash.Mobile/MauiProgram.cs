using CommunityToolkit.Maui;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Infrastructure.Local;
using EnglishFlash.Mobile.Services;
using EnglishFlash.Mobile.ViewModels;
using EnglishFlash.Mobile.Views;
using Microsoft.Extensions.Logging;

namespace EnglishFlash.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // 1. Đăng ký tầng Application + SQLite Local Infrastructure + Platform Services
        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "englishflash.db3");
        builder.Services.AddLocalInfrastructure(dbPath);
        builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(90) });
        builder.Services.AddSingleton<ITokenStorageService, MauiSecureTokenStorageService>();
        builder.Services.AddSingleton<ITextToSpeechService, MauiTextToSpeechService>();

        // 2. Đăng ký Shell & App
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton<App>();

        // 3. Đăng ký ViewModels
        builder.Services.AddSingleton<DecksViewModel>();
        builder.Services.AddSingleton<StatsViewModel>();
        builder.Services.AddSingleton<AccountViewModel>();
        builder.Services.AddTransient<DeckDetailViewModel>();
        builder.Services.AddTransient<CardEditorViewModel>();
        builder.Services.AddTransient<StudyViewModel>();

        // 4. Đăng ký Views
        builder.Services.AddSingleton<DecksPage>();
        builder.Services.AddSingleton<StatsPage>();
        builder.Services.AddSingleton<AccountPage>();
        builder.Services.AddTransient<DeckDetailPage>();
        builder.Services.AddTransient<CardEditorPage>();
        builder.Services.AddTransient<StudyPage>();

        return builder.Build();
    }
}
