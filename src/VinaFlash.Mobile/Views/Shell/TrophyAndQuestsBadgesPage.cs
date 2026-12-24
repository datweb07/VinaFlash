using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

/// <summary>"Xem tất cả" huy hiệu từ Hồ sơ: mở trang Nhiệm vụ ở sẵn mục Tủ Huy hiệu.</summary>
public sealed class TrophyAndQuestsBadgesPage : ContentPage
{
    public TrophyAndQuestsBadgesPage(TrophyAndQuestsViewModel viewModel)
    {
        Shell.SetNavBarIsVisible(this, false);
        Loaded += async (_, _) =>
        {
            viewModel.SelectTrophyTabCommand.Execute(null);
            await Shell.Current.GoToAsync("//quests");
        };
    }
}
