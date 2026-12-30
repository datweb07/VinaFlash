using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Ghi công các hình vẽ và thư viện đi kèm app. Danh sách đầy đủ kèm phiên bản ở docs/ASSET_LICENSES.md.</summary>
public sealed class LicensesPage : VfPage
{
    private static readonly (string Name, string Owner, string License, string Url)[] Art =
    [
        ("Noto Emoji", "© Google Inc.", "Apache 2.0", "https://github.com/googlefonts/noto-emoji/blob/main/svg/LICENSE"),
        ("Fluent Emoji", "© Microsoft Corporation", "MIT", "https://github.com/microsoft/fluentui-emoji/blob/main/LICENSE"),
        ("with icons", "© Evergrow", "MIT", "https://github.com/withevergrow/withicons/blob/main/LICENSE"),
        ("Material Design Icons", "© Pictogrammers", "Apache 2.0", "https://github.com/Templarian/MaterialDesign/blob/master/LICENSE")
    ];

    private static readonly (string Name, string Owner, string License, string Url)[] Libraries =
    [
        (".NET MAUI", "© .NET Foundation", "MIT", "https://github.com/dotnet/maui/blob/main/LICENSE.txt"),
        ("CommunityToolkit", "© .NET Foundation", "MIT", "https://github.com/CommunityToolkit/Maui/blob/main/LICENSE"),
        ("SkiaSharp", "© Microsoft Corporation", "MIT", "https://github.com/mono/SkiaSharp/blob/main/LICENSE.md"),
        ("Plugin.Maui.Audio", "© Gerald Versluis", "MIT", "https://github.com/jfversluis/Plugin.Maui.Audio/blob/main/LICENSE"),
#if WINDOWS
        ("Vosk", "© Alpha Cephei Inc.", "Apache 2.0", "https://github.com/alphacep/vosk-api/blob/master/COPYING"),
        ("vosk-model-small-en-us-0.15", "© Alpha Cephei Inc.", "Apache 2.0", "https://alphacephei.com/vosk/models"),
#endif
        ("Kokoro-82M", "© hexgrad", "Apache 2.0", "https://huggingface.co/hexgrad/Kokoro-82M"),
        ("QRCoder", "© Raffael Herrmann", "MIT", "https://github.com/codebude/QRCoder/blob/master/LICENSE.txt"),
        ("Nunito", "© The Nunito Project Authors", "SIL OFL 1.1", "https://github.com/googlefonts/nunito/blob/main/OFL.txt")
    ];

    private static readonly (string Name, string Owner, string License, string Url)[] Words =
    [
        ("Wiktionary", AppStrings.NguonTuDien, "CC BY-SA 4.0", "https://vi.wiktionary.org"),
        ("FrequencyWords", "© Hermit Dave", "CC BY-SA 4.0", "https://github.com/hermitdave/FrequencyWords"),
        ("CMU Pronouncing Dictionary", "© 1993-2015 Carnegie Mellon University", "BSD", "https://github.com/cmusphinx/cmudict/blob/master/LICENSE")
    ];

    public LicensesPage() : base(AppStrings.GiayPhepNguonMo, back: true)
    {
        Body.Add(Styled(AppStrings.GiayPhepNguonMoMoTa, "VfBody"));
        AddGroup(AppStrings.GiayPhepHinhVe, Art);
        AddGroup(AppStrings.TuDien, Words);
        AddGroup(AppStrings.GiayPhepThuVien, Libraries);
    }

    private void AddGroup(string title, (string Name, string Owner, string License, string Url)[] items)
    {
        Body.Add(new SectionHeader { Title = title });
        foreach (var (name, owner, license, url) in items)
        {
            var text = new VerticalStackLayout
            {
                Spacing = 2, VerticalOptions = LayoutOptions.Center, MinimumHeightRequest = 48,
                Children = { Styled(name, "VfHeading"), Styled($"{owner} · {license}", "VfCaption") }
            };
            Body.Add(VfComponent.Touchable(text, string.Format(AppStrings.GiayPhepXemFormat, name), () => Safely.Run(() => Launcher.Default.OpenAsync(url))));
        }
    }
}
