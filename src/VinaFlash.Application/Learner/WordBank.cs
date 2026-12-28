using VinaFlash.Application.Exercises;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Learner;

/// <summary>Learning: mới gặp trong bài, chưa ôn lần nào. Known: đang nhớ. Fading: đến hạn hoặc vừa quên.</summary>
public enum WordState { Learning, Known, Fading }

public sealed record LearnerWord(Guid CardId, string Front, string Back, string? Phonetic, string? Example, WordState State, DateTime? DueAt, DateTime Since)
{
    /// <summary>Lần ôn gần nhất trả lời đúng.</summary>
    public bool IsRemembered { get; init; } = State == WordState.Known;

    public static WordState StateOf(Card card, DateTime now) =>
        card.IsNew ? WordState.Learning : card.RepetitionCount == 0 || card.IsDue(now) ? WordState.Fading : WordState.Known;
}

/// <summary>Mọi từ của người học ở một thời điểm. Trí nhớ của Nghé, phần trăm truyện, ngày trở lại đều đọc từ đây nên luôn khớp nhau.</summary>
public sealed class WordSnapshot
{
    /// <summary>Từ nền ai học bài đầu cũng gặp.</summary>
    public static readonly IReadOnlySet<string> Base = ContentFile.Text("base-words.txt").Split('\n').Where(l => !l.StartsWith('#'))
        .SelectMany(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Select(WordForms.Normalize).ToHashSet();

    private readonly HashSet<string> _remembered;
    private readonly HashSet<string> _met;

    public WordSnapshot(IEnumerable<LearnerWord> words, IEnumerable<string>? knownMeaning = null)
    {
        Words = words.ToList();
        var loan = (knownMeaning ?? []).Select(WordForms.Normalize).ToList();
        // Đến hạn chưa phải là quên: chỉ khi trả lời sai (số lần nhớ về 0) thì từ mới rời khỏi truyện
        _remembered = [.. Words.Where(w => w.State != WordState.Learning && w.IsRemembered).SelectMany(w => WordForms.Split(w.Front)), .. loan];
        _met = [.. Words.SelectMany(w => WordForms.Split(w.Front)), .. loan];
    }

    public IReadOnlyList<LearnerWord> Words { get; }
    public int RememberedCount => _remembered.Count;

    /// <summary>Mọi từ trong cụm đều là từ nền hoặc từ người học đang nhớ.</summary>
    public bool Remembers(string phrase) => WordForms.Split(phrase).All(w => WordForms.IsIn(Base, w) || WordForms.IsIn(_remembered, w));

    /// <summary>Đã gặp trong bài học hoặc đã lưu, dù chưa ôn.</summary>
    public bool HasMet(string phrase) => WordForms.Split(phrase).All(w => WordForms.IsIn(Base, w) || WordForms.IsIn(_met, w));
}

/// <summary>Đọc và ghi từ của người học. Mọi lượt trả lời ở các tính năng mới đều là một lượt ôn thật.</summary>
public sealed class WordBank(IDeckRepository decks, ICardRepository cards, IReviewLogRepository logs, ISm2Scheduler scheduler,
    ILocalLearningRepository learning, ILearnerStore store, IDateTimeProvider clock)
{
    public async Task<WordSnapshot> LoadAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var loan = await store.ListAsync<KnownWord>(LearnerKinds.Word, ct).ConfigureAwait(false);
        return new WordSnapshot((await AllCardsAsync(ct).ConfigureAwait(false))
            // Một từ có thể nằm ở nhiều bộ thẻ: giữ thẻ đang nhớ tốt nhất
            .GroupBy(c => c.FrontText.Trim().ToLowerInvariant()).Select(g => g.OrderByDescending(c => c.RepetitionCount).ThenBy(c => c.CreatedAt).First())
            .Select(c => new LearnerWord(c.Id, c.FrontText.Trim(), c.BackText.Trim(), c.Phonetic, c.ExampleSentence, LearnerWord.StateOf(c, now), c.NextReviewAt, c.CreatedAt)
            {
                IsRemembered = c.RepetitionCount > 0
            }).ToList(), loan.Select(w => w.Key));
    }

    public async Task<IReadOnlyList<Card>> AllCardsAsync(CancellationToken ct = default)
    {
        var all = new List<Card>();
        foreach (var deck in await decks.GetAllAsync(ct).ConfigureAwait(false))
        {
            // Thẻ tự tạo cả câu dài không phải là từ
            all.AddRange((await cards.GetByDeckIdAsync(deck.Id, ct).ConfigureAwait(false)).Where(c => !c.IsDeleted && c.FrontText.Trim().Length is > 0 and <= 40));
        }

        return all;
    }

    /// <summary>Một lượt ôn thật: đổi lịch của thẻ và ghi vào nhật ký ôn.</summary>
    public async Task ReviewAsync(Guid cardId, bool remembered, CancellationToken ct = default)
    {
        if (await cards.GetByIdAsync(cardId, ct).ConfigureAwait(false) is not { } card) return;
        var log = scheduler.ApplyReview(card, remembered ? ReviewRating.Good : ReviewRating.Again, clock.UtcNow);
        await cards.UpdateAsync(card, ct).ConfigureAwait(false);
        await logs.AddAsync(log, ct).ConfigureAwait(false);
    }

    /// <summary>Chỉ dời ngày ôn, không đụng tới mức nhớ và nhật ký ôn.</summary>
    public async Task RescheduleAsync(IReadOnlyDictionary<Guid, DateTime> due, CancellationToken ct = default)
    {
        foreach (var (id, at) in due)
        {
            if (await cards.GetByIdAsync(id, ct).ConfigureAwait(false) is not { } card) continue;
            card.NextReviewAt = at;
            await cards.UpdateAsync(card, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Thêm vào bộ "Từ vựng đã học". Trả về false nếu đã có sẵn.</summary>
    public async Task<bool> AddAsync(string word, string meaning, string? phonetic, string? sentence, CancellationToken ct = default) =>
        await learning.AddVocabularyToLearnedDeckAsync([new VocabularyItemDto(word.Trim(), meaning.Trim(), phonetic ?? "", sentence ?? "")], ct).ConfigureAwait(false) > 0;

    /// <summary>Đã đi tới bài thứ mấy của khóa, tính cả bài được bỏ qua nhờ xếp lớp.</summary>
    public async Task<int> LessonsReachedAsync(CancellationToken ct = default)
    {
        int best = 0;
        foreach (var course in await learning.GetCoursesAsync(ct).ConfigureAwait(false))
        {
            var detail = await learning.GetCourseDetailAsync(course.Id, ct).ConfigureAwait(false);
            best = Math.Max(best, detail?.Units.SelectMany(u => u.Lessons).Count(l => l.IsCompleted || l.IsSkipped) ?? 0);
        }

        return best;
    }
}

/// <summary>Từ mượn người học đã biết nghĩa. Không nói gì về phát âm và không mở khóa bài nào.</summary>
public sealed record KnownWord(string Meaning);
