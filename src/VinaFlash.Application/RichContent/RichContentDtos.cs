using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.RichContent;

public sealed record StoryLineDto(
    string Speaker,
    string TextEn,
    string TranslationVi,
    string? AudioUrl = null);

public sealed record StoryQuestionDto(
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string ExplanationVi);

public sealed record StoryReadingSummaryDto(
    Guid Id,
    string Slug,
    string Title,
    string Subtitle,
    CefrLevel CefrLevel,
    string Topic,
    bool IsDialogue,
    int EstimatedMinutes,
    long EstimatedBytes);

public sealed record StoryReadingDetailDto(
    StoryReadingSummaryDto Summary,
    IReadOnlyList<StoryLineDto> Lines,
    IReadOnlyList<StoryQuestionDto> Questions,
    IReadOnlyList<DictionaryLookupDto> InlineDictionary);

public sealed record DictionaryLookupDto(
    string Word,
    string Ipa,
    string PartOfSpeech,
    string MeaningVi,
    string? ExampleEn,
    string? ExampleVi,
    CefrLevel CefrLevel);

public sealed record DailyWordIdiomDto(
    Guid Id,
    DateOnly FeatureDate,
    bool IsIdiom,
    string Expression,
    string Ipa,
    string MeaningVi,
    string ExampleEn,
    string ExampleVi,
    string? UsageTipVi,
    CefrLevel CefrLevel);

public sealed record DailySpotlightDto(
    DailyWordIdiomDto WordOfTheDay,
    DailyWordIdiomDto IdiomOfTheDay);

public sealed record OfflineContentPackDto(
    string PackId,
    string Title,
    CefrLevel CefrLevel,
    int StoryCount,
    int DictionaryCount,
    long EstimatedBytes);

public sealed record OfflineContentPackPayloadDto(
    OfflineContentPackDto Metadata,
    IReadOnlyList<StoryReadingDetailDto> Stories,
    IReadOnlyList<DictionaryLookupDto> DictionaryEntries,
    DateTime DownloadedAtUtc);

public interface IRichContentService
{
    Task<IReadOnlyList<StoryReadingSummaryDto>> GetStoriesAsync(CefrLevel? level = null, CancellationToken ct = default);
    Task<Result<StoryReadingDetailDto>> GetStoryDetailAsync(Guid storyId, CancellationToken ct = default);
    Task<Result<DictionaryLookupDto>> LookupWordAsync(string word, CancellationToken ct = default);
    Task<DailySpotlightDto> GetDailySpotlightAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OfflineContentPackDto>> GetOfflinePacksAsync(CancellationToken ct = default);
    Task<Result<OfflineContentPackPayloadDto>> DownloadOfflinePackAsync(string packId, CancellationToken ct = default);
}
