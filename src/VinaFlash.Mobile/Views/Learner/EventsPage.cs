using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Các việc thật người học đã hẹn ngày, và chỗ thêm việc mới.</summary>
public sealed class EventsPage : RoundPage
{
    private readonly EventService _events = Service<EventService>();

    public EventsPage() : base(AppStrings.ChuyenThat)
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(LoadAsync);
    }

    private async Task LoadAsync()
    {
        if (ShowClosed(LearnerFeatures.RealEvent)) return;
        var list = await _events.ListAsync();
        if (list.Count == 0)
        {
            Choose();
            return;
        }

        Stage.Clear();
        foreach (var e in list.Where(e => !e.Value.Closed)) Stage.Add(Card(e));
        Stage.Add(new PrimaryButton { Text = AppStrings.ThemViec, Command = new Command(Choose) });
        Stage.Add(Row(VfIcons.Rescue, AppStrings.CauCuuNguy, "phao"));
        var past = list.Where(e => e.Value.Closed).ToList();
        if (past.Count == 0) return;
        Stage.Add(new SectionHeader { Title = AppStrings.ViecDaQua });
        foreach (var e in past) Stage.Add(Card(e));
    }

    private View Card(LearnerEntry<PlannedEvent> e)
    {
        var situation = Situations.Find(e.Value.Situation)!;
        string state = $"{e.Value.Day:d/M/yyyy} · {Left(EventPlanner.DaysLeft(e.Value, _events.Today))}";
        string learned = string.Format(AppStrings.CauDaHocFormat, situation.Lines.Count(l => e.Value.Learned.Contains(l.Id)), situation.Lines.Count);
        var card = new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(situation.Title, "VfHeading"), Styled(state, "VfBody"), Styled(learned, "VfCaption") } } };
        return VfComponent.Touchable(card, $"{situation.Title}. {state}. {learned}", () => Go($"event?id={e.Key}"));
    }

    public static string Left(int days) => days switch
    {
        < 0 => AppStrings.DaQua, 0 => AppStrings.HomNayNgay, 1 => AppStrings.NgayMaiNgay, _ => string.Format(AppStrings.ConNgayFormat, days)
    };

    private void Choose()
    {
        var views = new List<View> { Styled(AppStrings.SapToiBanCan, "VfTitle"), Styled(AppStrings.ChonViecMoTa, "VfBody") };
        foreach (var situation in Situations.All) views.Add(new OutlinedButton { Text = situation.Title, IsContent = true, Tone = ComponentTone.Accent, Command = new Command(() => PickDay(situation)) });
        Show([.. views]);
    }

    private void PickDay(Situation situation)
    {
        var today = _events.Today;
        var picker = new DatePicker
        {
            MinimumDate = today.ToDateTime(TimeOnly.MinValue), Date = today.AddDays(3).ToDateTime(TimeOnly.MinValue), Format = "d/M/yyyy",
            FontFamily = "NunitoBold", FontSize = DesignTokens.FontHeading, MinimumHeightRequest = 48, TextColor = ThemeTokenHelper.Themed("TextPrimary")
        };
        SemanticProperties.SetDescription(picker, AppStrings.ChonNgay);
        var views = new List<View> { Styled(situation.Title, "VfTitle"), Styled(AppStrings.NgayNaoDienRa, "VfHeading"), new SurfaceCard { Content = picker } };
        if (situation.Note.Length > 0) views.Add(Styled(situation.Note, "VfCaption"));
        PrimaryButton start = null!;
        start = new PrimaryButton
        {
            Text = AppStrings.BatDauChuanBi,
            Command = Safely.Command(async () =>
            {
                start.IsLoading = true;
                string id = await _events.AddAsync(situation, picker.Date is { } day ? DateOnly.FromDateTime(day) : today);
                await MyEvents.RefreshAsync(_events);
                SyncSoon();
                Go($"event?id={id}");
            })
        };
        views.Add(start);
        Show([.. views]);
    }
}
