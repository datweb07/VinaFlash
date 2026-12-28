using FluentAssertions;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Teach;

namespace VinaFlash.Tests.Unit;

/// <summary>Dạy Nghé: nội dung đúng khuôn, bài dạy bám vào đúng những gì người học đã học.</summary>
public sealed class TeachTests
{
    private static readonly DateTime Now = new(2027, 1, 4, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Dictionary<string, RuleMemory> Nothing = [];

    private static LearnerWord Word(string front, string back, WordState state = WordState.Known, int dueInDays = 5) =>
        new(Guid.NewGuid(), front, back, null, null, state, Now.AddDays(dueInDays), Now.AddDays(-10)) { IsRemembered = state != WordState.Learning };

    private static WordSnapshot Words(params LearnerWord[] words) => new(words);

    [Fact]
    public void Content_HasEnough_AndEveryLineIsSound()
    {
        TeachContent.Sentences.Count.Should().BeGreaterThanOrEqualTo(150);
        TeachContent.Diary.Count.Should().BeGreaterThanOrEqualTo(80);
        TeachContent.Pairs.Count.Should().BeGreaterThanOrEqualTo(30);
        TeachContent.Sentences.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        TeachContent.Diary.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        TeachContent.Rules.Select(r => r.Id).Should().BeEquivalentTo(TeachContent.Sentences.Select(s => s.RuleId).Distinct());
        foreach (var s in TeachContent.Sentences)
        {
            s.OtherFixes.Should().HaveCount(2, s.Wrong).And.OnlyHaveUniqueItems().And.NotContain(s.Fix).And.NotContain(s.Spot);
            s.Right.Should().NotBe(s.Wrong).And.MatchRegex(@"^[A-Z].*[.!?]$");
            s.Wrong.Should().MatchRegex(@"^[A-Z].*[.!?]$").And.NotContain("  ");
            s.Next.Should().MatchRegex(@"^[A-Z].*[.!?]$");
            s.Next.Should().NotBe(s.Right);
            s.Lesson.Should().BeInRange(1, 48);
        }
    }

    [Fact]
    public void EveryWrittenSentence_MarksExactlyTheWrongWords()
    {
        foreach (var s in TeachContent.Sentences)
        {
            var wrong = TeachPlanner.Write(s, true, new Random(1));
            wrong.Text.Should().Be(s.Wrong);
            string.Join(' ', wrong.Spot.Order().Select(i => wrong.Words[i])).TrimEnd('.', ',', '!', '?').Should().BeEquivalentTo(s.Spot.TrimEnd('.', ',', '!', '?'));
            wrong.Fixes[wrong.FixAnswer].Should().Be(s.Fix);
            wrong.Reasons[wrong.ReasonAnswer].Id.Should().Be(s.RuleId);
            wrong.Reasons.Should().HaveCount(3).And.OnlyHaveUniqueItems();
            TeachPlanner.Write(s, false, new Random(1)).Should().Match<SentenceTurn>(t => t.IsFine && t.Text == s.Right);
        }
    }

    [Fact]
    public void NewLearner_GetsOnlyTheFirstLessons_WithOneCorrectSentenceMixedIn()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var turns = TeachPlanner.Plan(Words(), Nothing, 0, Now, seed);
            turns.Should().HaveCount(TeachPlanner.Turns);
            var sentences = turns.OfType<SentenceTurn>().ToList();
            sentences.Should().OnlyContain(t => t.Source.Lesson <= TeachPlanner.FirstLessons);
            sentences.Count(t => t.IsFine).Should().BeInRange(1, 2);
            sentences.Select(t => t.Source.Id).Should().OnlyHaveUniqueItems();
            sentences[0].IsFine.Should().BeFalse("câu đầu phải cho thấy ngay trò chơi");
        }
    }

    [Fact]
    public void ForgottenWords_AreAsked_AndTheAnswerIsAlwaysThere()
    {
        var words = Words(Word("late", "muộn", WordState.Fading, -3), Word("tired", "mệt", WordState.Fading, -1), Word("brother", "anh trai, em trai"),
            Word("younger brother", "em trai", WordState.Fading, -2));
        for (int seed = 0; seed < 30; seed++)
        {
            var asked = TeachPlanner.Plan(words, Nothing, 10, Now, seed).OfType<MeaningTurn>().ToList();
            asked.Select(t => t.Word.Front).Should().BeEquivalentTo("late", "tired", "younger brother");
            foreach (var turn in asked)
            {
                turn.Options.Should().HaveCount(4).And.OnlyHaveUniqueItems();
                turn.Options[turn.Answer].Should().Be(turn.Word.Back);
            }

            asked.Single(t => t.Word.Front == "younger brother").Options.Should().NotContain("anh trai, em trai", "nghĩa trùng nhau thì không chọn được");
        }
    }

    [Fact]
    public void RuleMemory_WaitsLongerWhenRight_AndComesBackTomorrowWhenWrong()
    {
        var memory = new RuleMemory().After("a", true, Now);
        memory.DueAt.Should().Be(Now.AddDays(1));
        memory = memory.After("b", true, Now).After("c", true, Now);
        memory.DueAt.Should().Be(Now.AddDays(7));
        memory = memory.After("d", false, Now);
        (memory.DueAt, memory.Step, memory.Right, memory.Wrong).Should().Be((Now.AddDays(1), 0, 3, 1));
        for (int i = 0; i < 40; i++) memory = memory.After("s" + i, true, Now);
        memory.Seen.Should().HaveCount(12);
        memory.DueAt.Should().Be(Now.AddDays(60));
    }

    [Fact]
    public void DueRule_ComesBackFirst_WithAnotherSentence()
    {
        var seen = TeachContent.Sentences.First(s => s.RuleId == "be-adj");
        var memory = new Dictionary<string, RuleMemory> { ["be-adj"] = new RuleMemory().After(seen.Id, false, Now.AddDays(-2)) };
        var turn = TeachPlanner.Plan(Words(), memory, 10, Now, 7).OfType<SentenceTurn>().First(t => t.Source.RuleId == "be-adj");
        turn.Source.Id.Should().NotBe(seen.Id);
    }

    [Fact]
    public void Diary_UsesOnlyTaughtWords_AndGrowsWithThem()
    {
        var day = new DateOnly(2027, 1, 4);
        var few = DiaryWriter.Write(Words(Word("hello", "xin chào")), [], null, day, false);
        few.Lines.Should().HaveCount(2);
        few.Lines.Should().Contain(l => l.En == "I am Nghé.");

        var many = Words(TeachContent.Diary.Where(d => d.Needs.Length > 0).Select(d => Word(d.Needs, "x")).ToArray());
        var first = DiaryWriter.Write(many, [few], null, day.AddDays(1), false);
        first.Lines.Should().HaveCount(DiaryWriter.MaxLines);
        first.Lines.Select(l => l.Id).Should().NotIntersectWith(few.Lines.Select(l => l.Id));
        DiaryWriter.Write(many, [few], first, day.AddDays(1), false).Lines.Should().Equal(first.Lines, "dạy lần hai trong ngày không viết lại trang");
        few.Lines.Concat(first.Lines).Select(l => TeachContent.Diary.First(d => d.Id == l.Id)).Should().OnlyContain(d => d.Needs == "" || many.HasMet(d.Needs));
        Words().HasMet("hungry").Should().BeFalse();
    }

    [Fact]
    public void Snapshot_ForgetsAWordOnlyAfterAWrongAnswer()
    {
        var due = Word("mango", "xoài", WordState.Fading, -1);
        Words(due).Remembers("mangoes").Should().BeTrue();
        Words(due with { IsRemembered = false }).Remembers("mango").Should().BeFalse();
        Words(Word("mango", "xoài", WordState.Learning)).Remembers("mango").Should().BeFalse();
        Words(Word("mango", "xoài", WordState.Learning)).HasMet("a mango").Should().BeTrue();
        new WordSnapshot([], ["taxi"]).Remembers("the taxi").Should().BeTrue();
    }

    [Fact]
    public void Exam_AsksOnlyReviewedWords()
    {
        var words = Words(Enumerable.Range(0, 20).Select(i => Word("w" + i, "nghĩa " + i, i < 9 ? WordState.Known : WordState.Learning)).ToArray());
        var exam = TeachPlanner.Exam(words, 3);
        exam.Should().HaveCount(TeachPlanner.ExamWords);
        exam.Should().OnlyContain(t => t.Word.State != WordState.Learning);
    }
}
