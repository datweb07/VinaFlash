using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class AiTutorService : IAiTutorService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IAiTutor _provider;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IAgeGuard _ageGuard;

    public AiTutorService(
        AppDbContext db,
        IAiTutor provider,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IAgeGuard ageGuard)
    {
        _db = db;
        _provider = provider;
        _clock = clock;
        _audit = audit;
        _ageGuard = ageGuard;
    }

    public IReadOnlyList<AiTutorScenarioDto> GetScenarios()
        => AiTutorPolicyAndGuardEngine.GetScenarios();

    public async Task<AiTutorQuotaDto> GetQuotaAsync(Guid userId, CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var usage = await _db.AiTutorUsageLogs.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId && u.UsageDateUtc == today, ct);

        int used = usage?.TurnsUsed ?? 0;
        int remaining = Math.Max(0, flags.DailyTurnLimit - used);
        bool restricted = await _ageGuard.IsRestrictedAsync(userId, ct);
        bool available = AiTutorPolicyAndGuardEngine.IsTutorAvailable(flags.IsEnabled, flags.IsEmergencyDisabled);

        string notice = restricted
            ? AgeGuard.Message
            : !available
            ? (flags.IsEmergencyDisabled
                ? "AI Gia sư đang tạm dừng khẩn cấp để bảo trì an toàn."
                : "AI Gia sư hiện đang TẮT theo cấu hình hệ thống (feature flag).")
            : remaining == 0
                ? "Bạn đã dùng hết lượt AI Gia sư hôm nay. Quay lại vào ngày mai nhé!"
                : $"Còn {remaining}/{flags.DailyTurnLimit} lượt hội thoại AI hôm nay.";

        return new AiTutorQuotaDto(
            IsFeatureEnabled: flags.IsEnabled && !restricted,
            IsEmergencyDisabled: flags.IsEmergencyDisabled,
            DailyTurnLimit: flags.DailyTurnLimit,
            TurnsUsedToday: used,
            TurnsRemainingToday: remaining,
            EstimatedCostTodayUsd: usage?.TotalEstimatedCostUsd ?? 0m,
            ProviderName: _provider.ProviderName,
            NoticeVi: notice);
    }

    public async Task<Result<AiTutorSessionDto>> StartSessionAsync(
        Guid userId,
        StartAiTutorSessionRequest request,
        CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        if (!AiTutorPolicyAndGuardEngine.IsTutorAvailable(flags.IsEnabled, flags.IsEmergencyDisabled))
        {
            return Result<AiTutorSessionDto>.Failure(
                "AI_TUTOR_DISABLED",
                flags.IsEmergencyDisabled
                    ? "AI Gia sư đang tạm dừng khẩn cấp bởi quản trị viên."
                    : "Tính năng AI Gia sư hiện chưa được bật.");
        }

        var scenario = AiTutorPolicyAndGuardEngine.FindScenario(request.ScenarioCode);
        if (scenario is null)
        {
            return Result<AiTutorSessionDto>.Failure("INVALID_SCENARIO", "Không tìm thấy tình huống hội thoại.");
        }

        var now = _clock.UtcNow;
        var level = AiTutorPolicyAndGuardEngine.NormalizeCefrLevel(request.CefrLevel, scenario.DefaultCefrLevel);

        var session = new AiTutorSession
        {
            UserId = userId,
            ScenarioCode = scenario.Code,
            ScenarioTitle = scenario.Title,
            PersonaName = scenario.PersonaName,
            CefrLevel = level,
            Status = AiTutorSessionStatus.Active,
            TurnCount = 0,
            EstimatedCostUsd = 0m,
            CreatedAt = now,
            UpdatedAt = now
        };

        var openingMessage = new AiTutorMessage
        {
            SessionId = session.Id,
            Role = AiTutorRole.Assistant,
            Content = scenario.OpeningLineEn,
            ProviderName = _provider.ProviderName,
            CreatedAt = now,
            UpdatedAt = now
        };

        session.Messages.Add(openingMessage);
        _db.AiTutorSessions.Add(session);
        _db.AiTutorMessages.Add(openingMessage);
        await _db.SaveChangesAsync(ct);

        return Result<AiTutorSessionDto>.Success(MapSession(session));
    }

    public async Task<Result<AiTutorSessionDto>> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default)
    {
        var session = await _db.AiTutorSessions
            .Include(s => s.Messages.OrderBy(m => m.CreatedAt))
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return Result<AiTutorSessionDto>.Failure("SESSION_NOT_FOUND", "Không tìm thấy phiên hội thoại.");
        }

        return Result<AiTutorSessionDto>.Success(MapSession(session));
    }

    public async Task<Result<AiTutorTurnResponse>> SendMessageAsync(
        Guid userId,
        Guid sessionId,
        SendAiTutorMessageRequest request,
        CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        if (!AiTutorPolicyAndGuardEngine.IsTutorAvailable(flags.IsEnabled, flags.IsEmergencyDisabled))
        {
            return Result<AiTutorTurnResponse>.Failure(
                "AI_TUTOR_DISABLED",
                flags.IsEmergencyDisabled
                    ? "AI Gia sư đang tạm dừng khẩn cấp bởi quản trị viên."
                    : "Tính năng AI Gia sư hiện chưa được bật.");
        }

        var session = await _db.AiTutorSessions
            .Include(s => s.Messages.OrderBy(m => m.CreatedAt))
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return Result<AiTutorTurnResponse>.Failure("SESSION_NOT_FOUND", "Không tìm thấy phiên hội thoại.");
        }

        // 1. Idempotency: nếu client gửi lại cùng key đã xử lý, trả lại kết quả cũ và không trừ lượt lần 2
        if (!string.IsNullOrWhiteSpace(request.ClientIdempotencyKey))
        {
            var existingUserMsg = session.Messages.FirstOrDefault(m =>
                m.Role == AiTutorRole.User &&
                string.Equals(m.ClientIdempotencyKey, request.ClientIdempotencyKey, StringComparison.Ordinal));
            if (existingUserMsg is not null)
            {
                var existingReply = session.Messages
                    .FirstOrDefault(m => m.Role == AiTutorRole.Assistant && m.CreatedAt >= existingUserMsg.CreatedAt);
                if (existingReply is not null)
                {
                    var existingCorrection = DeserializeCorrection(existingReply.GentleCorrectionJson);
                    var existingDrill = existingCorrection is not null
                        ? AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(existingCorrection)
                        : null;
                    var currentQuota = await GetQuotaAsync(userId, ct);
                    return Result<AiTutorTurnResponse>.Success(new AiTutorTurnResponse(
                        MapSession(session),
                        MapMessage(existingUserMsg),
                        MapMessage(existingReply),
                        existingCorrection,
                        existingDrill,
                        currentQuota));
                }
            }
        }

        // 2. Kiểm duyệt đầu vào TRƯỚC khi kiểm tra provider (không gửi PII/độc hại ra ngoài, không trừ lượt)
        var inputCheck = AiTutorPolicyAndGuardEngine.ModerateInput(request.Message);
        if (inputCheck.Outcome != AiModerationOutcome.Allowed)
        {
            return Result<AiTutorTurnResponse>.Failure(
                inputCheck.Outcome == AiModerationOutcome.BlockedSensitivePii ? "MODERATION_PII_BLOCKED" : "MODERATION_INPUT_BLOCKED",
                inputCheck.ReasonVi ?? "Nội dung không phù hợp.");
        }

        // 3. Kiểm tra hạn mức lượt dùng/ngày của người dùng + trần chi phí toàn hệ thống
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var userUsage = await _db.AiTutorUsageLogs
            .FirstOrDefaultAsync(u => u.UserId == userId && u.UsageDateUtc == today, ct);

        if (userUsage is not null && userUsage.TurnsUsed >= flags.DailyTurnLimit)
        {
            return Result<AiTutorTurnResponse>.Failure(
                "AI_DAILY_QUOTA_EXCEEDED",
                $"Bạn đã dùng hết {flags.DailyTurnLimit} lượt AI Gia sư hôm nay. Hãy quay lại vào ngày mai nhé!");
        }

        var todayCosts = await _db.AiTutorUsageLogs.AsNoTracking()
            .Where(u => u.UsageDateUtc == today)
            .Select(u => u.TotalEstimatedCostUsd)
            .ToListAsync(ct);
        var globalCostToday = todayCosts.Sum();

        if (globalCostToday >= flags.DailyGlobalCostCapUsd)
        {
            return Result<AiTutorTurnResponse>.Failure(
                "AI_GLOBAL_BUDGET_CAP",
                "Hệ thống AI Gia sư đã chạm ngân sách an toàn trong ngày. Vui lòng thử lại vào ngày mai.");
        }

        var scenario = AiTutorPolicyAndGuardEngine.FindScenario(session.ScenarioCode)
            ?? AiTutorPolicyAndGuardEngine.GetScenarios()[0];

        var systemPrompt = AiTutorPolicyAndGuardEngine.BuildSafeSystemPrompt(scenario, session.CefrLevel);
        var history = session.Messages
            .OrderBy(m => m.CreatedAt)
            .TakeLast(10)
            .Select(m => new AiTutorConversationTurn(m.Role, m.Content))
            .ToList();

        // 4. Gọi nhà cung cấp AI (nếu lỗi mạng/timeout -> trả lỗi thân thiện, không trừ lượt)
        var providerRes = await _provider.GenerateReplyAsync(
            new AiTutorProviderRequest(systemPrompt, scenario, session.CefrLevel, history, inputCheck.SanitizedText),
            ct);

        if (!providerRes.IsSuccess)
        {
            return Result<AiTutorTurnResponse>.Failure(
                providerRes.ErrorCode ?? "AI_PROVIDER_ERROR",
                providerRes.ErrorMessage ?? "Dịch vụ AI tạm thời gián đoạn. Lượt của bạn chưa bị trừ.");
        }

        // 5. Kiểm duyệt đầu ra trước khi lưu & hiển thị
        var outputCheck = AiTutorPolicyAndGuardEngine.ModerateOutput(providerRes.ReplyEn);
        var costUsd = AiTutorPolicyAndGuardEngine.EstimateCostUsd(
            providerRes.PromptTokens, providerRes.CompletionTokens, providerRes.ProviderName);

        var now = _clock.UtcNow;
        var userMsg = new AiTutorMessage
        {
            SessionId = session.Id,
            Role = AiTutorRole.User,
            Content = inputCheck.SanitizedText,
            UsedVoiceInput = request.UsedVoiceInput,
            ProviderName = providerRes.ProviderName,
            ClientIdempotencyKey = request.ClientIdempotencyKey,
            CreatedAt = now,
            UpdatedAt = now
        };

        var assistantMsg = new AiTutorMessage
        {
            SessionId = session.Id,
            Role = AiTutorRole.Assistant,
            Content = outputCheck.SanitizedText,
            GentleCorrectionJson = providerRes.GentleCorrection is null
                ? null
                : JsonSerializer.Serialize(providerRes.GentleCorrection, JsonOpts),
            PromptTokens = providerRes.PromptTokens,
            CompletionTokens = providerRes.CompletionTokens,
            EstimatedCostUsd = costUsd,
            ProviderName = providerRes.ProviderName,
            CreatedAt = now.AddMilliseconds(10),
            UpdatedAt = now.AddMilliseconds(10)
        };

        _db.AiTutorMessages.Add(userMsg);
        _db.AiTutorMessages.Add(assistantMsg);
        session.Messages.Add(userMsg);
        session.Messages.Add(assistantMsg);
        session.TurnCount += 1;
        session.EstimatedCostUsd += costUsd;
        session.MarkUpdated(now);

        if (userUsage is null)
        {
            userUsage = new AiTutorUsageLog
            {
                UserId = userId,
                UsageDateUtc = today,
                TurnsUsed = 1,
                TotalPromptTokens = providerRes.PromptTokens,
                TotalCompletionTokens = providerRes.CompletionTokens,
                TotalEstimatedCostUsd = costUsd,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.AiTutorUsageLogs.Add(userUsage);
        }
        else
        {
            userUsage.TurnsUsed += 1;
            userUsage.TotalPromptTokens += providerRes.PromptTokens;
            userUsage.TotalCompletionTokens += providerRes.CompletionTokens;
            userUsage.TotalEstimatedCostUsd += costUsd;
            userUsage.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);

        var drill = providerRes.GentleCorrection is not null
            ? AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(providerRes.GentleCorrection)
            : null;
        var quota = await GetQuotaAsync(userId, ct);

        return Result<AiTutorTurnResponse>.Success(new AiTutorTurnResponse(
            MapSession(session),
            MapMessage(userMsg),
            MapMessage(assistantMsg),
            providerRes.GentleCorrection,
            drill,
            quota));
    }

    public async Task<Result<AiTutorPracticeDrillDto>> GeneratePracticeFromSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken ct = default)
    {
        var session = await _db.AiTutorSessions
            .Include(s => s.Messages.OrderByDescending(m => m.CreatedAt))
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);

        if (session is null)
        {
            return Result<AiTutorPracticeDrillDto>.Failure("SESSION_NOT_FOUND", "Không tìm thấy phiên hội thoại.");
        }

        var latestCorrectionMsg = session.Messages
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.GentleCorrectionJson));

        var correction = latestCorrectionMsg is not null
            ? DeserializeCorrection(latestCorrectionMsg.GentleCorrectionJson)
            : null;

        if (correction is null)
        {
            return Result<AiTutorPracticeDrillDto>.Failure(
                "NO_MISTAKES_FOUND",
                "Phiên hội thoại này chưa có lỗi nào cần ôn lại. Bạn đang làm rất tốt!");
        }

        var drill = AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(correction);
        return Result<AiTutorPracticeDrillDto>.Success(drill);
    }

    public async Task<AiTutorAdminCostSummaryDto> GetAdminCostSummaryAsync(CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var logs = await _db.AiTutorUsageLogs.AsNoTracking()
            .Where(u => u.UsageDateUtc == today)
            .ToListAsync(ct);

        return new AiTutorAdminCostSummaryDto(
            DateUtc: today,
            IsFeatureEnabled: flags.IsEnabled,
            IsEmergencyDisabled: flags.IsEmergencyDisabled,
            DailyTurnLimitPerUser: flags.DailyTurnLimit,
            DailyGlobalCostCapUsd: flags.DailyGlobalCostCapUsd,
            TotalTurnsToday: logs.Sum(x => x.TurnsUsed),
            ActiveUsersToday: logs.Count,
            TotalTokensToday: logs.Sum(x => x.TotalPromptTokens + x.TotalCompletionTokens),
            TotalEstimatedCostTodayUsd: logs.Sum(x => x.TotalEstimatedCostUsd));
    }

    public async Task<Result<bool>> SetEmergencyKillSwitchAsync(
        Guid adminUserId,
        bool emergencyDisabled,
        string reason,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<bool>.Failure("REASON_REQUIRED", "Bắt buộc nhập lý do khi bật/tắt công tắc khẩn cấp AI Gia sư.");
        }

        var now = _clock.UtcNow;
        var setting = await _db.AppSettings
            .FirstOrDefaultAsync(s => s.Key == AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, ct);

        if (setting is null)
        {
            _db.AppSettings.Add(new AppSetting
            {
                Key = AiTutorPolicyAndGuardEngine.EmergencyDisabledKey,
                ValueJson = emergencyDisabled ? "true" : "false",
                Description = "Công tắc tắt khẩn cấp AI Gia sư từ Admin.",
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            setting.ValueJson = emergencyDisabled ? "true" : "false";
            setting.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            adminUserId,
            "AI_TUTOR_EMERGENCY_TOGGLE",
            "AppSetting",
            AiTutorPolicyAndGuardEngine.EmergencyDisabledKey,
            new { emergencyDisabled, reason = reason.Trim() },
            null,
            ct);

        return Result<bool>.Success(emergencyDisabled);
    }

    private sealed record AiTutorFlags(
        bool IsEnabled,
        bool IsEmergencyDisabled,
        int DailyTurnLimit,
        decimal DailyGlobalCostCapUsd);

    private async Task<AiTutorFlags> ReadFlagsAsync(CancellationToken ct)
    {
        var keys = new[]
        {
            AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey,
            AiTutorPolicyAndGuardEngine.EmergencyDisabledKey,
            AiTutorPolicyAndGuardEngine.DailyTurnLimitKey,
            AiTutorPolicyAndGuardEngine.DailyGlobalCostCapUsdKey
        };

        var settings = await _db.AppSettings.AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.ValueJson.Trim().Trim('"'), StringComparer.OrdinalIgnoreCase, ct);

        bool enabled = settings.TryGetValue(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, out var enVal) &&
                       string.Equals(enVal, "true", StringComparison.OrdinalIgnoreCase);

        bool emergencyDisabled = settings.TryGetValue(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, out var emVal) &&
                                 string.Equals(emVal, "true", StringComparison.OrdinalIgnoreCase);

        int dailyTurnLimit = AiTutorPolicyAndGuardEngine.DefaultDailyTurnLimit;
        if (settings.TryGetValue(AiTutorPolicyAndGuardEngine.DailyTurnLimitKey, out var limitVal) &&
            int.TryParse(limitVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLimit) &&
            parsedLimit > 0)
        {
            dailyTurnLimit = Math.Clamp(parsedLimit, 1, 100);
        }

        decimal costCap = AiTutorPolicyAndGuardEngine.DefaultDailyGlobalCostCapUsd;
        if (settings.TryGetValue(AiTutorPolicyAndGuardEngine.DailyGlobalCostCapUsdKey, out var capVal) &&
            decimal.TryParse(capVal, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCap) &&
            parsedCap > 0)
        {
            costCap = parsedCap;
        }

        return new AiTutorFlags(enabled, emergencyDisabled, dailyTurnLimit, costCap);
    }

    private static AiTutorSessionDto MapSession(AiTutorSession s) =>
        new(
            s.Id,
            s.ScenarioCode,
            s.ScenarioTitle,
            s.PersonaName,
            s.CefrLevel,
            s.Status,
            s.TurnCount,
            s.EstimatedCostUsd,
            s.CreatedAt,
            s.Messages.OrderBy(m => m.CreatedAt).Select(MapMessage).ToList());

    private static AiTutorMessageDto MapMessage(AiTutorMessage m) =>
        new(
            m.Id,
            m.Role,
            m.Content,
            DeserializeCorrection(m.GentleCorrectionJson),
            m.UsedVoiceInput,
            m.CreatedAt);

    private static AiTutorCorrectionDto? DeserializeCorrection(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<AiTutorCorrectionDto>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }
}
