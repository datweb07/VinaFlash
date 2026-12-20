using EnglishFlash.Mobile.Views;

namespace EnglishFlash.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Đăng ký route điều hướng chi tiết (sẽ thêm route StudyPage ở Bước 4)
        Routing.RegisterRoute(nameof(DeckDetailPage), typeof(DeckDetailPage));
        Routing.RegisterRoute(nameof(CardEditorPage), typeof(CardEditorPage));
    }
}
