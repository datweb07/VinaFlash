using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>Dải cảm xúc bật lên lần lượt từng biểu tượng. Chọn một cái thì báo ngay và tự thu lại.</summary>
public sealed class ReactionBar : ContentView
{
    private readonly List<View> _icons = [];
    private bool _closing;

    public ReactionBar(Action<ReactionType> pick)
    {
        IsVisible = false;
        HorizontalOptions = LayoutOptions.End;
        VerticalOptions = LayoutOptions.Center;
        var row = new HorizontalStackLayout();
        foreach (var reaction in Enum.GetValues<ReactionType>())
        {
            var icon = new VfIconButton
            {
                IconSource = Icon(reaction),
                Description = Name(reaction),
                Command = new Command(() =>
                {
                    if (_closing) return;
                    pick(reaction);
                    _ = CloseAsync();
                })
            };
            _icons.Add(icon);
            row.Add(icon);
        }

        Content = new Border
        {
            Content = row,
            Padding = new Thickness(DesignTokens.Space4, 0),
            StrokeThickness = DesignTokens.SizeBorder,
            Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border")),
            BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusRound }
        };
    }

    public static string Icon(ReactionType? reaction) => reaction switch
    {
        null => "react_like.png",
        ReactionType.Heart => "react_heart.png",
        ReactionType.Celebrate => "react_celebrate.png",
        ReactionType.Fire => "react_fire.png",
        _ => "react_clap.png"
    };

    public static string Name(ReactionType reaction) => reaction switch
    {
        ReactionType.Heart => AppStrings.CamXucTim,
        ReactionType.Celebrate => AppStrings.ChucMung2,
        ReactionType.Fire => AppStrings.Lua,
        _ => AppStrings.VoTay
    };

    public async Task OpenAsync()
    {
        _closing = false;
        Opacity = 1;
        IsVisible = true;
        await Motion.StaggerIn(_icons, 20);
    }

    public async Task CloseAsync()
    {
        if (!IsVisible || _closing) return;
        _closing = true;
        await Motion.Fade(this, 0);
        // Vừa được mở lại trong lúc đang mờ thì giữ nguyên
        if (_closing) IsVisible = false;
    }
}
