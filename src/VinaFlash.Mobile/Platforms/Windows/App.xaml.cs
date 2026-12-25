namespace VinaFlash.Mobile.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        this.InitializeComponent();
        UnhandledException += (_, e) => VinaFlash.Mobile.Services.CrashReports.Save(e.Exception, "windows");
#if DEBUG || VF_LAB
        UnhandledException += (_, e) =>
        {
            if (Environment.GetEnvironmentVariable("VF_LOG") is { } log) File.AppendAllText(log, e.Exception + Environment.NewLine);
        };
#endif
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
