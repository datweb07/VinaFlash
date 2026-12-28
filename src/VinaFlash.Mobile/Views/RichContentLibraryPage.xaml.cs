using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class RichContentLibraryPage : ContentPage, IQueryAttributable
{
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() is { Length: > 0 } name)
        {
            _viewModel.SelectTabCommand.Execute(name);
        }
    }

    private readonly RichContentLibraryViewModel _viewModel;

    public RichContentLibraryPage(RichContentLibraryViewModel viewModel)
    {
        InitializeComponent();
#if VF_APPLE
        Platforms.Apple.EdgeBack.Guard(this);
#endif
        _viewModel = viewModel;
        BindingContext = _viewModel;
        GrowingRow.IsVisible = IPlatformApplication.Current!.Services.GetRequiredService<Services.Learner.LearnerGate>().IsOn(VinaFlash.Application.Learner.LearnerFeatures.GrowingStory);
        GrowingRow.Command = new Command(() => _ = Shell.Current.GoToAsync("growing-stories"));
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_viewModel.ActiveTab)) Safely.Run(async () => await Lookup.HideSoftInputAsync(CancellationToken.None)); // rời thẻ từ điển thì cất bàn phím
        };
        _viewModel.LineTold += () => Safely.Run(ShowLatestAsync);
    }

    /// <summary>Đợi câu mới xếp xong chỗ rồi mới biết cuộn tới đâu.</summary>
    private async Task ShowLatestAsync()
    {
        await Task.Delay(120);
        if (Reader.ContentSize.Height > Reader.Height) await Reader.ScrollToAsync(0, Reader.ContentSize.Height - Reader.Height, !Motion.Reduced);
    }

    /// <summary>Nút Quay lại của máy làm đúng việc của mũi tên trên trang: đang đọc truyện thì về danh sách.</summary>
    protected override bool OnBackButtonPressed()
    {
        _viewModel.GoBackCommand.Execute(null);
        return true;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
