namespace VinaFlash.Application.Exercises;

public sealed record VocabularyItemDto(
    string FrontText,
    string BackText,
    string? Phonetic = null,
    string? ExampleSentence = null);

public sealed record MultipleChoicePayload(
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string? ImageUrl = null,
    string? AudioText = null);

public sealed record TranslatePayload(
    string SourceText,
    IReadOnlyList<string> AcceptedAnswers,
    string? Hint = null);

public sealed record WordOrderPayload(
    string SourceText,
    IReadOnlyList<string> CorrectTokens,
    IReadOnlyList<string>? DistractorTokens = null);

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
    string? AudioUrl = null);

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
