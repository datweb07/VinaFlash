using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LessonPlayerPage : ContentPage
{
    public LessonPlayerPage(LessonPlayerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
