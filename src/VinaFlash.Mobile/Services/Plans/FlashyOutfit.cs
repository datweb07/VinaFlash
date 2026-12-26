using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Plans;

/// <summary>Áo Flashy mặc khắp app. Hết quyền thì Flashy tự về áo xanh, lựa chọn vẫn nhớ cho lần sau.</summary>
public static class FlashyOutfit
{
    private const string Key = "vf_flashy_outfit", Lotus = "sen", Jade = "ngoc";

    private static PlanStore? Plans => IPlatformApplication.Current?.Services.GetService<PlanStore>();

    public static string Current => Preferences.Default.Get(Key, string.Empty) switch
    {
        Lotus when Plans?.Mine.ProCosmetics == true => Lotus,
        Jade when Plans?.Mine.MaxCosmetics == true => Jade,
        _ => string.Empty
    };

    public static async Task ChooseAsync()
    {
        var overlays = IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>();
        var list = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        foreach (var (code, name, allowed) in new[]
        {
            (string.Empty, AppStrings.AoThuong, true),
            (Lotus, AppStrings.AoSenHong, Plans?.Mine.ProCosmetics == true),
            (Jade, AppStrings.AoNgocBich, Plans?.Mine.MaxCosmetics == true)
        })
        {
            var row = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
            // Áo thường phải vẽ bằng bảng màu gốc dù đang mặc áo khác
            row.Add(new FlashyView(84, palette: code.Length == 0 ? FlashyView.PlainOutfit : code));
            var button = new OutlinedButton
            {
                Text = allowed ? name : $"{name} · {AppStrings.CanGoiMax}", IsEnabled = allowed, VerticalOptions = LayoutOptions.Center,
                Tone = Current == code ? ComponentTone.Success : ComponentTone.Neutral,
                Command = Safely.Command(async () =>
                {
                    Preferences.Default.Set(Key, code);
                    await overlays.CloseSheetAsync();
                })
            };
            row.Add(button, 1);
            list.Add(row);
        }

        await overlays.SheetAsync(AppStrings.AoCuaFlashy, null, list);
    }
}
