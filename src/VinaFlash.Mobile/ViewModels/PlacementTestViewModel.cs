using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>
/// Bài kiểm tra xếp lớp ngắn (6 câu từ các chương, hoạt động cả offline lẫn online)
/// để chọn điểm bắt đầu phù hợp cho người học.
/// </summary>
public sealed partial class PlacementTestViewModel : BaseViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ILocalLearningRepository _learningRepository;
    private readonly IApiClient _apiClient;

    private Guid _courseId;
    private readonly List<(Guid LessonId, string Prompt, MultipleChoicePayload Payload)> _questions = new();
    private int _index;
    private int _correctCount;
    private int? _selectedOption;

    [ObservableProperty]
    private double _progressRatio;

    [ObservableProperty]
    private string _progressText = "1 / 6";

    [ObservableProperty]
    private string _prompt = string.Empty;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private string _resultLevel = string.Empty;

    [ObservableProperty]
    private string _resultMessage = string.Empty;

    [ObservableProperty]
    private bool _canSkip;

    [ObservableProperty]
    private string _skipText = string.Empty;

    /// <summary>Chưa chọn thì nút đi tiếp mờ đi. Bài xếp lớp không báo đúng sai từng câu nên chỉ cần thế.</summary>
    public bool HasAnswer => _selectedOption is not null;

    public event Action? QuestionLoaded;

    public ObservableCollection<ChoiceOptionItem> Options { get; } = new();

    public PlacementTestViewModel(ILocalLearningRepository learningRepository, IApiClient apiClient)
    {
        _learningRepository = learningRepository;
        _apiClient = apiClient;
        Title = AppStrings.KiemTraXepLop;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        IsCompleted = false;
        _questions.Clear();
        _index = 0;
        _correctCount = 0;

        try
        {
            var courses = await _learningRepository.GetCoursesAsync();
            if (courses.Count == 0)
            {
                ErrorMessage = AppStrings.ChuaCoDuLieuKhoaHoc;
                return;
            }

            _courseId = courses[0].Id;
            var detail = await _learningRepository.GetCourseDetailAsync(_courseId);
            if (detail is null) return;

            foreach (var unit in detail.Units)
            {
                foreach (var lesson in unit.Lessons)
                {
                    var ld = await _learningRepository.GetLessonDetailAsync(lesson.Id);
                    var mc = ld?.Exercises.FirstOrDefault(e => e.Type == ExerciseType.MultipleChoice);
                    if (mc is not null)
                    {
                        var payload = JsonSerializer.Deserialize<MultipleChoicePayload>(mc.PayloadJson, JsonOptions);
                        if (payload is not null)
                        {
                            _questions.Add((lesson.Id, mc.Prompt, payload.Shuffled()));
                        }
                    }

                    if (_questions.Count >= 6) break;
                }
                if (_questions.Count >= 6) break;
            }

            if (_questions.Count > 0)
            {
                ShowCurrentQuestion();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheTaiBaiKiemTra);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowCurrentQuestion()
    {
        var q = _questions[_index];
        Prompt = q.Prompt;
        ProgressText = $"{_index + 1} / {_questions.Count}";
        ProgressRatio = (double)_index / _questions.Count;
        _selectedOption = null;

        Options.Clear();
        for (int i = 0; i < q.Payload.Options.Count; i++)
        {
            Options.Add(new ChoiceOptionItem
            {
                Index = i,
                Badge = ((char)('A' + i)).ToString(),
                Text = q.Payload.Options[i]
            });
        }

        OnPropertyChanged(nameof(HasAnswer));
        QuestionLoaded?.Invoke();
    }

    [RelayCommand]
    private void SelectOption(ChoiceOptionItem? item)
    {
        if (item is null) return;
        _selectedOption = item.Index;
        foreach (var opt in Options)
        {
            opt.State = opt.Index == item.Index ? AnswerOptionState.Selected : AnswerOptionState.Default;
        }

        OnPropertyChanged(nameof(HasAnswer));
    }

    [RelayCommand]
    private void SubmitAnswer()
    {
        if (_selectedOption is null || _index >= _questions.Count) return;

        var current = _questions[_index];
        if (_selectedOption.Value == current.Payload.CorrectIndex)
        {
            _correctCount++;
        }

        if (_index + 1 < _questions.Count)
        {
            _index++;
            ShowCurrentQuestion();
            return;
        }

        FinishPlacement();
    }

    private void FinishPlacement()
    {
        ProgressRatio = 1.0;
        int percent = _questions.Count > 0 ? (int)Math.Round(100.0 * _correctCount / _questions.Count) : 0;
        int skip = PlacementPolicy.LessonsToSkip(_questions.Count, _correctCount);

        CanSkip = skip > 0;
        SkipText = skip >= 3 ? AppStrings.VaoChuong2 : AppStrings.VaoBai2;
        ResultLevel = skip >= 3 ? AppStrings.A1MoThangChuong2 : skip > 0 ? AppStrings.A1CoBanMoBai2 : AppStrings.A0MoiBatDauBai1;
        ResultMessage = string.Format(AppStrings.BanTraLoiDungCauLoFormat, _correctCount, _questions.Count, percent)
            + (skip > 0 ? "\n" + AppStrings.ChonNoiBatDau : "");
        // Chưa chọn thì chưa mở bài nào
        IsCompleted = true;
    }

    [RelayCommand]
    private Task SkipAheadAsync() => ChooseAsync(skipAhead: true);

    [RelayCommand]
    private Task StartFromBeginningAsync() => ChooseAsync(skipAhead: false);

    private async Task ChooseAsync(bool skipAhead)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var choice = new SubmitPlacementRequest(_courseId, _questions.Count, _correctCount, skipAhead);
            await _learningRepository.ApplyPlacementAsync(choice);
            await Shell.Current.GoToAsync("..");

            // Gửi được thì gửi ngay; khách hoặc mất mạng thì lần đồng bộ sau sẽ gửi
            bool sent = skipAhead
                ? (await _apiClient.SubmitPlacementAsync(choice)).IsSuccess
                : (await _apiClient.ResetPlacementAsync(_courseId)).IsSuccess;
            if (sent) await _learningRepository.ClearPendingPlacementAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
