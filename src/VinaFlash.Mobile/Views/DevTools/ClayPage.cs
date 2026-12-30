#if DEBUG || VF_LAB
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>Đặt hình phẳng đang dùng cạnh hình đất nặn dựng bằng Blender, ở cỡ lớn và cỡ thật, trên nền sáng và tối. Chỉ để chọn, không trang nào trong app dùng hình đất nặn.</summary>
public sealed class ClayPage : ContentPage
{
    private static readonly (string Flat, string Clay, string Name)[] Pairs =
    [
        ("chest_locked", "chest-closed", "Rương đóng"), ("chest_open", "chest-open", "Rương mở"),
        ("cup_gold", "cup", "Cúp vàng"), ("gem", "gem", "Kim cương"), ("flame", "flame", "Ngọn lửa")
    ];

    public ClayPage()
    {
        Shell.SetNavBarIsVisible(this, false);
        var body = new VerticalStackLayout { Padding = 16, Spacing = 16 };
        body.Add(new OutlinedButton { Text = "Quay lại", IsCompact = true, HorizontalOptions = LayoutOptions.Start, Command = new Command(async () => await Shell.Current.GoToAsync("..")) });
        body.Add(new Label { Text = "Bên trái: hình phẳng đang dùng. Bên phải: hình đất nặn.", Style = (Style)Microsoft.Maui.Controls.Application.Current!.Resources["VfBody"] });
        foreach (string ground in new[] { "#FFFFFF", "#131F24" })
        {
            foreach (var (flat, clay, name) in Pairs)
            {
                var row = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], BackgroundColor = Color.FromArgb(ground), Padding = 12 };
                SemanticProperties.SetDescription(row, name);
                row.Add(Sizes(() => ImageSource.FromFile(flat + ".png")));
                row.Add(Sizes(() => ImageSource.FromStream(token => FileSystem.OpenAppPackageFileAsync($"clay/{clay}.webp"))), 1);
                body.Add(row);
            }
        }

        Content = new ScrollView { Content = body };
    }

    private static HorizontalStackLayout Sizes(Func<ImageSource> source)
    {
        var row = new HorizontalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.Center };
        foreach (double size in new double[] { 110, 28 }) row.Add(new Image { Source = source(), WidthRequest = size, HeightRequest = size, VerticalOptions = LayoutOptions.End });
        return row;
    }
}
#endif
