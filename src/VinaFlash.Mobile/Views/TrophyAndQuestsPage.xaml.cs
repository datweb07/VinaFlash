using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class TrophyAndQuestsPage : ContentPage
{
    private readonly TrophyAndQuestsViewModel _viewModel;

    public TrophyAndQuestsPage(TrophyAndQuestsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;

        ShareImageButton.Command = new Command(async () => await CaptureAndShareCardAsync());
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    /// <summary>
    /// Chụp thẻ thành tích thành ảnh PNG tạm trong CacheDirectory và mở hộp thoại chia sẻ native của OS.
    /// </summary>
    private async Task CaptureAndShareCardAsync()
    {
        try
        {
            var capture = await ShareableAchievementCard.CaptureAsync();
            if (capture is null) return;

            string filePath = Path.Combine(FileSystem.CacheDirectory, $"vinaflash_achievement_{Guid.NewGuid():N}.png");
            await using (var fs = File.Create(filePath))
            {
                await capture.CopyToAsync(fs, ScreenshotFormat.Png);
            }

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Chia sẻ thành tích VinaFlash",
                File = new ShareFile(filePath)
            });
        }
        catch
        {
            // Bỏ qua nhẹ nhàng nếu người dùng hủy chia sẻ hoặc nền tảng không hỗ trợ
        }
    }
}
