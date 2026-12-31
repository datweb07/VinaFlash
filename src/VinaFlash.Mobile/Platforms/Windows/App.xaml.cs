namespace VinaFlash.Mobile.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        if (VinaFlash.Mobile.Platforms.Windows.MainWindow.AnotherIsRunning()) Environment.Exit(0);
        this.InitializeComponent();
        VinaFlash.Mobile.Platforms.Windows.CrashWatch.Start();
        UnhandledException += (_, e) => VinaFlash.Mobile.Services.CrashReports.Save(e.Exception, "windows");
#if DEBUG || VF_LAB
        UnhandledException += (_, e) =>
        {
            if (Environment.GetEnvironmentVariable("VF_LOG") is { } log) VinaFlash.Mobile.Views.DevTools.LabMemory.Write(log, e.Exception + Environment.NewLine);
        };
#endif
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
