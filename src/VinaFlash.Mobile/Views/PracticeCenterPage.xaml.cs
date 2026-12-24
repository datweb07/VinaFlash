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
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    private void OnToggleFilters(object? sender, EventArgs e) => FilterSheet.IsVisible = !FilterSheet.IsVisible;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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
