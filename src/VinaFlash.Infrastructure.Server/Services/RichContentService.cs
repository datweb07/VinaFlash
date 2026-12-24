using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class RichContentService : IRichContentService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public RichContentService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<IReadOnlyList<StoryReadingSummaryDto>> GetStoriesAsync(CefrLevel? level = null, CancellationToken ct = default)
    {
        IQueryable<StoryReading> query = _db.StoryReadings.AsNoTracking().Where(s => s.IsPublished);
        if (level.HasValue) query = query.Where(s => s.CefrLevel == level.Value);

        var rows = await query.OrderBy(s => s.CefrLevel).ThenBy(s => s.Title).ToListAsync(ct);
        return rows.Select(ToSummary).ToList();
    }

    public async Task<Result<StoryReadingDetailDto>> GetStoryDetailAsync(Guid storyId, CancellationToken ct = default)
    {
        var story = await _db.StoryReadings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == storyId && s.IsPublished, ct);

        if (story is null)
        {
            return Result<StoryReadingDetailDto>.Failure("STORY_NOT_FOUND", "Không tìm thấy bài đọc/hội thoại.");
        }

        var allDict = await LoadDictionaryMapAsync(ct);
        return Result<StoryReadingDetailDto>.Success(BuildStoryDetail(story, allDict));
    }

    public async Task<Result<DictionaryLookupDto>> LookupWordAsync(string word, CancellationToken ct = default)
    {
        var allDict = await LoadDictionaryMapAsync(ct);
        var match = TapToTranslateTokenizer.LookupWord(word, allDict);
        if (match is null)
        {
            return Result<DictionaryLookupDto>.Failure("WORD_NOT_FOUND", $"Chưa có mục từ điển cho '{word}'.");
        }

        return Result<DictionaryLookupDto>.Success(match);
    }

    public async Task<DailySpotlightDto> GetDailySpotlightAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var all = await _db.DailyWordIdioms.AsNoTracking().OrderBy(d => d.FeatureDate).ToListAsync(ct);

        var words = all.Where(d => !d.IsIdiom).ToList();
        var idioms = all.Where(d => d.IsIdiom).ToList();

        var word = words.FirstOrDefault(w => w.FeatureDate == today)
            ?? (words.Count > 0 ? words[today.DayOfYear % words.Count] : FallbackWord(today, false));

        var idiom = idioms.FirstOrDefault(i => i.FeatureDate == today)
            ?? (idioms.Count > 0 ? idioms[today.DayOfYear % idioms.Count] : FallbackWord(today, true));

        return new DailySpotlightDto(ToDailyDto(word), ToDailyDto(idiom));
    }

    public async Task<IReadOnlyList<OfflineContentPackDto>> GetOfflinePacksAsync(CancellationToken ct = default)
    {
        var stories = await _db.StoryReadings.AsNoTracking().Where(s => s.IsPublished).ToListAsync(ct);
        var dictEntries = await _db.DictionaryEntries.AsNoTracking().ToListAsync(ct);

        var packs = new List<OfflineContentPackDto>();
        foreach (var level in new[] { CefrLevel.A1, CefrLevel.A2 })
        {
            var levelStories = stories.Where(s => s.CefrLevel == level).ToList();
            var levelDict = dictEntries.Where(d => d.CefrLevel <= level).ToList();
            if (levelStories.Count == 0) continue;

            long totalBytes = levelStories.Sum(s => s.EstimatedBytes) + levelDict.Count * 600L;
            packs.Add(new OfflineContentPackDto(
                PackId: $"pack_{level.ToString().ToLowerInvariant()}",
                Title: level == CefrLevel.A1 ? "Gói ngoại tuyến A1 – Khởi đầu" : "Gói ngoại tuyến A2 – Giao tiếp & Công sở",
                CefrLevel: level,
                StoryCount: levelStories.Count,
                DictionaryCount: levelDict.Count,
                EstimatedBytes: totalBytes));
        }

        return packs;
    }

    public async Task<Result<OfflineContentPackPayloadDto>> DownloadOfflinePackAsync(string packId, CancellationToken ct = default)
    {
        CefrLevel? level = packId?.Trim().ToLowerInvariant() switch
        {
            "pack_a1" => CefrLevel.A1,
            "pack_a2" => CefrLevel.A2,
            _ => null
        };

        if (!level.HasValue)
        {
            return Result<OfflineContentPackPayloadDto>.Failure("PACK_NOT_FOUND", "Không tìm thấy gói tải ngoại tuyến.");
        }

        var stories = await _db.StoryReadings.AsNoTracking()
            .Where(s => s.IsPublished && s.CefrLevel == level.Value)
            .OrderBy(s => s.Title)
            .ToListAsync(ct);

        var allDict = await LoadDictionaryMapAsync(ct);
        var packDict = allDict.Values.Where(d => d.CefrLevel <= level.Value).OrderBy(d => d.Word).ToList();
        var storyDetails = stories.Select(s => BuildStoryDetail(s, allDict)).ToList();

        long totalBytes = stories.Sum(s => s.EstimatedBytes) + packDict.Count * 600L;
        var metadata = new OfflineContentPackDto(
            PackId: packId!.Trim().ToLowerInvariant(),
            Title: level == CefrLevel.A1 ? "Gói ngoại tuyến A1 – Khởi đầu" : "Gói ngoại tuyến A2 – Giao tiếp & Công sở",
            CefrLevel: level.Value,
            StoryCount: storyDetails.Count,
            DictionaryCount: packDict.Count,
            EstimatedBytes: totalBytes);

        return Result<OfflineContentPackPayloadDto>.Success(new OfflineContentPackPayloadDto(
            Metadata: metadata,
            Stories: storyDetails,
            DictionaryEntries: packDict,
            DownloadedAtUtc: _clock.UtcNow));
    }

    private async Task<Dictionary<string, DictionaryLookupDto>> LoadDictionaryMapAsync(CancellationToken ct)
    {
        var rows = await _db.DictionaryEntries.AsNoTracking().ToListAsync(ct);
        return rows.ToDictionary(
            d => d.Word.ToLowerInvariant(),
            d => new DictionaryLookupDto(d.Word, d.Ipa, d.PartOfSpeech, d.MeaningVi, d.ExampleEn, d.ExampleVi, d.CefrLevel),
            StringComparer.OrdinalIgnoreCase);
    }

    private static StoryReadingDetailDto BuildStoryDetail(StoryReading story, Dictionary<string, DictionaryLookupDto> allDict)
    {
        var lines = ParseJsonList<StoryLineDto>(story.LinesJson);
        var questions = ParseJsonList<StoryQuestionDto>(story.QuestionsJson);

        var inlineDict = new Dictionary<string, DictionaryLookupDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            foreach (var tok in TapToTranslateTokenizer.TokenizeSentence(line.TextEn))
            {
                if (!tok.IsWord) continue;
                var hit = TapToTranslateTokenizer.LookupWord(tok.LookupKey, allDict);
                if (hit is not null) inlineDict[hit.Word] = hit;
            }
        }

        return new StoryReadingDetailDto(ToSummary(story), lines, questions, inlineDict.Values.OrderBy(d => d.Word).ToList());
    }

    private static StoryReadingSummaryDto ToSummary(StoryReading s) => new(
        s.Id, s.Slug, s.Title, s.Subtitle, s.CefrLevel, s.Topic, s.IsDialogue, s.EstimatedMinutes, s.EstimatedBytes);

    private static DailyWordIdiomDto ToDailyDto(DailyWordIdiom d) => new(
        d.Id, d.FeatureDate, d.IsIdiom, d.Expression, d.Ipa, d.MeaningVi, d.ExampleEn, d.ExampleVi, d.UsageTipVi, d.CefrLevel);

    private static DailyWordIdiom FallbackWord(DateOnly date, bool isIdiom) => isIdiom
        ? new() { FeatureDate = date, IsIdiom = true, Expression = "break the ice", Ipa = "/breɪk ði aɪs/", MeaningVi = "phá vỡ sự ngượng ngùng", ExampleEn = "A smile helps break the ice.", ExampleVi = "Một nụ cười giúp phá vỡ sự ngượng ngùng.", CefrLevel = CefrLevel.B1 }
        : new() { FeatureDate = date, IsIdiom = false, Expression = "practice", Ipa = "/ˈpræktɪs/", MeaningVi = "luyện tập", ExampleEn = "Practice makes progress.", ExampleVi = "Luyện tập tạo nên sự tiến bộ.", CefrLevel = CefrLevel.A1 };

    private static List<T> ParseJsonList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<List<T>>(json) ?? new(); }
        catch { return new(); }
    }
}
