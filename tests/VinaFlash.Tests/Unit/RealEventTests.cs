using FluentAssertions;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.CanDo;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Application.Notifications;

namespace VinaFlash.Tests.Unit;

/// <summary>Chuyện thật sắp tới và Sổ làm được: nội dung đủ, chia ngày đúng, kể cả khi chỉ còn một ngày.</summary>
public sealed class RealEventTests
{
    private static readonly DateOnly Today = new(2027, 3, 10);
    private static readonly Situation Interview = Situations.Find("phong-van")!;

    private static PlannedEvent In(int days) => new() { Situation = Interview.Id, Date = Today.AddDays(days).ToString("yyyy-MM-dd") };

    [Fact]
    public void Content_TenSituations_EachWithEnoughLinesAndSurprises()
    {
        Situations.All.Should().HaveCount(10);
        Situations.Rescue.Count.Should().BeGreaterThanOrEqualTo(5);
        foreach (var s in Situations.All)
        {
            s.Lines.Count.Should().BeInRange(8, 12, s.Id);
            s.Lines.Select(l => l.Id).Should().OnlyHaveUniqueItems();
            s.Surprises.Should().HaveCount(3, s.Id);
            foreach (var x in s.Surprises) x.OtherReplies.Should().HaveCount(2).And.NotContain(x.Reply);
            foreach (var l in s.Lines) l.English.Should().MatchRegex(@"^[A-Z].*[.!?]$");
        }

        Situations.Find("di-kham")!.Note.Should().Contain("không thay lời khuyên của bác sĩ");
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 10)]
    [InlineData(2, 10)]
    [InlineData(3, 5)]
    [InlineData(6, 2)]
    [InlineData(40, 2)]
    public void Lines_AreSplitOverTheDaysLeft(int days, int expected) => EventPlanner.Today(In(days), Interview, Today).Should().HaveCount(expected);

    [Fact]
    public void WalkingThroughTheDays_FinishesBeforeTheRehearsalDay()
    {
        for (int total = 2; total <= 20; total++)
        {
            var e = In(total);
            for (int day = 0; day < total; day++)
            {
                var now = Today.AddDays(day);
                if (EventPlanner.StepOf(e, Interview, now) != EventStep.Learn) continue;
                e = e with { Learned = [.. e.Learned, .. EventPlanner.Today(e, Interview, now).Select(l => l.Id)], LastLearnedOn = now.ToString("yyyy-MM-dd") };
                if (day < total - 1 && e.Learned.Count < Interview.Lines.Count) EventPlanner.StepOf(e, Interview, now).Should().Be(EventStep.DoneToday);
            }

            EventPlanner.StepOf(e, Interview, Today.AddDays(total - 1)).Should().Be(EventStep.Rehearse, $"{total} ngày");
        }
    }

    [Fact]
    public void Steps_AfterTheDay_AskOnce()
    {
        var done = In(0) with { Learned = Interview.Lines.Select(l => l.Id).ToList(), Rehearsed = true };
        EventPlanner.StepOf(done, Interview, Today).Should().Be(EventStep.Ready);
        EventPlanner.StepOf(done, Interview, Today.AddDays(1)).Should().Be(EventStep.Ask);
        EventPlanner.StepOf(done with { Closed = true }, Interview, Today.AddDays(1)).Should().Be(EventStep.Closed);
    }

    [Fact]
    public void Rehearsal_HasTheKeyLines_AndEverySurprise()
    {
        foreach (var s in Situations.All)
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var questions = EventPlanner.Rehearsal(s, seed);
                questions.Should().HaveCount(8);
                questions.Where(q => q.Heard is not null).Select(q => q.Heard).Should().BeEquivalentTo(s.Surprises.Select(x => x.English));
                questions.Where(q => q.Heard is null).Select(q => q.Options[q.Answer]).Should().Contain(s.Lines.Take(3).Select(l => l.English));
                questions.Should().OnlyContain(q => q.Options.Count == 3 && q.Options.Distinct().Count() == 3);
            }
        }
    }

    [Fact]
    public void CanDo_ListIsSound_AndLinksToRealPlaces()
    {
        CanDoList.All.Count.Should().BeGreaterThanOrEqualTo(40);
        CanDoList.All.Select(i => i.Id).Should().OnlyHaveUniqueItems();
        CanDoList.All.Select(i => i.Title).Should().OnlyHaveUniqueItems();
        foreach (var item in CanDoList.All)
        {
            item.Lesson.Should().BeInRange(1, 48);
            if (item.Situation.Length > 0) Situations.Find(item.Situation).Should().NotBeNull(item.Id);
            var (options, answer) = CanDoList.Question(item, 5);
            options.Should().HaveCount(3).And.OnlyHaveUniqueItems();
            options[answer].Should().Be(item.Example);
        }

        Situations.All.Select(s => s.Id).Should().BeSubsetOf(CanDoList.All.Select(i => i.Situation));
    }

    [Fact]
    public void CanDo_LevelsClimb_OneAtATime()
    {
        var item = CanDoList.Find("nhan-phong")!;
        var none = new HashSet<string>();
        CanDoList.LevelOf(item, null, 0, none).Should().Be(CanDoLevel.None);
        CanDoList.LevelOf(item, null, item.Lesson, none).Should().Be(CanDoLevel.Learned);
        CanDoList.LevelOf(item, new CanDoRecord(true), 0, none).Should().Be(CanDoLevel.InApp);
        CanDoList.LevelOf(item, null, 0, new HashSet<string> { "khach-san" }).Should().Be(CanDoLevel.InApp);
        CanDoList.LevelOf(item, new CanDoRecord(false, ["2027-03-10"]), 0, none).Should().Be(CanDoLevel.InLife);
    }

    [Fact]
    public void Reminder_ComesOnce_TheEveningBefore()
    {
        var now = new DateTimeOffset(2027, 3, 10, 12, 0, 0, TimeSpan.FromHours(7));
        ReminderSchedule.EveningBefore(now, "2027-03-12").Should().Be(new DateTimeOffset(2027, 3, 11, 19, 0, 0, TimeSpan.FromHours(7)));
        ReminderSchedule.EveningBefore(now, "2027-03-11").Should().Be(new DateTimeOffset(2027, 3, 10, 19, 0, 0, TimeSpan.FromHours(7)));
        ReminderSchedule.EveningBefore(now, "2027-03-10").Should().BeNull();
        ReminderSchedule.EveningBefore(now, "hỏng").Should().BeNull();
    }

    [Fact]
    public void Opening_IsGradual_ButSwitchesRule()
    {
        FeatureOpening.IsShown(LearnerFeatures.Teach, 0).Should().BeTrue();
        FeatureOpening.IsShown(LearnerFeatures.RealEvent, 0).Should().BeFalse();
        FeatureOpening.IsShown(LearnerFeatures.RealEvent, 1).Should().BeTrue();
        LearnerFeatures.All.Should().OnlyContain(f => FeatureOpening.IsShown(f, 2));
        FeatureOpening.IsOn(null, LearnerFeatures.Teach).Should().BeTrue();
        FeatureOpening.IsOn(new Dictionary<string, bool> { [LearnerFeatures.Teach] = false }, LearnerFeatures.Teach).Should().BeFalse();
    }
}
