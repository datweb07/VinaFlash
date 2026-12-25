namespace VinaFlash.Application.Exercises;

public sealed record VocabularyItemDto(
    string FrontText,
    string BackText,
    string? Phonetic = null,
    string? ExampleSentence = null);

/// <summary>Trộn lựa chọn mỗi lần hiện: người soạn hay để đáp án đúng ở A, học vẹt vị trí là qua bài.</summary>
public static class ChoiceShuffle
{
    public static (IReadOnlyList<string> Options, int CorrectIndex) Mix(IReadOnlyList<string> options, int correctIndex)
    {
        if (correctIndex < 0 || correctIndex >= options.Count) return (options, correctIndex);
        var order = Enumerable.Range(0, options.Count).ToArray();
        Random.Shared.Shuffle(order);
        return (order.Select(i => options[i]).ToList(), Array.IndexOf(order, correctIndex));
    }
}

public sealed record MultipleChoicePayload(
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string? ImageUrl = null,
    string? AudioText = null)
{
    // Loa đọc đúng lựa chọn đúng thì nghe là biết đáp án: chỉ được đọc sau khi đã kiểm tra
    public bool AudioRevealsAnswer() =>
        CorrectIndex >= 0 && CorrectIndex < Options.Count
        && string.Equals(AudioText?.Trim(), Options[CorrectIndex].Trim(), StringComparison.OrdinalIgnoreCase);

    public MultipleChoicePayload Shuffled()
    {
        var (options, correct) = ChoiceShuffle.Mix(Options, CorrectIndex);
        return this with { Options = options, CorrectIndex = correct };
    }
}

public sealed record TranslatePayload(
    string SourceText,
    IReadOnlyList<string> AcceptedAnswers,
    string? Hint = null);

public sealed record WordOrderPayload(
    string SourceText,
    IReadOnlyList<string> CorrectTokens,
    IReadOnlyList<string>? DistractorTokens = null,
    IReadOnlyList<IReadOnlyList<string>>? AlternativeOrders = null)
{
    /// <summary>Kho từ cho người học: từ đúng lẫn từ gây nhiễu, đã xáo.</summary>
    public IReadOnlyList<string> ShuffledTokens() =>
        CorrectTokens.Concat(DistractorTokens ?? []).OrderBy(_ => Random.Shared.Next()).ToList();
}

public sealed record FillBlankPayload(
    string SentenceWithBlank,
    IReadOnlyList<string> AcceptedAnswers,
    IReadOnlyList<string>? Choices = null,
    string? Hint = null);

public sealed record ListenAndTypePayload(
    string TtsText,
    IReadOnlyList<string> AcceptedAnswers,
    string? AudioUrl = null);

public sealed record ListenChoosePayload(
    string TtsText,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string? AudioUrl = null)
{
    public ListenChoosePayload Shuffled()
    {
        var (options, correct) = ChoiceShuffle.Mix(Options, CorrectIndex);
        return this with { Options = options, CorrectIndex = correct };
    }
}

public sealed record MatchPairItem(string Left, string Right);

public sealed record MatchPairsPayload(
    IReadOnlyList<MatchPairItem> Pairs);

/// <summary>
/// Payload cho bài tập luyện nói (Speaking) & chế độ Shadowing.
/// </summary>
public sealed record SpeakingPayload(
    string TargetSentence,
    string? Phonetic = null,
    string? TranslationVi = null,
    IReadOnlyList<string>? AcceptedVariants = null,
    int MaxDurationSeconds = 12,
    double PassScoreThreshold = 70.0,
    string? AudioUrl = null);

/// <summary>
/// Payload cho bài tập Sửa câu sai (GĐ13): hiển thị câu chứa lỗi ngữ pháp/từ vựng để người học sửa lại.
/// </summary>
public sealed record ErrorCorrectionPayload(
    string IncorrectSentence,
    string WrongSegment,
    IReadOnlyList<string> AcceptedCorrections,
    string? HintVi = null);

/// <summary>
/// Payload cho bài tập Dịch cả câu có gợi ý từ vựng (GĐ13).
/// </summary>
public sealed record GuidedTranslationPayload(
    string SourceTextVi,
    IReadOnlyList<string> HintWordsEn,
    IReadOnlyList<string> AcceptedAnswers)
{
    /// <summary>Chạm một cụm gợi ý thì nối vào cuối câu đang gõ, không xóa phần đã có.</summary>
    public static string Append(string? typed, string phrase) =>
        string.IsNullOrWhiteSpace(typed) ? phrase : $"{typed.TrimEnd()} {phrase}";
}
