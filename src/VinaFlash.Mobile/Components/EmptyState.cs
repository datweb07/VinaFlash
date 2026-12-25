using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>Màn trống, lỗi hoặc mất mạng: Flashy làm mẫu, một câu ngắn và việc nên làm tiếp.</summary>
public sealed class EmptyState : ContentView
{
    public static readonly BindableProperty MoodProperty = Prop(nameof(Mood), FlashyMood.Think);
    public static readonly BindableProperty TitleProperty = Prop(nameof(Title), string.Empty);
    public static readonly BindableProperty DescriptionProperty = Prop(nameof(Description), string.Empty);
    public static readonly BindableProperty ActionTextProperty = Prop(nameof(ActionText), string.Empty);
    public static readonly BindableProperty ActionCommandProperty = BindableProperty.Create(nameof(ActionCommand), typeof(ICommand), typeof(EmptyState),
        propertyChanged: (b, _, value) => ((EmptyState)b)._action.Command = (ICommand?)value);

    private readonly ContentView _stage = new() { HeightRequest = 150, HorizontalOptions = LayoutOptions.Center };
    private readonly Label _title = new() { HorizontalTextAlignment = TextAlignment.Center };
    private readonly Label _description = new() { HorizontalTextAlignment = TextAlignment.Center };
    private readonly PrimaryButton _action = new() { WidthRequest = 280, Margin = new Thickness(0, DesignTokens.Space8, 0, 0) };

    public EmptyState()
    {
        _title.SetDynamicResource(StyleProperty, "VfHeading");
        _description.SetDynamicResource(StyleProperty, "VfBody");
        Content = new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            MaximumWidthRequest = 342,
            Spacing = DesignTokens.Space12,
            Padding = DesignTokens.Space24,
            Children = { _stage, _title, _description, _action }
        };
        Apply();
        Loaded += (_, _) => Pose();
    }

    public FlashyMood Mood { get => (FlashyMood)GetValue(MoodProperty); set => SetValue(MoodProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string ActionText { get => (string)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }
    public ICommand? ActionCommand { get => (ICommand?)GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

    private static BindableProperty Prop<T>(string name, T value) =>
        BindableProperty.Create(name, typeof(T), typeof(EmptyState), value, propertyChanged: (b, _, _) => ((EmptyState)b).Apply());

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(IsVisible)) Pose();
    }

    private void Apply()
    {
        _title.Text = Title;
        _description.Text = Description;
        // Ràng buộc với ErrorMessage thì lúc chưa có lỗi là null
        _description.IsVisible = !string.IsNullOrEmpty(Description);
        _action.Text = ActionText;
        _action.IsVisible = !string.IsNullOrEmpty(ActionText);
    }

    /// <summary>Nằm sẵn trong trang mà chưa hiện thì chưa nạp hoạt họa. Dáng lặp được thì lặp, còn lại diễn một lần rồi nghỉ.</summary>
    private void Pose() => Safely.Run(() => PoseAsync());

    private async Task PoseAsync()
    {
        if (!IsLoaded || !IsVisible)
        {
            if (!IsVisible) _stage.Content = null;
            return;
        }

        if (_stage.Content is not null) return;
        bool rests = FlashyView.Rests(Mood);
        var flashy = new FlashyView(150, rests ? Mood : FlashyMood.Idle, canTap: true);
        _stage.Content = flashy;
        if (!rests) await flashy.PlayAsync(Mood);
    }
}
