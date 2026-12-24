namespace VinaFlash.Mobile.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        this.InitializeComponent();
#if DEBUG || VF_LAB
        UnhandledException += (_, e) =>
        {
            if (Environment.GetEnvironmentVariable("VF_LOG") is { } log) File.AppendAllText(log, e.Exception + Environment.NewLine);
        };
#endif
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
