using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Comeback;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Application.Learner.Stories;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Infrastructure.Local;
using VinaFlash.Infrastructure.Local.Persistence;

namespace VinaFlash.Tests.Integration;

/// <summary>Bảy ngày học rồi tám ngày nghỉ, bằng đồng hồ thử, trên đúng bộ dịch vụ và SQLite mà app dùng.</summary>
public sealed class SimulatedWeekTests : IAsyncLifetime
{
    private sealed class TestClock : IDateTimeProvider
    {
        // 9 giờ sáng thứ Hai 4/1/2027 giờ Việt Nam
        public DateTime UtcNow { get; set; } = new(2027, 1, 4, 2, 0, 0, DateTimeKind.Utc);
    }

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vinaflash_week_{Guid.NewGuid():N}.db3");
    private readonly TestClock _clock = new();
    private ServiceProvider _app = null!;

    public Task InitializeAsync()
    {
        _app = new ServiceCollection().AddLocalInfrastructure(_path).AddSingleton<IDateTimeProvider>(_clock).BuildServiceProvider();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _app.GetRequiredService<LocalDbContext>().DisposeAsync();
        File.Delete(_path);
    }

    [Fact]
    public async Task AWeekOfStudy_ThenAWeekAway()
    {
        var learning = _app.GetRequiredService<ILocalLearningRepository>();
        var bank = _app.GetRequiredService<WordBank>();
        var teach = _app.GetRequiredService<TeachService>();
        var stories = _app.GetRequiredService<StoryService>();
        var events = _app.GetRequiredService<EventService>();
        var comeback = _app.GetRequiredService<ComebackService>();
        var start = _clock.UtcNow;
        var story = GrowingStories.All[0];
        var interview = Situations.All[0];

        // Ngày 1: học hai bài, hẹn một việc sau sáu ngày
        var course = (await learning.GetCourseDetailAsync((await learning.GetCoursesAsync())[0].Id))!;
        var lessons = course.Units.SelectMany(u => u.Lessons).Take(3).ToList();
        foreach (var lesson in lessons.Take(2))
        {
            await learning.RecordAttemptLocallyAsync(lesson.Id, 8, 8, 0, 50);
            // Trang kết quả bài đưa từ mới vào thẻ
            await learning.AddVocabularyToLearnedDeckAsync((await learning.GetLessonDetailAsync(lesson.Id))!.Vocabulary);
        }

        string id = await events.AddAsync(interview, events.Today.AddDays(6));
        (await events.NearestAsync()).Should().BeNull("còn sáu ngày thì chưa nhắc ở màn đầu");
        var words = await bank.LoadAsync();
        words.Words.Should().NotBeEmpty().And.OnlyContain(w => w.State == WordState.Learning);
        int percent = (await stories.OpenAsync(story)).Percent;

        // Nhớ mọi từ, trừ một từ trả lời sai
        var missed = words.Words[0];
        foreach (var word in words.Words) await bank.ReviewAsync(word.CardId, word.CardId != missed.CardId);
        await teach.FinishAsync(6, 6);
        words = await bank.LoadAsync();
        words.Words.Single(w => w.CardId == missed.CardId).State.Should().Be(WordState.Fading, "trả lời sai là Nghé quên ngay");
        words.Words.Where(w => w.CardId != missed.CardId).Should().OnlyContain(w => w.State == WordState.Known);
        (await teach.PlanAsync()).OfType<MeaningTurn>().Select(t => t.Word.CardId).Should().Contain(missed.CardId);
        var shown = await stories.OpenAsync(story);
        shown.Percent.Should().BeGreaterThanOrEqualTo(percent).And.Be(StoryGrower.PercentOf(story, words));
        await stories.FinishAsync(shown);

        // Ngày 2 đến 7: mỗi ngày ôn từ đến hạn và học phần của việc đã hẹn
        for (int day = 1; day < 7; day++)
        {
            _clock.UtcNow = start.AddDays(day);
            foreach (var word in (await bank.LoadAsync()).Words.Where(w => w.State == WordState.Fading)) await bank.ReviewAsync(word.CardId, true);
            var planned = (await events.FindAsync(id))!;
            if (EventPlanner.StepOf(planned, interview, events.Today) == EventStep.Learn)
                await events.LearnedAsync(id, planned, EventPlanner.Today(planned, interview, events.Today));
            if (day == 3) (await events.NearestAsync())!.Key.Should().Be(id);
            if (day == 5) EventPlanner.StepOf((await events.FindAsync(id))!, interview, events.Today).Should().Be(EventStep.Rehearse, "hôm trước là ngày tổng dượt");
            await learning.RecordAttemptLocallyAsync(lessons[2].Id, 8, 8, 0, 50);
            (await comeback.ShouldWelcomeAsync()).Should().BeFalse();
        }

        words = await bank.LoadAsync();
        words.Words.Single(w => w.CardId == missed.CardId).IsRemembered.Should().BeTrue("đã ôn lại đúng");
        var later = await stories.OpenAsync(story);
        later.LastPercent.Should().Be(shown.Percent);
        later.Percent.Should().Be(StoryGrower.PercentOf(story, words)).And.BeGreaterThanOrEqualTo(shown.Percent);

        // Nghỉ tám ngày
        int remembered = words.RememberedCount;
        _clock.UtcNow = start.AddDays(14);
        EventPlanner.StepOf((await events.FindAsync(id))!, interview, events.Today).Should().Be(EventStep.Ask);
        (await bank.LoadAsync()).RememberedCount.Should().Be(remembered, "đến hạn chưa phải là quên, truyện không tụt");
        (await teach.CatchUpAsync()).Should().HaveCount(3).And.OnlyContain(p => p.Alone);
        (await comeback.ShouldWelcomeAsync()).Should().BeTrue();
        await comeback.OpenAsync();
        (await comeback.ShouldWelcomeAsync()).Should().BeFalse("mỗi lần nghỉ chỉ đón một lần");
        (await bank.AllCardsAsync()).Count(c => c.IsDue(_clock.UtcNow)).Should().BeLessThanOrEqualTo(ComebackPlan.PerDay);
    }
}
