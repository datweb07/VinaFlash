using VinaFlash.Application.Learner.Events;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Phao: câu cần nói thật to, đọc hộ, xoay ngược cho người đối diện xem. Không cần mạng, không cần đăng nhập.</summary>
public sealed class PhaoPage : RoundPage, IQueryAttributable
{
    private readonly Label _big = new() { FontFamily = "NunitoExtraBold", HorizontalTextAlignment = TextAlignment.Center };
    private readonly Label _meaning = Centered(string.Empty, "VfBody");
    private readonly SurfaceCard _card;
    private bool _opened;

    public PhaoPage() : base(AppStrings.Phao)
    {
        _big.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextPrimaryLight"), ThemeTokenHelper.Get("TextPrimaryDark"));
        _card = new SurfaceCard
        {
            MinimumHeightRequest = 220,
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space12, VerticalOptions = LayoutOptions.Center, Children = { _big, _meaning } }
        };
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        string? id = query.TryGetValue("id", out object? value) ? value?.ToString() : null;
        if (!_opened) Safely.Run(() => OpenAsync(id));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_opened) Safely.Run(() => OpenAsync(null));
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        DeviceDisplay.Current.KeepScreenOn = false;
    }

    private async Task OpenAsync(string? id)
    {
        if (_opened) return;
        _opened = true;
        DeviceDisplay.Current.KeepScreenOn = true;
        var planned = id is null ? null : await Service<EventService>().FindAsync(id);
        var situation = Situations.Find(planned?.Situation);
        if (situation is not null) Rename(situation.Title);
        Say(Situations.Rescue[0].English, Situations.Rescue[0].Vietnamese);

        var tools = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        tools.Add(new PrimaryButton { Text = AppStrings.DocTo, Command = Safely.Command(() => Speech.SpeakAsync(_big.Text)) });
        var flip = new OutlinedButton { Text = AppStrings.XoayNguocNgan, Tone = ComponentTone.Accent, Command = new Command(() => _card.Rotation = _card.Rotation == 0 ? 180 : 0) };
        SemanticProperties.SetDescription(flip, AppStrings.XoayNguoc);
        tools.Add(flip, 1);

        var views = new List<View> { _card, tools, new SectionHeader { Title = AppStrings.CauCuuNguy } };
        views.AddRange(Situations.Rescue.Select(l => Line(l.When, l.English, l.Vietnamese)));
        if (situation is not null)
        {
            views.Add(new SectionHeader { Title = AppStrings.CauCuaBan });
            views.AddRange(planned!.Own.Select(l => Line(string.Empty, l.English, l.Vietnamese)));
            views.AddRange(situation.Lines.Select(l => Line(l.When, l.English, l.Vietnamese)));
            if (situation.Note.Length > 0) views.Add(Styled(situation.Note, "VfCaption"));
        }

        Show([.. views]);
    }

    private View Line(string when, string english, string vietnamese)
    {
        var text = new VerticalStackLayout { Padding = new Thickness(0, DesignTokens.Space8), Children = { Styled(english, "VfHeading"), Styled(when.Length > 0 ? when : vietnamese, "VfCaption") } };
        return VfComponent.Touchable(text, $"{when} {english}", () => Say(english, vietnamese));
    }

    private void Say(string english, string vietnamese)
    {
        _big.Text = english;
        _big.FontSize = english.Length switch { <= 24 => 48, <= 48 => 38, _ => 30 };
        _meaning.Text = vietnamese;
        if (((Grid)Content).Children.OfType<ScrollView>().FirstOrDefault() is { } scroll) _ = scroll.ScrollToAsync(0, 0, !Motion.Reduced);
    }
}
