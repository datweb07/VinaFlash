using VinaFlash.Application.DTOs;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests;

public sealed class LessonResultTests
{
    // ---------------------------------------------------------------- Câu đúng liên tiếp

    [Fact]
    public void Combo_ClimbsThroughSounds_ThenRepeatsEveryFive()
    {
        var combo = new AnswerComboTracker();
        var steps = Enumerable.Range(1, 20).Select(_ => combo.Record(AnswerOutcome.Correct)).ToList();

        Assert.Equal([SoundEffect.Correct, SoundEffect.Correct2, SoundEffect.Correct3, SoundEffect.Correct4, SoundEffect.Combo5], steps.Take(5).Select(s => s.Sound));
        Assert.Equal(SoundEffect.Combo10, steps[9].Sound);
        Assert.Equal([5, 10, 15, 20], steps.Where(s => s.Moment != ComboMoment.None).Select(s => s.Count));
        Assert.Equal([ComboMoment.Five, ComboMoment.Ten, ComboMoment.Again, ComboMoment.Again], steps.Where(s => s.Moment != ComboMoment.None).Select(s => s.Moment));
        Assert.False(steps[3].IsHot);
        Assert.True(steps[4].IsHot);
    }

    [Fact]
    public void Combo_AlmostKeeps_WrongResets()
    {
        var combo = new AnswerComboTracker();
        for (int i = 0; i < 5; i++) combo.Record(AnswerOutcome.Correct);

        var almost = combo.Record(AnswerOutcome.Almost);
        Assert.Equal((5, ComboMoment.None, SoundEffect.Almost, true), (almost.Count, almost.Moment, almost.Sound, almost.IsHot));

        Assert.Equal(ComboMoment.Broken, combo.Record(AnswerOutcome.Wrong).Moment);
        Assert.Equal(ComboMoment.None, combo.Record(AnswerOutcome.Wrong).Moment);
        Assert.Equal(1, combo.Record(AnswerOutcome.Correct).Count);
    }

    [Theory]
    [InlineData("I recieve a letter.", "I receive a letter.", "receive")]
    [InlineData("i receive a LETTER", "I receive a letter.", "")]
    [InlineData("She go school", "She goes to school", "goes,to")]
    [InlineData(null, "Hello there", "Hello,there")]
    [InlineData("letter a", "a letter", "letter")]
    public void Diff_MarksOnlyWordsTypedDifferently(string? typed, string expected, string different)
    {
        var marks = AnswerDiff.Mark(typed, expected);
        Assert.Equal(expected, string.Join(' ', marks.Select(m => m.Word)));
        Assert.Equal(different, string.Join(',', marks.Where(m => m.Differs).Select(m => m.Word)));
    }

    // ---------------------------------------------------------------- Gom kết quả

    private static readonly DateOnly Today = new(2026, 12, 23); // thứ Tư

    private static LessonOutcome Outcome() => new() { Xp = 15, AccuracyPercent = 90, Seconds = 75, Today = Today, DailyGoalXp = 50 };

    private static QuestProgressDto Quest(Guid id, int current, int target = 3, bool canClaim = false) =>
        new(id, "code", "Học 3 bài", "", QuestPeriod.Daily, "2026-12-23", current, target, current >= target, false, canClaim, 10, 0, null);

    [Fact]
    public void Plan_Offline_ShowsOnlyWhatThePhoneKnows()
    {
        var plan = LessonResultPlanner.Build(Outcome() with { IsFirstOfDay = true, StreakBefore = 4, StreakAfter = 5, TodayXpAfter = 15 });

        Assert.True(plan.Summary.IsProvisional);
        Assert.Equal(0, plan.Summary.Coins);
        var streak = Assert.IsType<StreakScreen>(plan.More[0]);
        Assert.Equal((4, 5, null, false), (streak.From, streak.To, streak.Milestone, streak.FreezeUsed));
        var goal = Assert.Single(Assert.IsType<QuestScreen>(plan.More[1]).Steps);
        Assert.Equal((null, 0, 15, 50), (goal.QuestId, goal.From, goal.To, goal.Target));
        Assert.Equal(2, plan.More.Count);
    }

    [Fact]
    public void Plan_Everything_FitsFourScreens_EachRewardOnce()
    {
        Guid done = Guid.NewGuid(), moving = Guid.NewGuid(), still = Guid.NewGuid();
        var badge = new UnlockedAchievementDto(Guid.NewGuid(), "STREAK_7", "Tuần đầu tiên", "Học 7 ngày", "star", DateTime.UtcNow);
        var plan = LessonResultPlanner.Build(Outcome() with
        {
            AccuracyPercent = 100, Coins = 10, Gems = 2, IsProvisional = false,
            IsFirstOfDay = true, StreakBefore = 6, StreakAfter = 7,
            TodayXpBefore = 0, TodayXpAfter = 60,
            QuestsBefore = [Quest(moving, 0), Quest(done, 2), Quest(still, 1)],
            QuestsAfter = [Quest(moving, 1), Quest(done, 3, canClaim: true), Quest(still, 1)],
            Badges = [badge, badge],
            Event = new ResultEvent("Tết", 5, "lì xì")
        });

        Assert.Equal((10, 2, true), (plan.Summary.Coins, plan.Summary.Gems, plan.Summary.IsPerfect));
        Assert.Equal([typeof(StreakScreen), typeof(QuestScreen), typeof(HonorScreen)], plan.More.Select(s => s.GetType()));
        Assert.Equal(7, ((StreakScreen)plan.More[0]).Milestone);
        var steps = ((QuestScreen)plan.More[1]).Steps;
        Assert.Equal([null, done, moving], steps.Select(s => s.QuestId)); // mục tiêu ngày vừa đạt, rồi nhiệm vụ vừa xong
        Assert.Equal([false, true, false], steps.Select(s => s.CanClaim));
        Assert.Single(((HonorScreen)plan.More[2]).Badges);
    }

    [Fact]
    public void Plan_SecondLessonOfDay_HasNoStreakScreen()
    {
        var plan = LessonResultPlanner.Build(Outcome() with { StreakBefore = 7, StreakAfter = 7, TodayXpBefore = 60, TodayXpAfter = 75 });
        Assert.Empty(plan.More); // mục tiêu ngày đã đạt từ trước, không khoe lại
    }

    [Fact]
    public void Plan_WeekRow_MarksTodayAndTheDayTheFreezeSaved()
    {
        var plan = LessonResultPlanner.Build(Outcome() with
        {
            IsFirstOfDay = true, StreakBefore = 9, StreakAfter = 10, FreezeUsed = true, StudyDays = [new(2026, 12, 21)]
        });

        var week = ((StreakScreen)plan.More[0]).Week;
        Assert.Equal(new DateOnly(2026, 12, 21), week[0].Date);
        Assert.Equal([true, false, true, false, false, false, false], week.Select(d => d.Studied));
        Assert.Equal(new DateOnly(2026, 12, 22), Assert.Single(week, d => d.Frozen).Date);
        Assert.Equal(Today, Assert.Single(week, d => d.IsToday).Date);
    }

    [Fact]
    public void Plan_BrokenStreak_StartsAgainFromZero()
    {
        var plan = LessonResultPlanner.Build(Outcome() with { IsFirstOfDay = true, StreakBefore = 12, StreakAfter = 1 });
        var streak = (StreakScreen)plan.More[0];
        Assert.Equal((0, 1, null), (streak.From, streak.To, streak.Milestone));
    }

    // ---------------------------------------------------------------- Đi qua các màn

    private sealed class Stage : IResultStage
    {
        public List<string> Log { get; } = [];
        public TaskCompletionSource? Gate { get; set; }
        public CancellationToken Skip { get; private set; }

        public async Task PlayAsync(ResultScreen screen, CancellationToken skip)
        {
            Log.Add(screen.GetType().Name);
            Skip = skip;
            if (Gate is not null) await Gate.Task;
        }

        public Task RefineAsync(SummaryScreen summary, CancellationToken skip)
        {
            Log.Add($"refine {summary.Coins}");
            return Task.CompletedTask;
        }

        public void Settle(ResultScreen screen, bool isLast) => Log.Add(isLast ? "settle last" : "settle");

        public Task LeaveAsync()
        {
            Log.Add("leave");
            return Task.CompletedTask;
        }
    }

    private static readonly SummaryScreen Local = new(15, 90, 75);

    [Fact]
    public async Task Sequence_WaitsForServer_ThenShowsOfficialNumbers()
    {
        var stage = new Stage();
        var sequence = new LessonResultSequence(stage);
        var plan = new TaskCompletionSource<LessonResultPlan>();

        var start = sequence.StartAsync(Local, plan.Task);
        await sequence.ContinueAsync(); // chưa có nút, chạm không được đi tiếp
        Assert.Equal(["SummaryScreen"], stage.Log);

        plan.SetResult(new(Local with { Coins = 10, IsProvisional = false }, [new QuestScreen([])]));
        await start;
        await sequence.ContinueAsync();
        await sequence.ContinueAsync();
        await sequence.ContinueAsync(); // chạm thừa sau khi đã rời
        Assert.Equal(["SummaryScreen", "refine 10", "settle", "QuestScreen", "settle last", "leave"], stage.Log);
        Assert.Equal(ResultPhase.Finished, sequence.Phase);
    }

    [Fact]
    public async Task Sequence_TapSkipsOnlyTheCurrentScreen()
    {
        var stage = new Stage { Gate = new() };
        var sequence = new LessonResultSequence(stage);
        var start = sequence.StartAsync(Local, Task.FromResult(new LessonResultPlan(Local, [new HonorScreen([], null)])));

        sequence.Skip();
        sequence.Skip();
        Assert.True(stage.Skip.IsCancellationRequested);
        stage.Gate.SetResult();
        await start;

        stage.Gate = new();
        var next = sequence.ContinueAsync();
        await sequence.ContinueAsync(); // chạm nút hai lần liền: không nhảy cóc
        Assert.False(stage.Skip.IsCancellationRequested);
        stage.Gate.SetResult();
        await next;
        Assert.Equal(["SummaryScreen", "settle", "HonorScreen", "settle last"], stage.Log);
    }

    // ---------------------------------------------------------------- Khiên và dáng Flashy

    [Fact]
    public void FreezeNotice_ShowsEachUseOnce()
    {
        DateOnly used = new(2026, 12, 21);
        Assert.Equal(used, StreakFreezeNotice.Pending([new(2026, 12, 19), used], null, Today));
        Assert.Null(StreakFreezeNotice.Pending([used], used, Today));
        Assert.Null(StreakFreezeNotice.Pending([new(2026, 12, 1)], null, Today)); // quá cũ
        Assert.Null(StreakFreezeNotice.Pending([], null, Today));
    }

    [Theory]
    [InlineData(3, "")]
    [InlineData(7, "firescarf")]
    [InlineData(14, "firescarf")]
    [InlineData(30, "firewing")]
    [InlineData(100, "phoenix")]
    [InlineData(365, "gold")]
    public void Outfit_FollowsMilestones(int days, string outfit) => Assert.Equal(outfit, StreakOutfit.For(days));

    [Theory]
    [InlineData(0, CardVerdict.None)]
    [InlineData(80, CardVerdict.None)]
    [InlineData(90, CardVerdict.Remembered)]
    [InlineData(-90, CardVerdict.Forgot)]
    public void CardDrag_AnswersOnlyPastTheThreshold(double dx, CardVerdict expected) =>
        Assert.Equal(expected, CardDrag.Verdict(dx, 320));

    [Fact]
    public void CardDrag_NeverTiltsMoreThanTwelveDegrees()
    {
        Assert.Equal(12, CardDrag.Angle(900, 320));
        Assert.Equal(-12, CardDrag.Angle(-900, 320));
        Assert.Equal(0, CardDrag.Angle(50, 0));
    }
}
