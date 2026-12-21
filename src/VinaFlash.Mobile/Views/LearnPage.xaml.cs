using System.Windows.Input;

namespace VinaFlash.Mobile.Views;

public partial class LearnPage : ContentPage
{
    public ICommand GoToReviewCommand { get; }

    public LearnPage()
    {
        GoToReviewCommand = new Command(async () => await Shell.Current.GoToAsync("//review"));
        InitializeComponent();
        BindingContext = this;
    }
}
