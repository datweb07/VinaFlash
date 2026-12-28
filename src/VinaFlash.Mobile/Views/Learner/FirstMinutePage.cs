using Microsoft.Maui.Layouts;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.First;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Phút đầu tiên: chạm những từ tiếng Anh mình vẫn dùng hằng ngày. Người mất gốc thấy ngay là mình không bắt đầu từ số không.</summary>
public sealed class FirstMinutePage : RoundPage, IQueryAttributable
{
    private readonly FirstMinuteService _service = Service<FirstMinuteService>();
    private HashSet<string> _known = [];
    private string? _next;
    private bool _opened;

    public FirstMinutePage() : base(AppStrings.TuBanDaBiet)
    {
    }

    /// <summary>Người mới đi thẳng từ phần chào mừng: xong thì vào bài đầu tiên.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("lesson", out object? lesson) && Guid.TryParse(lesson?.ToString(), out var id)) _next = $"lessonplayer?lessonId={id}";
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_opened) return;
        _opened = true;
        Safely.Run(async () =>
        {
            if (ShowClosed(LearnerFeatures.FirstMinute)) return;
            await Service<ILearnerStore>().CountAsync(LearnerFeatures.FirstMinute);
            _known = await _service.KnownAsync();
            Pick(0);
        });
    }

    private void Pick(int page)
    {
        int pages = (LoanWords.All.Count + LoanWords.PageSize - 1) / LoanWords.PageSize;
        Progress(page, pages);
        var words = LoanWords.All.Skip(page * LoanWords.PageSize).Take(LoanWords.PageSize).ToList();
        var count = Styled(string.Empty, "VfHeading");
        var bank = new FlexLayout { Wrap = FlexWrap.Wrap };
        var buttons = new List<(LoanWord Word, OutlinedButton Button)>();
        foreach (var word in words)
        {
            var button = new OutlinedButton { Text = word.Word, IsContent = true, IsCompact = true, Margin = new Thickness(0, 0, DesignTokens.Space8, DesignTokens.Space8) };
            button.Command = new Command(() =>
            {
                if (!_known.Remove(word.Word)) _known.Add(word.Word);
                Haptic.Play(HapticEffect.Select);
                Mark();
            });
            buttons.Add((word, button));
            bank.Add(button);
        }

        Mark();
        var views = new List<View> { Styled(AppStrings.ChamTuBanBiet, "VfTitle"), count, bank };
        views.Add(new PrimaryButton { Text = AppStrings.Continue, Command = new Command(() => { if (page + 1 < pages) Pick(page + 1); else Done(); }) });
        views.Add(new OutlinedButton { Text = AppStrings.BietHetTrangNay, Tone = ComponentTone.Accent, Command = new Command(() => { foreach (var w in words) _known.Add(w.Word); Mark(); }) });
        views.Add(new OutlinedButton { Text = page == 0 && _known.Count == 0 ? AppStrings.BoQuaPhanNay : AppStrings.XemKetQua, IsTextOnly = true, Command = new Command(() => { if (_known.Count == 0) Leave(); else Done(); }) });
        Show([.. views]);

        void Mark()
        {
            count.Text = string.Format(AppStrings.DaChonTuFormat, _known.Count);
            foreach (var (word, button) in buttons)
            {
                bool on = _known.Contains(word.Word);
                button.Tone = on ? ComponentTone.Success : ComponentTone.Neutral;
                SemanticProperties.SetDescription(button, on ? string.Format(AppStrings.TuDaChonFormat, word.Word) : word.Word);
            }
        }
    }

    private void Done() => Safely.Run(async () =>
    {
        await _service.SaveAsync(_known);
        SyncSoon();
        Progress(0, 0);
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        var views = new List<View>
        {
            new FlashyView(130, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center },
            Centered(string.Format(AppStrings.BanDaBietTuFormat, _known.Count), "VfTitle"), Centered(AppStrings.BanDaBietTuMoTa, "VfBody"),
            new SectionHeader { Title = AppStrings.NgheThuKieuAnh }
        };
        foreach (var word in LoanWords.ToHear(_known))
        {
            var row = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
            row.Add(new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Styled(word.Word, "VfHeading"), Styled(string.Format(AppStrings.MinhHayDocFormat, word.Reading), "VfCaption") } });
            row.Add(SpeakButton(word.Word), 1);
            views.Add(row);
        }

        views.Add(new PrimaryButton { Text = _next is null ? AppStrings.Xong : AppStrings.VaoBaiDau, Command = new Command(Leave) });
        views.Add(new SectionHeader { Title = AppStrings.TuongGiongMaKhac });
        foreach (var word in LoanWords.FalseFriends)
        {
            views.Add(new SurfaceCard
            {
                Content = new VerticalStackLayout
                {
                    Spacing = DesignTokens.Space4,
                    Children = { Styled(word.Said, "VfHeading"), Styled(string.Format(AppStrings.MinhHieuLaFormat, word.Vietnamese), "VfBody"), Styled(string.Format(AppStrings.TiengAnhLaFormat, word.English), "VfBody"), Styled(string.Format(AppStrings.NenNoiFormat, word.Better), "VfHeading") }
                }
            });
        }

        Show([.. views]);
    });

    private void Leave() => Safely.Run(async () =>
    {
        await Shell.Current.GoToAsync("..");
        if (_next is not null) await Shell.Current.GoToAsync(_next);
    });
}
