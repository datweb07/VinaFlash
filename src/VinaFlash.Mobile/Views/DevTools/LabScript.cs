#if DEBUG || VF_LAB
using System.Reflection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>
/// Kịch bản tự chạy để chụp ảnh khung hình mà không chạm chuột: đặt biến môi trường VF_SCRIPT, các lệnh cách nhau dấu ";".
/// Ví dụ: dark:1;speed:0.25;open:effects-lab;result:milestone. Chỉ có trong bản phòng thử.
/// </summary>
internal static class LabScript
{
    public static async void Start()
    {
        if (Environment.GetEnvironmentVariable("VF_SCRIPT") is not { Length: > 0 } script) return;
        string? log = Environment.GetEnvironmentVariable("VF_LOG");
        for (int i = 0; i < 60 && Shell.Current?.CurrentPage is null; i++) await Task.Delay(250);
        await Task.Delay(1500);
        foreach (string line in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] part = line.Split(':', 2);
            string arg = part.Length > 1 ? part[1] : string.Empty;
            Mark($"> {line}");
            try
            {
                await RunAsync(part[0], arg);
            }
            catch (Exception ex)
            {
                Mark(ex.ToString());
            }
        }

        Mark("end");

        void Mark(string text)
        {
            if (log is not null) File.AppendAllText(log, $"{DateTimeOffset.Now.ToUnixTimeMilliseconds()} {text}\n");
        }

        async Task RunAsync(string command, string arg)
        {
            switch (command)
            {
                case "dark":
                    Microsoft.Maui.Controls.Application.Current!.UserAppTheme = arg == "1" ? AppTheme.Dark : AppTheme.Light;
                    break;
                case "reduce":
                    IPlatformApplication.Current!.Services.GetRequiredService<Services.IAppPreferencesService>().ReduceMotionEnabled = arg == "1";
                    break;
                case "speed":
                    Motion.Speed = double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "size":
                    var size = arg.Split('x').Select(int.Parse).ToArray();
                    var window = Microsoft.Maui.Controls.Application.Current!.Windows[0];
                    (window.Width, window.Height, window.X, window.Y) = (size[0], size[1], 40, 20);
                    break;
                case "wait":
                    await Task.Delay(int.Parse(arg));
                    break;
                case "open":
                    await Shell.Current.GoToAsync(arg);
                    break;
                case "result":
                    _ = ShowResultAsync(Sample(arg), arg.Contains("slow") ? 4000 : 400);
                    break;
                case "next":
                    Result?.Back();
                    break;
                case "learn":
                    var lessons = IPlatformApplication.Current!.Services.GetRequiredService<ILocalLearningRepository>();
                    await Shell.Current.GoToAsync($"lessonplayer?lessonId={await FirstLessonAsync(lessons)}");
                    break;
                case "answer":
                    await AnswerAsync(arg);
                    break;
                case "continue":
                    await Lesson().NextExerciseCommand.ExecuteAsync(null);
                    break;
                case "finish":
                    // Học nốt tới hết bài, câu nào cũng đúng
                    while (!Lesson().IsCompleted)
                    {
                        if (!Lesson().IsChecked) await AnswerAsync("right");
                        await Task.Delay(700);
                        Mark($"câu {Lesson().ProgressRatio:0.00}");
                        await Lesson().NextExerciseCommand.ExecuteAsync(null);
                        await Task.Delay(300);
                    }

                    break;
                case "combo":
                    // Mốc chuỗi câu trên trang bài học thật
                    int count = int.Parse(arg);
                    var moment = count == 5 ? ComboMoment.Five : count == 10 ? ComboMoment.Ten : ComboMoment.Again;
                    _ = Field<ComboLayer>(Shell.Current.CurrentPage, "_combo")!.ShowAsync(new ComboStep(count, moment, SoundEffect.Combo5, true));
                    break;
                case "study":
                    var decks = await IPlatformApplication.Current!.Services.GetRequiredService<IDeckRepository>().GetAllAsync();
                    await Shell.Current.GoToAsync($"{nameof(StudyPage)}?deckId={decks[0].Id}");
                    break;
                case "gallery":
                    // Những thứ chỉ hiện khi máy chủ có dữ liệu: mũ sự kiện và ba trạng thái rương
                    var stack = new VerticalStackLayout { Padding = 16, Spacing = 24 };
                    var hats = new HorizontalStackLayout { Spacing = 12 };
                    foreach (string key in new[] { "santa", "tet", "none" })
                    {
                        hats.Add(new Grid
                        {
                            WidthRequest = 110, HeightRequest = 110,
                            Children = { new Image { Source = "flashy_happy.png" }, new GraphicsView { Drawable = new MascotHat { HatKey = key } } }
                        });
                    }

                    var chests = new HorizontalStackLayout { Spacing = 24 };
                    foreach (var state in Enum.GetValues<ChestState>()) chests.Add(new RewardChest { State = state, Size = 72 });
                    stack.Add(hats);
                    stack.Add(chests);
                    stack.Add(new HorizontalStackLayout { Spacing = 12, Children = { new Image { Source = "art_flashcards.png", WidthRequest = 160 }, new Image { Source = "art_trophy.png", WidthRequest = 160 } } });
                    await Shell.Current.Navigation.PushModalAsync(new ContentPage { Content = stack }, animated: false);
                    break;
                case "vocab":
                    await Lesson().AddVocabularyToFlashcardsCommand.ExecuteAsync(null);
                    break;
                case "flip":
                    await ((StudyViewModel)Shell.Current.CurrentPage.BindingContext).FlipCardCommand.ExecuteAsync(null);
                    break;
                case "drag":
                    // Đi đúng đường của ngón tay: bắt đầu, kéo dần, thả
                    var pan = Shell.Current.CurrentPage.GetType().GetMethod("OnCardPanned", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    Pan(GestureStatus.Started, 0);
                    for (int i = 1; i <= 15; i++)
                    {
                        Pan(GestureStatus.Running, double.Parse(arg) * i / 15);
                        await Task.Delay(20);
                    }

                    await Task.Delay(250);
                    Pan(GestureStatus.Completed, 0);

                    void Pan(GestureStatus status, double x) => pan.Invoke(Shell.Current.CurrentPage, [null, new PanUpdatedEventArgs(status, 1, x, 0)]);
                    break;
                case "share":
                    var target = log + ".share.png";
                    File.Copy(await StreakShareCard.RenderAsync(int.Parse(arg)), target, overwrite: true);
                    break;
                case "scroll":
                    if (Shell.Current.CurrentPage.GetVisualTreeDescendants().OfType<CollectionView>().FirstOrDefault() is { } road) road.ScrollTo(int.Parse(arg), position: ScrollToPosition.Start, animate: false);
                    break;
                case "skip":
                    // Trên trang bài học thật: phím quay lại đóng vai chạm và nút Tiếp tục
                    Field<LessonResultView>(Shell.Current.CurrentPage, "_result")?.Back();
                    break;
                case "where":
                    Mark($"{Shell.Current.CurrentState.Location} modal={Shell.Current.Navigation.ModalStack.Count} page={Shell.Current.CurrentPage.GetType().Name}");
                    break;
            }
        }
    }

    private static LessonResultView? Result { get; set; }

    private static LessonPlayerViewModel Lesson() => (LessonPlayerViewModel)Shell.Current.CurrentPage.BindingContext;

    private static async Task<Guid> FirstLessonAsync(ILocalLearningRepository lessons)
    {
        var course = await lessons.GetCourseDetailAsync((await lessons.GetCoursesAsync())[0].Id);
        return course!.Units.SelectMany(u => u.Lessons).First().Id;
    }

    /// <summary>Trả lời câu hiện tại: "right" đúng, "wrong" sai, "almost" gần đúng (chỉ câu gõ chữ).</summary>
    private static async Task AnswerAsync(string how)
    {
        var vm = Lesson();
        var lesson = Field<LessonDetailDto>(vm, "_lesson")!;
        var exercise = lesson.Exercises[(int)Field<object>(vm, "_currentIndex")!];
        using var payload = System.Text.Json.JsonDocument.Parse(exercise.PayloadJson);
        var root = payload.RootElement;
        bool right = how == "right";
        switch (exercise.Type)
        {
            case ExerciseType.MultipleChoice or ExerciseType.ListenChoose:
                int correct = Get("correctIndex").GetInt32();
                vm.SelectChoiceCommand.Execute(vm.ChoiceItems[right ? correct : (correct + 1) % vm.ChoiceItems.Count]);
                break;
            case ExerciseType.WordOrder:
                foreach (var word in Get("correctTokens").EnumerateArray().Select(t => t.GetString()).Skip(right ? 0 : 1).ToList())
                {
                    vm.ToggleWordTokenCommand.Execute(vm.WordBank.First(t => t.Word == word && !vm.SelectedWordTokens.Contains(t)));
                    await Task.Delay(120);
                }

                break;
            case ExerciseType.MatchPairs:
                foreach (var pair in Get("pairs").EnumerateArray())
                {
                    string left = Of(pair, "left").GetString()!, match = Of(pair, "right").GetString()!;
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.LeftMatchItems.First(n => n.Key == left));
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.RightMatchItems.First(n => n.Key == match));
                }

                return;
            case ExerciseType.Speaking:
                await vm.SkipSpeakingCommand.ExecuteAsync(null);
                return;
            default:
                string answer = Get("acceptedAnswers")[0].GetString()!;
                vm.UserTextAnswer = how switch { "right" => answer, "almost" => answer[..^1] + (answer[^1] == 'x' ? 'y' : 'x'), _ => "???" };
                break;
        }

        await Task.Delay(250);
        vm.CheckAnswerCommand.Execute(null);

        System.Text.Json.JsonElement Get(string name) => Of(root, name);
        static System.Text.Json.JsonElement Of(System.Text.Json.JsonElement item, string name) =>
            item.EnumerateObject().First(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static T? Field<T>(object target, string name) =>
        (T?)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target);

    // ---------------------------------------------------------------- Chuỗi kết quả với dữ liệu giả

    public static LessonOutcome Sample(string kind)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        int streak = kind.Contains("m100") ? 100 : kind.Contains("m30") ? 30 : kind.Contains("m7") || kind.Contains("milestone") ? 7 : 12;
        bool plain = kind.Contains("plain");
        var quest = new QuestProgressDto(Guid.NewGuid(), "LESSONS", "Học 3 bài", "", QuestPeriod.Daily, "", 2, 3, false, false, false, 15, 0, null);
        var words = quest with { QuestId = Guid.NewGuid(), Code = "WORDS", Title = "Ôn 20 thẻ từ", CurrentValue = 8, TargetValue = 20 };
        return new LessonOutcome
        {
            Xp = 15,
            AccuracyPercent = plain ? 80 : 100,
            Seconds = 134,
            Coins = plain ? 0 : 20,
            Gems = kind.Contains("milestone") ? 2 : 0,
            IsProvisional = plain,
            Today = today,
            IsFirstOfDay = !plain,
            StreakBefore = streak - 1,
            StreakAfter = streak,
            FreezeUsed = kind.Contains("freeze"),
            StudyDays = [.. Enumerable.Range(kind.Contains("freeze") ? 2 : 1, 5).Select(i => today.AddDays(-i))],
            TodayXpBefore = 10,
            TodayXpAfter = 25,
            DailyGoalXp = 20,
            QuestsBefore = plain ? null : [quest, words],
            QuestsAfter = plain ? null : [quest with { CurrentValue = 3, IsCompleted = true, CanClaim = true }, words with { CurrentValue = 12 }],
            Badges = kind.Contains("badge") ? [new UnlockedAchievementDto(Guid.NewGuid(), "FIRST", "Bước đầu tiên", "Học xong bài đầu tiên", "badge", DateTime.UtcNow)] : [],
            Event = kind.Contains("badge") ? new ResultEvent("Giáng sinh", 5, "bông tuyết") : null
        };
    }

    public static async Task ShowResultAsync(LessonOutcome outcome, int serverDelay)
    {
        var provisional = LessonResultPlanner.Build(outcome).Summary with { Coins = 0, Gems = 0, IsProvisional = true };
        Result = new LessonResultView("Chào hỏi mỗi ngày", null, () => Shell.Current.Navigation.PopModalAsync(animated: false));
        await Shell.Current.Navigation.PushModalAsync(new ContentPage { Content = Result }, animated: false);
        await Result.RunAsync(provisional, PlanAsync());

        async Task<LessonResultPlan> PlanAsync()
        {
            await Task.Delay(serverDelay);
            return LessonResultPlanner.Build(outcome);
        }
    }
}
#endif
