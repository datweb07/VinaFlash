using CommunityToolkit.Maui;
using EnglishFlash.Infrastructure.Local;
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

        // 1. Đăng ký tầng Application + SQLite Local Infrastructure
        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "englishflash.db3");
        builder.Services.AddLocalInfrastructure(dbPath);

        // 2. Đăng ký Shell & App
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton<App>();

        // 3. Đăng ký ViewModels
        builder.Services.AddSingleton<DecksViewModel>();
        builder.Services.AddTransient<DeckDetailViewModel>();
        builder.Services.AddTransient<CardEditorViewModel>();

        // 4. Đăng ký Views
        builder.Services.AddSingleton<DecksPage>();
        builder.Services.AddTransient<DeckDetailPage>();
        builder.Services.AddTransient<CardEditorPage>();

        return builder.Build();
    }
}
