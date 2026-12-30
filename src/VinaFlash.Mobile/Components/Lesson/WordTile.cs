using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>Một ô từ, dùng chung cho bài học và luyện tập. Ô trong kho đã chọn thì chìm xuống thành chỗ trống.</summary>
public sealed class WordTile : Grid
{
    private const double Face = 48;

    public static readonly BindableProperty IsPickedProperty = BindableProperty.Create(nameof(IsPicked), typeof(bool), typeof(WordTile), false,
        propertyChanged: (b, _, _) => ((WordTile)b).Build());

    private readonly TapGestureRecognizer _tap = new TapGestureRecognizer();
    private Grid? _body;
    private Action? _turnGreen;
    private GlossLayer? _gloss;
    private Border? _slot;

    public WordTile()
    {
        HeightRequest = Face + DesignTokens.SizeBorder;
        MinimumWidthRequest = 52;
        AutomationId = "the_WordTile";
        BackgroundColor = Colors.Transparent;
        _tap.Tapped += (_, _) => Tapped?.Invoke(this, EventArgs.Empty);
        this.SetBinding(SemanticProperties.DescriptionProperty, static (WordTokenItem w) => w.Word);
        FlexLayout.SetShrink(this, 0); // chữ luôn nằm trọn một dòng, hết chỗ thì cả ô xuống dòng
        Build();
    }

    /// <summary>Trang lo phần bay; tiếng và rung phát khi từ đổi chỗ.</summary>
    public event EventHandler? Tapped;

    /// <summary>Ô nằm trên dòng câu trả lời; còn lại là ô trong kho.</summary>
    public bool IsPicked { get => (bool)GetValue(IsPickedProperty); set => SetValue(IsPickedProperty, value); }

    private void Build()
    {
        Clear();
        var word = new Label
        {
            LineBreakMode = LineBreakMode.NoWrap, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center,
            FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, InputTransparent = true
        };
        word.SetBinding(Label.TextProperty, static (WordTokenItem w) => w.Word);
        var edge = Plate(LayoutOptions.End, 0);
        var face = Plate(LayoutOptions.Start, DesignTokens.SizeBorder);
        face.Padding = new Thickness(IsPicked ? 12 : 14, 0);
        face.Content = word;
        if (IsPicked)
        {
            edge.BackgroundColor = ThemeTokenHelper.Get("SecondaryLight");
            face.Stroke = new SolidColorBrush(ThemeTokenHelper.Get("SecondaryLight"));
            face.SetAppThemeColor(BackgroundColorProperty, ThemeTokenHelper.Get("SecondarySoftLight"), ThemeTokenHelper.Get("SecondarySoftDark"));
            word.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("SecondaryTextLight"), ThemeTokenHelper.Get("SecondaryTextDark"));
        }
        else
        {
            edge.SetBinding(IsVisibleProperty, static (WordTokenItem w) => w.BankShadowVisible);
            edge.SetBinding(BackgroundColorProperty, static (WordTokenItem w) => w.BankBorder);
            face.SetBinding(BackgroundColorProperty, static (WordTokenItem w) => w.BankBackground);
            face.SetBinding(Border.StrokeProperty, static (WordTokenItem w) => w.BankBorder);
            word.SetBinding(Label.TextColorProperty, static (WordTokenItem w) => w.BankTextColor);
        }

        // Mặt và chân ô đi cùng nhau khi nhảy; chỗ trống nằm lại phía dưới
        _body = new Grid { InputTransparent = true, CascadeInputTransparent = true, Children = { edge, face } };
        _slot = null;
        _gloss = null;
        if (IsPicked)
        {
            _slot = Plate(LayoutOptions.End, 0);
            _slot.BackgroundColor = ThemeTokenHelper.Themed("DisabledBg");
            _slot.Opacity = 0;
            _gloss = new GlossLayer(DesignTokens.RadiusSmall) { HeightRequest = Face, VerticalOptions = LayoutOptions.Start };
            _body.Add(_gloss);
            _turnGreen = () =>
            {
                var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Success);
                edge.BackgroundColor = border;
                face.Stroke = new SolidColorBrush(border);
                face.BackgroundColor = soft;
                word.TextColor = strong;
            };
            Add(_slot);
        }

        Add(_body);

        // Trên máy tính chỉ nút thật mới nhận bàn phím và trình đọc màn hình.
        // Ô trên dòng trả lời giữ cử chỉ chạm vì nút sẽ chặn thao tác kéo
        GestureRecognizers.Remove(_tap);
        if (IsPicked || !ThisDevice.IsDesktop)
        {
            GestureRecognizers.Add(_tap);
            return;
        }

        var press = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0 };
        press.SetBinding(SemanticProperties.DescriptionProperty, static (WordTokenItem w) => w.Word);
        press.Clicked += (_, _) => Tapped?.Invoke(this, EventArgs.Empty);
        Add(press);
    }

    /// <summary>Câu ghép đúng: ô nhảy khỏi chỗ, đổi xanh, vệt sáng lướt qua rồi rơi về.</summary>
    public async Task CelebrateAsync(double delay)
    {
        if (_body is not { } body || _slot is not { } slot) return;
        await Motion.Hop(body, Face * 0.42, delay, () =>
        {
            _turnGreen?.Invoke();
            slot.Opacity = Motion.Reduced ? 0 : 1;
            _ = _gloss?.SweepAsync();
        });
        slot.Opacity = 0;
    }

    private static Border Plate(LayoutOptions at, double stroke) => new()
    {
        HeightRequest = Face, VerticalOptions = at, StrokeThickness = stroke, InputTransparent = true,
        StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall }
    };
}
