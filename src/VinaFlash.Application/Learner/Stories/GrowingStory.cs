namespace VinaFlash.Application.Learner.Stories;

/// <summary>Một cụm khớp nhau giữa hai thứ tiếng. Đổi cả cụm chứ không đổi từng từ.</summary>
public sealed record StoryChunk(string Vi, string En);

/// <param name="English">Câu tiếng Anh tự nhiên, dùng khi mọi cụm đều đã biết.</param>
public sealed record StorySentence(IReadOnlyList<StoryChunk> Chunks, string English)
{
    public string Vietnamese => string.Join(' ', Chunks.Select(c => c.Vi));
}

public sealed record GrowingStory(string Id, string Title, string EnglishTitle, string Teaser, IReadOnlyList<IReadOnlyList<StorySentence>> Paragraphs)
{
    public int ChunkCount => Paragraphs.Sum(p => p.Sum(s => s.Chunks.Count));
}

public static class GrowingStories
{
    public static readonly IReadOnlyList<GrowingStory> All = Read(ContentFile.Text("stories.txt"));

    public static GrowingStory? Find(string? id) => All.FirstOrDefault(s => s.Id == id);

    private static List<GrowingStory> Read(string text)
    {
        var stories = new List<GrowingStory>();
        var paragraphs = new List<IReadOnlyList<StorySentence>>();
        var sentences = new List<StorySentence>();
        void EndParagraph()
        {
            if (sentences.Count > 0) paragraphs.Add(sentences);
            sentences = [];
        }

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith('#')) continue;
            if (line.Length == 0) EndParagraph();
            else if (line.StartsWith("=="))
            {
                EndParagraph();
                string[] head = line[2..].Split('|').Select(c => c.Trim()).ToArray();
                stories.Add(new GrowingStory(head[0], head[1], head[2], head[3], paragraphs = []));
            }
            else sentences.Add(Sentence(line));
        }

        EndParagraph();
        return stories;
    }

    private static StorySentence Sentence(string line)
    {
        string[] halves = line.Split(" || ");
        var chunks = halves[0].Split(';').Select(c => c.Split('=')).Select(p => new StoryChunk(p[0].Trim(), p[1].Trim())).ToList();
        return new StorySentence(chunks, halves.Length > 1 ? halves[1].Trim() : string.Join(' ', chunks.Select(c => c.En)));
    }
}

/// <summary>Native: còn tiếng Việt. Fresh: vừa thành tiếng Anh từ lần đọc trước. New: từ mới, đoán theo câu.</summary>
public enum ChunkLook { Native, Known, Fresh, New }

/// <summary>Lần đọc gần nhất. Đọc lại thì biết đoạn nào vừa đổi.</summary>
public sealed record StoryMark(int Percent, List<int> Known, bool Finished = false);

public sealed record ShownChunk(StoryChunk Source, ChunkLook Look)
{
    public string Text => Look == ChunkLook.Native ? Source.Vi : Source.En;
}

/// <param name="IsWhole">Mọi cụm đều đã biết: hiện nguyên câu tiếng Anh tự nhiên.</param>
public sealed record ShownSentence(StorySentence Source, IReadOnlyList<ShownChunk> Chunks, bool IsWhole);

/// <param name="LastPercent">Lần đọc trước, null nếu đọc lần đầu.</param>
public sealed record ShownStory(GrowingStory Story, IReadOnlyList<IReadOnlyList<ShownSentence>> Paragraphs, int Percent, int? LastPercent, StoryMark Mark, IReadOnlyList<string> NewWords);

public static class StoryGrower
{
    public const int NewPerParagraph = 2;
    /// <summary>Nhớ được ngần này từ thì những cụm chỉ có từ nền như "he said" mới thành tiếng Anh. Trước đó truyện gần như toàn tiếng Việt.</summary>
    public const int BaseWordsFrom = 10;

    public static int PercentOf(GrowingStory story, WordSnapshot words) =>
        Percent(story.Paragraphs.Sum(p => p.Sum(s => s.Chunks.Count(c => Knows(words, c)))), story.ChunkCount);

    private static int Percent(int part, int all) => all == 0 ? 0 : part * 100 / all;

    private static bool Knows(WordSnapshot words, StoryChunk chunk) =>
        words.Remembers(chunk.En) && (words.RememberedCount >= BaseWordsFrom || WordForms.Split(chunk.En).Any(w => !WordForms.IsIn(WordSnapshot.Base, w)));

    public static ShownStory Show(GrowingStory story, WordSnapshot words, StoryMark? last)
    {
        var known = new List<int>();
        var fresh = new List<string>();
        var before = last?.Known.ToHashSet();
        var met = new HashSet<string>();
        int index = 0;
        var paragraphs = new List<IReadOnlyList<ShownSentence>>();
        foreach (var paragraph in story.Paragraphs)
        {
            int first = index;
            var looks = new List<ChunkLook>();
            foreach (var chunk in paragraph.SelectMany(s => s.Chunks))
            {
                bool knows = Knows(words, chunk);
                if (knows) known.Add(index);
                looks.Add(!knows ? ChunkLook.Native : before is not null && !before.Contains(index) ? ChunkLook.Fresh : ChunkLook.Known);
                index++;
            }

            // Từ mới: cụm ngắn chỉ thiếu đúng một từ, chưa gặp ở đoạn trên, và mỗi câu nhiều nhất một cụm để còn đoán được
            int at = 0, given = 0;
            foreach (var sentence in paragraph)
            {
                bool room = sentence.Chunks.Count > 1;
                for (int i = 0; i < sentence.Chunks.Count; i++, at++)
                {
                    if (!room || given >= NewPerParagraph || looks[at] != ChunkLook.Native || MissingWord(sentence.Chunks[i], words) is not { } word || !met.Add(word)) continue;
                    looks[at] = ChunkLook.New;
                    fresh.Add(word);
                    given++;
                    room = false;
                }
            }

            var shown = new List<ShownSentence>();
            at = 0;
            foreach (var sentence in paragraph)
            {
                var chunks = sentence.Chunks.Select(c => new ShownChunk(c, looks[at++])).ToList();
                shown.Add(new ShownSentence(sentence, chunks, chunks.All(c => c.Look is ChunkLook.Known or ChunkLook.Fresh)));
            }

            paragraphs.Add(shown);
        }

        int percent = Percent(known.Count, index);
        return new ShownStory(story, paragraphs, percent, last?.Percent, new StoryMark(percent, known, last?.Finished ?? false), fresh);
    }

    private static string? MissingWord(StoryChunk chunk, WordSnapshot words)
    {
        var all = WordForms.Split(chunk.En).ToList();
        // Tên riêng không phải từ mới
        var missing = all.Where(w => !WordForms.IsIn(WordSnapshot.Base, w) && !words.Remembers(w)).Distinct().ToList();
        return all.Count <= 3 && missing.Count == 1 && missing[0].Length > 2 && !IsName(chunk.En, missing[0]) ? missing[0] : null;
    }

    private static bool IsName(string text, string word)
    {
        int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
        return at >= 0 && char.IsUpper(text[at]);
    }

    /// <summary>Các từ đáng tra trong câu: bỏ từ ai cũng biết và tên riêng.</summary>
    public static IEnumerable<string> WordsIn(StorySentence sentence)
    {
        var names = Names(sentence);
        return WordForms.Split(sentence.English).Where(w => !names.Contains(w) && !WordForms.IsIn(WordSnapshot.Base, w));
    }

    /// <summary>"Mr. Bay" là chú Bảy, không phải cái vịnh: chữ viết hoa có mặt ở cả hai thứ tiếng là tên riêng.</summary>
    private static HashSet<string> Names(StorySentence sentence)
    {
        var vietnamese = Capitals(sentence.Vietnamese);
        return Capitals(sentence.English).Where(vietnamese.Contains).ToHashSet();

        static HashSet<string> Capitals(string text) =>
            text.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim('"', '“', '”', '(', '\'')).Where(w => w.Length > 0 && char.IsUpper(w[0]))
                .Select(w => WordForms.WithoutMarks(WordForms.Normalize(w))).Select(w => w.EndsWith("'s", StringComparison.Ordinal) ? w[..^2] : w).ToHashSet();
    }
}

/// <summary>Một từ đáng lưu trong câu, đã tra sẵn nghĩa.</summary>
public sealed record StoryWord(string Word, string Meaning, string? Phonetic, bool Saved);

public sealed class StoryService(WordBank bank, ILearnerStore store, IWordLookup dictionary)
{
    public async Task<IReadOnlyList<(GrowingStory Story, int Percent, StoryMark? Last)>> ListAsync(CancellationToken ct = default)
    {
        var words = await bank.LoadAsync(ct).ConfigureAwait(false);
        var marks = (await store.ListAsync<StoryMark>(LearnerKinds.Story, ct).ConfigureAwait(false)).ToDictionary(m => m.Key, m => m.Value);
        return GrowingStories.All.Select(s => (s, StoryGrower.PercentOf(s, words), marks.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<ShownStory> OpenAsync(GrowingStory story, CancellationToken ct = default) =>
        StoryGrower.Show(story, await bank.LoadAsync(ct).ConfigureAwait(false), await store.GetAsync<StoryMark>(LearnerKinds.Story, story.Id, ct).ConfigureAwait(false));

    public async Task FinishAsync(ShownStory shown, CancellationToken ct = default)
    {
        await store.SaveAsync(LearnerKinds.Story, shown.Story.Id, shown.Mark with { Finished = true }, ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.GrowingStory, finished: true, ct).ConfigureAwait(false);
    }

    /// <summary>Các từ đáng học trong một câu, bỏ từ nền và tên riêng.</summary>
    public Task<IReadOnlyList<StoryWord>> WordsAsync(StorySentence sentence, CancellationToken ct = default) => LookupAsync(StoryGrower.WordsIn(sentence), ct);

    public async Task<IReadOnlyList<StoryWord>> LookupAsync(IEnumerable<string> words, CancellationToken ct = default)
    {
        var known = await bank.LoadAsync(ct).ConfigureAwait(false);
        var found = new List<StoryWord>();
        foreach (string word in words)
        {
            if (await dictionary.FindAsync(word, ct).ConfigureAwait(false) is not { } entry || entry.Short.Length == 0 || found.Any(f => f.Word == entry.Word)) continue;
            found.Add(new StoryWord(entry.Word, entry.Short, entry.Phonetic, known.HasMet(entry.Word)));
        }

        return found;
    }

    public Task<bool> SaveWordAsync(StoryWord word, string sentence, CancellationToken ct = default) => bank.AddAsync(word.Word, word.Meaning, word.Phonetic, sentence, ct);
}
