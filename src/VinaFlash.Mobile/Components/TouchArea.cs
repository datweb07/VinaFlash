using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Vùng chạm dùng trong XAML thay cho TapGestureRecognizer trần: nội dung lún xuống khi nhấn, rung nhẹ,
/// trình đọc màn hình thấy đây là nút.
/// </summary>
[ContentProperty(nameof(Face))]
public sealed class TouchArea : Grid
{
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(TouchArea));
    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(TouchArea));
    public static readonly BindableProperty DescriptionProperty = BindableProperty.Create(nameof(Description), typeof(string), typeof(TouchArea), string.Empty,
        propertyChanged: (b, _, value) => SemanticProperties.SetDescription(((TouchArea)b)._button, (string?)value ?? string.Empty));

    private readonly Button _button = new() { BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0, MinimumHeightRequest = 0, MinimumWidthRequest = 0, ZIndex = 1 };
    private View? _face;

    public TouchArea()
    {
        _button.Clicked += (_, _) =>
        {
            if (Command?.CanExecute(CommandParameter) == true) Command.Execute(CommandParameter);
        };
        Add(_button);
    }

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

    /// <summary>Phần nhìn thấy và lún xuống. Chỉ đặt một lần.</summary>
    public View? Face
    {
        get => _face;
        set
        {
            if (value is null || _face is not null) return;
            _face = value;
            Insert(0, value);
            PressBehavior.Attach(_button, value);
        }
    }
}
