using FluentAssertions;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Stories;
using VinaFlash.Infrastructure.Local.Dictionary;

namespace VinaFlash.Tests.Unit;

/// <summary>Truyện chuyển dần sang tiếng Anh theo đúng số từ người học nhớ.</summary>
public sealed class GrowingStoryTests
{
    private static WordSnapshot Knowing(IEnumerable<string> words) => new(words.Select(w =>
        new LearnerWord(Guid.NewGuid(), w, "nghĩa", null, null, WordState.Known, null, DateTime.UnixEpoch)));

    private static IEnumerable<string> Everything(GrowingStory story) => story.Paragraphs.SelectMany(p => p).SelectMany(s => s.Chunks).SelectMany(c => WordForms.Split(c.En)).Distinct();

    [Fact]
    public void Content_TwelveStories_OfRightLength()
    {
        GrowingStories.All.Should().HaveCount(12);
        GrowingStories.All.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        foreach (var story in GrowingStories.All)
        {
            story.Paragraphs.Sum(p => p.Count).Should().BeInRange(25, 40, story.Id);
            foreach (var sentence in story.Paragraphs.SelectMany(p => p))
            {
                sentence.English.Should().MatchRegex(@"^[""A-Z].*[.!?:""]$", story.Id);
                sentence.English.Should().NotContainAny("“", "”", "  ", " ,", " .");
                sentence.Vietnamese.Should().NotContainAny("“", "”", "  ");
            }
        }
    }

    [Fact]
    public void Quotes_AreBalanced_InEveryParagraph()
    {
        foreach (var story in GrowingStories.All)
        {
            foreach (var paragraph in story.Paragraphs)
            {
                string en = string.Concat(paragraph.Select(s => s.English)), vi = string.Concat(paragraph.Select(s => s.Vietnamese));
                (en.Count(c => c == '"') % 2).Should().Be(0, $"{story.Id}: {en}");
                (vi.Count(c => c == '"') % 2).Should().Be(0, $"{story.Id}: {vi}");
            }
        }
    }

    [Fact]
    public void Beginner_SeesAlmostAllVietnamese_WithAtMostTwoNewChunksPerParagraph()
    {
        foreach (var story in GrowingStories.All)
        {
            var shown = StoryGrower.Show(story, Knowing([]), null);
            shown.Percent.Should().Be(0);
            shown.LastPercent.Should().BeNull();
            foreach (var paragraph in shown.Paragraphs) paragraph.Sum(s => s.Chunks.Count(c => c.Look == ChunkLook.New)).Should().BeLessThanOrEqualTo(2);
            shown.NewWords.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        }
    }

    [Fact]
    public void KnowingEveryWord_TurnsTheWholeStoryEnglish()
    {
        foreach (var story in GrowingStories.All)
        {
            var shown = StoryGrower.Show(story, Knowing(Everything(story)), null);
            shown.Percent.Should().Be(100, story.Id);
            shown.Paragraphs.SelectMany(p => p).Should().OnlyContain(s => s.IsWhole);
            shown.NewWords.Should().BeEmpty();
        }
    }

    [Fact]
    public void Percent_GrowsWithWords_AndOnlyNewlyTurnedChunksGlow()
    {
        var story = GrowingStories.Find("meo-mu")!;
        var words = Everything(story).Where(w => !WordSnapshot.Base.Contains(w)).ToList();
        var first = StoryGrower.Show(story, Knowing(words.Take(12)), null);
        first.Percent.Should().BeGreaterThan(0);
        first.Paragraphs.SelectMany(p => p).SelectMany(s => s.Chunks).Should().NotContain(c => c.Look == ChunkLook.Fresh, "lần đầu thì chưa có gì để so");

        var again = StoryGrower.Show(story, Knowing(words.Take(12)), first.Mark);
        again.Paragraphs.SelectMany(p => p).SelectMany(s => s.Chunks).Should().NotContain(c => c.Look == ChunkLook.Fresh);

        var later = StoryGrower.Show(story, Knowing(words.Take(30)), first.Mark);
        later.Percent.Should().BeGreaterThan(first.Percent);
        later.LastPercent.Should().Be(first.Percent);
        later.Paragraphs.SelectMany(p => p).SelectMany(s => s.Chunks).Count(c => c.Look == ChunkLook.Fresh).Should().Be(later.Mark.Known.Count - first.Mark.Known.Count);
    }

    [Fact]
    public void Chunks_NeverLoseANegation()
    {
        // "Không có" đổi riêng thành "There was" thì câu trộn mất hẳn chữ không
        foreach (var chunk in GrowingStories.All.SelectMany(s => s.Paragraphs).SelectMany(p => p).SelectMany(s => s.Chunks))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(chunk.Vi, @"^\W*(không|chưa|đừng)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
            chunk.En.Should().MatchRegex(@"(?i)\b(no|not|never|nobody|nothing|cannot|\w+n't)\b", chunk.Vi);
        }
    }

    [Fact]
    public async Task MostNewWords_AreInTheDictionary()
    {
        var dictionary = new BundledDictionary();
        var words = GrowingStories.All.SelectMany(s => StoryGrower.Show(s, Knowing([]), null).NewWords).Distinct().ToList();
        var missing = new List<string>();
        foreach (string word in words) if (await dictionary.FindAsync(word) is null) missing.Add(word);
        missing.Should().BeEmpty();
    }

    /// <summary>Wiktionary hay xếp nghĩa cổ lên trước: "deal" từng ra "gỗ tùng", "mail" ra "áo giáp".</summary>
    [Theory]
    [InlineData("morning", "buổi sáng")]
    [InlineData("evening", "buổi tối")]
    [InlineData("wake", "thức dậy")]
    [InlineData("deal", "thỏa thuận")]
    [InlineData("meal", "bữa ăn")]
    [InlineData("mail", "thư")]
    [InlineData("last", "cuối cùng")]
    public async Task CommonWords_ShowTheirUsualMeaningFirst(string word, string meaning) =>
        (await new BundledDictionary().FindAsync(word))!.Short.Should().StartWith(meaning);

    [Fact]
    public void Names_AreNotWordsToLearn()
    {
        var sentence = GrowingStories.All.SelectMany(s => s.Paragraphs).SelectMany(p => p).First(s => s.English.Contains("Mr. Bay"));
        StoryGrower.WordsIn(sentence).Should().Contain("monday").And.NotContain("bay");
    }
}
