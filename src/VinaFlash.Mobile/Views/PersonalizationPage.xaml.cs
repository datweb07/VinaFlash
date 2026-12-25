using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Personalization;
using VinaFlash.Mobile.Components.Personalization;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PersonalizationPage : ContentPage
{
    private readonly PersonalizationViewModel _viewModel;
    private readonly RadarChartDrawable _radarDrawable = new();

    public PersonalizationPage(PersonalizationViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;

        RadarChartCanvas.Drawable = _radarDrawable;

        _viewModel.RadarUpdated += OnRadarUpdated;
        _viewModel.ShareCardRequested += OnShareCardRequested;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }

    private void OnRadarUpdated(object? sender, RadarSkillScoresDto scores)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _radarDrawable.Scores = scores;
            RadarChartCanvas.Invalidate();
        });
    }

    private void OnShareCardRequested(object? sender, EventArgs e) => Safely.Run(() => OnShareCardRequestedAsync(sender, e));

    private async Task OnShareCardRequestedAsync(object? sender, EventArgs e)
    {
        try
        {
            var screenshot = await ProficiencyShareCard.CaptureAsync();
            if (screenshot is null) return;

            string tempPath = Path.Combine(FileSystem.CacheDirectory, $"vinaflash_proficiency_{DateTime.UtcNow:yyyyMMddHHmmss}.png");
            await using (var source = await screenshot.OpenReadAsync(ScreenshotFormat.Png))
            await using (var dest = File.Create(tempPath))
            {
                await source.CopyToAsync(dest);
            }

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = AppStrings.ChiaSeUocLuongTrinhDo,
                File = new ShareFile(tempPath)
            });
        }
        catch
        {
            // Bỏ qua an toàn nếu nền tảng không hỗ trợ chụp view
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.RadarUpdated -= OnRadarUpdated;
        _viewModel.ShareCardRequested -= OnShareCardRequested;
    }
}
