using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PracticeCenterPage : ContentPage, IQueryAttributable
{
    private string? _start;
    private string? _skill;
    private Guid? _unit;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _start = query.TryGetValue("start", out var start) ? start?.ToString() : null;
        _skill = query.TryGetValue("skill", out var skill) ? skill?.ToString() : null;
        _unit = query.TryGetValue("unit", out var unit) && Guid.TryParse(unit?.ToString(), out var id) ? id : null;
    }

    private readonly PracticeCenterViewModel _viewModel;

    public PracticeCenterPage(PracticeCenterViewModel viewModel)
    {
        InitializeComponent();
#if VF_APPLE
        Platforms.Apple.EdgeBack.Guard(this);
#endif
        BlankBox.Stage = Player;
        _viewModel = viewModel;
        BindingContext = _viewModel;
        _viewModel.AnswerChecked += OnAnswerChecked;
        _viewModel.QuestionLoaded += OnQuestionLoaded;
        _viewModel.SessionFinished += () =>
        {
            var flashy = new FlashyView(150);
            SummaryStage.Content = flashy;
            _ = flashy.PlayAsync(FlashyMood.Celebrate);
        };
        Scroller.SizeChanged += (_, _) => Exercise.MinimumHeightRequest = Math.Max(0, Scroller.Height);
        TopicButton.Command = Safely.Command(PickTopicAsync);
        Player.Add(_combo);
        Grid.SetRowSpan(_combo, 3);
    }

    private readonly ComboLayer _combo = new();

    private void OnQuestionLoaded(bool first)
    {
        Feedback.Hide();
        Safely.Run(() => Keyboarding.StartTypingAsync(this));
        if (first) return;
        Dispatcher.Dispatch(() =>
        {
            _ = Scroller.ScrollToAsync(0, 0, false);
            _ = Motion.SlideIn(Exercise);
        });
    }

    private void OnAnswerChecked(AnswerReport report) => Safely.Run(() => OnAnswerCheckedAsync(report));

    private async Task OnAnswerCheckedAsync(AnswerReport report)
    {
        SemanticScreenReader.Default.Announce($"{report.Title}. {report.Message}");
        _ = Feedback.ShowAsync(report);
        SessionProgress.Tone = report.Combo.IsHot ? ComponentTone.Warning : ComponentTone.Success;
        _ = _combo.ShowAsync(report.Combo);
        if (report.Outcome == AnswerOutcome.Wrong)
        {
            if (_viewModel.IsTextQuestion) await Motion.Shake(AnswerBox);
            else if (_viewModel.IsBlankQuestion) await BlankBox.ShakeAsync();
            else if (_viewModel.IsWordOrderQuestion) await Motion.Shake(PickedLayout);
            return;
        }

        await Motion.Delay(150);
        await SessionProgress.ShineAsync();
    }

    /// <summary>Một chạm cho cả hai chiều: từ trong kho bay lên câu, từ trên câu bay về kho.</summary>
    private void OnWordTapped(object? sender, EventArgs e)
    {
        if (sender is not WordTile { BindingContext: WordTokenItem token } tile || !_viewModel.CanMove(token, tile.IsPicked)) return;
        var target = tile.IsPicked ? BankLayout : PickedLayout;
        _ = WordFlight.PlayAsync(Player, tile, token.Word, () => _viewModel.MoveWord(token),
            () => target.Children.OfType<WordTile>().FirstOrDefault(t => t.BindingContext == token));
    }

    private Task PickTopicAsync()
    {
        var overlay = IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>();
        var list = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        foreach (var topic in _viewModel.TopicOptions)
        {
            list.Add(new OutlinedButton
            {
                Text = topic,
                Tone = topic == _viewModel.SelectedTopic ? ComponentTone.Accent : ComponentTone.Neutral,
                Command = Safely.Command(() =>
                {
                    _viewModel.SelectedTopic = topic;
                    return overlay.CloseSheetAsync();
                })
            });
        }

        return overlay.SheetAsync(AppStrings.ChuDe, null, new ScrollView { Content = list, MaximumHeightRequest = 440 });
    }

    private void OnToggleFilters(object? sender, EventArgs e) => FilterSheet.IsVisible = !FilterSheet.IsVisible;

    /// <summary>Nút Quay lại của máy làm đúng việc của mũi tên trên trang.</summary>
    protected override bool OnBackButtonPressed()
    {
        _viewModel.GoBackCommand.Execute(null);
        return true;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        if (_viewModel.IsHubVisible)
        {
            await _viewModel.LoadOverviewAsync();
            var (start, skill) = (_start, _skill);
            var unit = _unit;
            (_start, _skill, _unit) = (null, null, null);

            if (unit is { } unitId) await _viewModel.StartUnitReviewCommand.ExecuteAsync(unitId);
            else if (start == "daily")
            {
                _viewModel.SelectedDurationMinutes = 5; // khớp số XP ghi trên nút ở tab Luyện tập
                await _viewModel.StartSmartDailySessionCommand.ExecuteAsync(null);
            }
            else if (start == "mistakes") await _viewModel.StartMistakeNotebookSessionCommand.ExecuteAsync(null);
            else if (Enum.TryParse<VinaFlash.Domain.Enums.SkillType>(skill, out var wanted))
            {
                var option = _viewModel.SkillOptions.FirstOrDefault(o => o.Skill == wanted);
                if (option is { IsSelected: false }) _viewModel.SelectSkillCommand.Execute(option);
                await _viewModel.StartFilteredSessionCommand.ExecuteAsync(null);
            }
        }
    }
}
