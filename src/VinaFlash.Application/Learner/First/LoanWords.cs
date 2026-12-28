using VinaFlash.Application.Learner.Teach;

namespace VinaFlash.Application.Learner.First;

/// <param name="Reading">Cách người Việt hay đọc từ này.</param>
public sealed record LoanWord(string Word, string Meaning, string Reading);

/// <param name="Said">Từ người Việt hay dùng.</param>
/// <param name="Better">Người nói tiếng Anh dùng từ nào cho ý đó.</param>
public sealed record FalseFriend(string Said, string Vietnamese, string English, string Better);

/// <summary>Từ tiếng Anh người Việt dùng hằng ngày mà không để ý.</summary>
public static class LoanWords
{
    public const int PageSize = 24, ReadAloud = 3;

    public static readonly IReadOnlyList<LoanWord> All = TeachContent.Rows("loanwords.txt", 3).Select(p => new LoanWord(p[0], p[1], p[2])).ToList();
    public static readonly IReadOnlyList<FalseFriend> FalseFriends = TeachContent.Rows("false-friends.txt", 4).Select(p => new FalseFriend(p[0], p[1], p[2], p[3])).ToList();

    /// <summary>Ba từ để nghe thử kiểu Anh, lấy trong những từ vừa chọn. Chưa chọn từ nào thì lấy ba từ quen nhất.</summary>
    public static IReadOnlyList<LoanWord> ToHear(IReadOnlySet<string> known) =>
        All.Where(w => known.Contains(w.Word) && w.Reading.Length > 0).Concat(All.Where(w => w.Reading.Length > 0)).DistinctBy(w => w.Word).Take(ReadAloud).ToList();
}

public sealed class FirstMinuteService(ILearnerStore store)
{
    public async Task<HashSet<string>> KnownAsync(CancellationToken ct = default) =>
        (await store.ListAsync<KnownWord>(LearnerKinds.Word, ct).ConfigureAwait(false)).Select(w => w.Key).ToHashSet();

    /// <summary>Chỉ đánh dấu đã biết nghĩa. Không tạo thẻ, không tính là phát âm đúng, không mở khóa bài.</summary>
    public async Task SaveAsync(IReadOnlySet<string> known, CancellationToken ct = default)
    {
        var before = await KnownAsync(ct).ConfigureAwait(false);
        var loan = LoanWords.All.ToDictionary(w => w.Word);
        await store.SaveManyAsync(LearnerKinds.Word, known.Where(w => !before.Contains(w) && loan.ContainsKey(w)).Select(w => KeyValuePair.Create(w, new KnownWord(loan[w].Meaning))).ToList(), ct).ConfigureAwait(false);
        foreach (string gone in before.Where(w => !known.Contains(w) && loan.ContainsKey(w))) await store.RemoveAsync(LearnerKinds.Word, gone, ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.FirstMinute, finished: true, ct).ConfigureAwait(false);
    }
}
