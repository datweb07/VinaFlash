using VinaFlash.Application.Characters;

namespace VinaFlash.Mobile.Components;

/// <summary>Chọn nói chuyện với bạn nào: ba bạn đứng cạnh nhau, bạn được chọn có viền và nhảy lên chào.</summary>
public sealed class CastPicker : ContentView
{
    public static readonly BindableProperty PickedProperty = BindableProperty.Create(nameof(Picked), typeof(CastMember), typeof(CastPicker), null, BindingMode.TwoWay,
        propertyChanged: (b, _, _) => ((CastPicker)b).Paint());

    private readonly List<(CastMember Member, Border Box)> _boxes = [];
    private readonly Label _about = new() { HorizontalTextAlignment = TextAlignment.Center };

    public CastPicker()
    {
        var row = new Grid { ColumnSpacing = DesignTokens.Space8 };
        foreach (var member in Cast.All)
        {
            var view = new CastView(member, 96) { HorizontalOptions = LayoutOptions.Center };
            var name = new Label { Text = member.Name, HorizontalTextAlignment = TextAlignment.Center };
            name.SetDynamicResource(StyleProperty, "VfLabel");
            var box = new Border
            {
                StrokeThickness = DesignTokens.SizeBorder,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
                Padding = DesignTokens.Space8,
                Content = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { view, name } }
            };
            _boxes.Add((member, box));
            row.ColumnDefinitions.Add(new(GridLength.Star));
            row.Add(VfComponent.Touchable(box, member.Name, () =>
            {
                Picked = member;
                _ = view.ReactAsync(CastMood.Happy);
            }), row.ColumnDefinitions.Count - 1);
        }

        _about.SetDynamicResource(StyleProperty, "VfCaption");
        Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { row, _about } };
        this.OnDesignThemeChanged(Paint, painted: true);
        Paint();
    }

    public CastMember? Picked { get => (CastMember?)GetValue(PickedProperty); set => SetValue(PickedProperty, value); }

    private void Paint()
    {
        foreach (var (member, box) in _boxes)
        {
            bool picked = member == Picked;
            var (soft, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Accent);
            box.BackgroundColor = picked ? soft : ThemeTokenHelper.Themed("Surface");
            box.Stroke = picked ? border : ThemeTokenHelper.Themed("Border");
        }

        _about.Text = Picked?.About ?? string.Empty;
    }
}
