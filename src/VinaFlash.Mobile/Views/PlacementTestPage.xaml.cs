using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PlacementTestPage : ContentPage
{
    private readonly PlacementTestViewModel _vm;

    public PlacementTestPage(PlacementTestViewModel vm, ISoundEffectService sound, IHapticFeedbackService haptic)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = _vm;
        _vm.QuestionLoaded += () => Dispatcher.Dispatch(() => _ = Motion.SlideIn(Exercise));
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(PlacementTestViewModel.IsCompleted) || !_vm.IsCompleted) return;
            sound.Play(SoundEffect.AllDone);
            haptic.Play(HapticEffect.Milestone);
            var flashy = new FlashyView(150);
            ResultStage.Content = flashy;
            _ = flashy.PlayAsync(FlashyMood.Celebrate);
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _vm.LoadCommand.ExecuteAsync(null));
    }
}
