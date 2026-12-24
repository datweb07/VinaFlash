using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class FriendsPage : ContentPage, IQueryAttributable
{
    // Cài đặt → Quyền riêng tư mở thẳng mục riêng tư hồ sơ
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() == "privacy")
        {
            _viewModel.SelectTabCommand.Execute("Privacy");
        }
    }

    private readonly FriendsViewModel _viewModel;

    public FriendsPage(FriendsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
