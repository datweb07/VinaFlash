using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

public sealed record AssessSpeakingRequest(
    string TargetSentence,
    string RecognizedTranscript,
    IReadOnlyList<string>? AcceptedVariants = null,
    double PassScoreThreshold = 70.0,
    bool UseCloudProvider = false,
    bool HasAudioConsent = false);

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SpeakingController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPronunciationAssessor _assessor;
    private readonly IMemoryCache _cache;
    private readonly IDateTimeProvider _clock;
    private readonly IFeatureService _features;

    public SpeakingController(
        AppDbContext db,
        IPronunciationAssessor assessor,
        IMemoryCache cache,
        IDateTimeProvider clock,
        IFeatureService features)
    {
        _db = db;
        _assessor = assessor;
        _cache = cache;
        _clock = clock;
        _features = features;
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(SpeakingFeatureSettings), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
    {
        var settings = await LoadSettingsAsync(ct);
        return Ok(settings);
    }

    [HttpPost("assess")]
    [EnableRateLimiting("speaking-assess")]
    [ProducesResponseType(typeof(PronunciationAssessmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Assess([FromBody] AssessSpeakingRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.TargetSentence) || request.TargetSentence.Length > 300)
        {
            return Problem(
                title: "INVALID_TARGET_SENTENCE",
                detail: "Câu luyện nói mục tiêu không hợp lệ (1 - 300 ký tự).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.UseCloudProvider)
        {
            if (await RequiresUnrestrictedBehaviorAttribute.CheckAsync(HttpContext, RestrictedBehavior.Ai) is { } restriction) return restriction;
            var settings = await LoadSettingsAsync(ct);
            if (!settings.CloudPronunciationEnabled && await _features.IsManagedAsync(FeatureCodes.AiSpeaking, ct))
            {
                return Problem(title: FeatureService.ErrorCode, detail: FeatureService.OffMessage(FeatureCodes.AiSpeaking), statusCode: StatusCodes.Status403Forbidden);
            }

            if (!settings.CloudPronunciationEnabled)
            {
                return Problem(
                    title: "CLOUD_SPEAKING_DISABLED",
                    detail: "Chấm phát âm đám mây hiện đang tắt. Hãy sử dụng chế độ chấm phát âm trên thiết bị.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            if (!request.HasAudioConsent)
            {
                return Problem(
                    title: "AUDIO_CONSENT_REQUIRED",
                    detail: "Bạn cần đồng ý rõ ràng trước khi gửi giọng nói của bạn đi.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var userId = User.GetUserId();
            var todayKey = DateOnly.FromDateTime(_clock.UtcNow.AddHours(7)).ToString("yyyyMMdd");
            var quotaCacheKey = $"speaking_cloud_quota:{userId:N}:{todayKey}";
            int usedToday = _cache.GetOrCreate(quotaCacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(26);
                return 0;
            });

            if (usedToday >= settings.CloudDailyLimitPerUser)
            {
                return Problem(
                    title: "DAILY_SPEAKING_QUOTA_EXCEEDED",
                    detail: $"Bạn đã dùng hết hạn mức {settings.CloudDailyLimitPerUser} lượt chấm phát âm đám mây hôm nay.",
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            _cache.Set(quotaCacheKey, usedToday + 1, TimeSpan.FromHours(26));
        }

        double safeThreshold = Math.Clamp(request.PassScoreThreshold, 30.0, 100.0);
        var result = await _assessor.AssessAsync(
            request.TargetSentence,
            request.RecognizedTranscript ?? string.Empty,
            request.AcceptedVariants,
            safeThreshold,
            audioBytes: default,
            ct);

        return Ok(result);
    }

    private async Task<SpeakingFeatureSettings> LoadSettingsAsync(CancellationToken ct)
    {
        var raw = await _db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == SpeakingFeatureSettings.AppSettingKey)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);

        return SpeakingFeatureSettings.FromJsonOrDefault(raw) with
        {
            CloudPronunciationEnabled = await _features.IsOnAsync(FeatureCodes.AiSpeaking, User.GetUserId(), ct)
        };
    }
}
