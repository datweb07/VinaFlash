using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

public partial class TopStatsBar : ContentView
{
    public static readonly BindableProperty ShowLanguageProperty = BindableProperty.Create(
        nameof(ShowLanguage), typeof(bool), typeof(TopStatsBar), false);

    public static readonly BindableProperty LanguageLabelProperty = BindableProperty.Create(
        nameof(LanguageLabel), typeof(string), typeof(TopStatsBar), "Tiếng Anh");

    public static readonly BindableProperty StreakProperty = BindableProperty.Create(
        nameof(Streak), typeof(int), typeof(TopStatsBar), 0);

    public static readonly BindableProperty XpProperty = BindableProperty.Create(
        nameof(Xp), typeof(int), typeof(TopStatsBar), 0);

    public static readonly BindableProperty HeartsProperty = BindableProperty.Create(
        nameof(Hearts), typeof(int), typeof(TopStatsBar), 5);

    public static readonly BindableProperty ShowHeartsProperty = BindableProperty.Create(
        nameof(ShowHearts), typeof(bool), typeof(TopStatsBar), true);

    public static readonly BindableProperty CoinsProperty = BindableProperty.Create(
        nameof(Coins), typeof(int), typeof(TopStatsBar), 0);

    public static readonly BindableProperty GemsProperty = BindableProperty.Create(
        nameof(Gems), typeof(int), typeof(TopStatsBar), 0);

    public static readonly BindableProperty ShowWalletProperty = BindableProperty.Create(
        nameof(ShowWallet), typeof(bool), typeof(TopStatsBar), true);

    public static readonly BindableProperty OpenShopCommandProperty = BindableProperty.Create(
        nameof(OpenShopCommand), typeof(ICommand), typeof(TopStatsBar));

    public bool ShowLanguage
    {
        get => (bool)GetValue(ShowLanguageProperty);
        set => SetValue(ShowLanguageProperty, value);
    }

    public string LanguageLabel
    {
        get => (string)GetValue(LanguageLabelProperty);
        set => SetValue(LanguageLabelProperty, value);
    }

    public int Streak
    {
        get => (int)GetValue(StreakProperty);
        set => SetValue(StreakProperty, value);
    }

    public int Xp
    {
        get => (int)GetValue(XpProperty);
        set => SetValue(XpProperty, value);
    }

    public int Hearts
    {
        get => (int)GetValue(HeartsProperty);
        set => SetValue(HeartsProperty, value);
    }

    public bool ShowHearts
    {
        get => (bool)GetValue(ShowHeartsProperty);
        set => SetValue(ShowHeartsProperty, value);
    }

    public int Coins
    {
        get => (int)GetValue(CoinsProperty);
        set => SetValue(CoinsProperty, value);
    }

    public int Gems
    {
        get => (int)GetValue(GemsProperty);
        set => SetValue(GemsProperty, value);
    }

    public bool ShowWallet
    {
        get => (bool)GetValue(ShowWalletProperty);
        set => SetValue(ShowWalletProperty, value);
    }

    public ICommand? OpenShopCommand
    {
        get => (ICommand?)GetValue(OpenShopCommandProperty);
        set => SetValue(OpenShopCommandProperty, value);
    }

    public ICommand OpenProfileCommand { get; } = new Command(() => _ = Shell.Current?.GoToAsync("profile"));

    public TopStatsBar()
    {
        InitializeComponent();
    }

    private async void OnWalletTapped(object? sender, TappedEventArgs e)
    {
        if (OpenShopCommand?.CanExecute(null) == true)
        {
            OpenShopCommand.Execute(null);
            return;
        }

        if (Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("shop");
        }
    }
}
