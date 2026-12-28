using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Hộp thoại giữa màn hình cho việc phải quyết định ngay, tối đa hai nút.
/// Việc nguy hiểm: nút an toàn nổi bật ở trên, nút thực hiện viền đỏ ở dưới, chạm ra ngoài là hủy.
/// </summary>
public sealed class VfDialogPage : VfOverlayPage
{
    private const string WarningIcon = "M13,14H11V9H13M13,18H11V16H13M1,21H23L12,2L1,21Z";

    private readonly Border _card;
    private readonly VerticalStackLayout _body;
    private readonly View _buttons;
    private Entry? _input;

    public VfDialogPage(string title, string message, string confirmText, string? cancelText, bool isDanger)
    {
        Key = $"{title}|{message}";
        Heading = new Label { Text = title };
        Heading.SetDynamicResource(StyleProperty, "VfTitle");
        SemanticProperties.SetHeadingLevel(Heading, SemanticHeadingLevel.Level1);

        var text = new Label { Text = message, IsVisible = !string.IsNullOrWhiteSpace(message) };
        text.SetDynamicResource(StyleProperty, "VfBody");

        _buttons = Buttons(confirmText, cancelText, isDanger);
        _body = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children =
            {
                isDanger ? Badge() : Friend(title),
                new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Heading, text } },
                _buttons
            }
        };
        _card = new Border
        {
            Content = _body,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            WidthRequest = 328,
            Margin = DesignTokens.Space16,
            Opacity = 0
        };
        _card.SetDynamicResource(StyleProperty, "DialogCardStyle");
        Root.Add(_card);
    }

    public override string Key { get; }

    protected override Label Heading { get; }

    /// <summary>Chữ người dùng đã nhập (hộp thoại nhập liệu).</summary>
    public string InputText => _input?.Text ?? string.Empty;

    public void UseInput(string? initialValue, string? placeholder, int maxLength, Keyboard? keyboard)
    {
        _input = new Entry
        {
            Text = initialValue ?? string.Empty,
            Placeholder = placeholder ?? string.Empty,
            MaxLength = maxLength,
            Keyboard = keyboard ?? Keyboard.Default
        };
        _input.Completed += (_, _) => Safely.Run(() => CloseAsync(true));
        _input.SetDynamicResource(StyleProperty, "FormEntryStyle");
        SemanticProperties.SetDescription(_input, Heading.Text);
        var box = new Border { Content = _input };
        box.SetDynamicResource(StyleProperty, "InputWrapperStyle");
        _body.Insert(_body.IndexOf(_buttons), box);
    }

    protected override Task ShowCardAsync()
    {
        _ = Motion.Fade(_card, 1, MotionTokens.Quick);
        return Motion.Value(_card, "scale", 0.92, 1, MotionTokens.Standard, v => _card.Scale = v);
    }

    protected override Task HideCardAsync()
    {
        _ = Motion.Value(_card, "scale", _card.Scale, 0.96, MotionTokens.Exit, v => _card.Scale = v, Easing.CubicIn);
        return Motion.Fade(_card, 0, MotionTokens.Exit);
    }

    private VerticalStackLayout Buttons(string confirmText, string? cancelText, bool isDanger)
    {
        var confirm = Safely.Command(async () => await CloseAsync(true));
        var cancel = Safely.Command(async () => await CloseAsync(false));
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12, Margin = new Thickness(0, DesignTokens.Space8, 0, 0) };
        if (isDanger && !string.IsNullOrWhiteSpace(cancelText))
        {
            stack.Add(new PrimaryButton { Text = cancelText, Command = cancel });
            stack.Add(new OutlinedButton { Text = confirmText, Tone = ComponentTone.Error, Command = confirm });
            return stack;
        }

        stack.Add(new PrimaryButton { Text = confirmText, Command = confirm });
        if (!string.IsNullOrWhiteSpace(cancelText)) stack.Add(new OutlinedButton { Text = cancelText, Command = cancel });
        return stack;
    }

    /// <summary>Hỏi han bình thường thì một bạn đồng hành đứng ra hỏi; việc nguy hiểm vẫn là dấu cảnh báo.</summary>
    private static CastView Friend(string title)
    {
        var view = new CastView(VinaFlash.Application.Characters.Cast.For(title), 96) { HorizontalOptions = LayoutOptions.Center };
        view.Rest(VinaFlash.Application.Characters.CastMood.Listen);
        return view;
    }

    private static Border Badge()
    {
        var badge = new Border
        {
            WidthRequest = 56,
            HeightRequest = 56,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
            BackgroundColor = ThemeTokenHelper.Themed("ErrorSoft"),
            HorizontalOptions = LayoutOptions.Center,
            Content = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(WarningIcon),
                Fill = new SolidColorBrush(ThemeTokenHelper.Themed("Error")),
                Aspect = Stretch.Uniform,
                WidthRequest = 26,
                HeightRequest = 26,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        AutomationProperties.SetExcludedWithChildren(badge, true);
        return badge;
    }
}
