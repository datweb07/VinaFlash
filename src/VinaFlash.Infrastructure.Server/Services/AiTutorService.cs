using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Application.Learner;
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
    private readonly IEntitlementService _entitlements;
    private readonly IFeatureService _features;

    public AiTutorService(
        AppDbContext db,
        IAiTutor provider,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IAgeGuard ageGuard,
        IEntitlementService entitlements,
        IFeatureService features)
    {
        _db = db;
        _provider = provider;
        _clock = clock;
        _audit = audit;
        _ageGuard = ageGuard;
        _entitlements = entitlements;
        _features = features;
    }

    public IReadOnlyList<AiTutorScenarioDto> GetScenarios()
        => AiTutorPolicyAndGuardEngine.GetScenarios();

    /// <param name="Limit">Số lượt mỗi ngày.</param>
    /// <param name="Everything">Được gọi thoại, hỏi giải thích và mở bao nhiêu cuộc trò chuyện cũng được.</param>
    /// <param name="FreeSessions">Khi không có trọn quyền: số cuộc trò chuyện thử trong 7 ngày.</param>
    private sealed record Access(int Limit, bool Everything, int FreeSessions);

    /// <summary>Chưa bán Max thì AI mở cho mọi người như trước giờ. Bán rồi thì người chưa mua được thử vài cuộc mỗi tuần.</summary>
    private async Task<Access> AccessAsync(Guid userId, AiTutorFlags flags, CancellationToken ct)
    {
        var rights = await _entitlements.GetAsync(userId, ct);
        if (rights.AiChat) return new Access(Math.Max(rights.AiTurnsPerDay, flags.DailyTurnLimit), true, 0);
        var rules = await _entitlements.GetRulesAsync(ct);
        return new Access(flags.DailyTurnLimit, !rules.SellMax, rules.FreeAiSessionsPerWeek);
    }

    /// <param name="current">Cuộc đang nói. Cuộc thử đã bắt đầu thì được nói tiếp trong ngày.</param>
    private async Task<bool> CanChatAsync(Guid userId, Access access, AiTutorSession? current, CancellationToken ct)
    {
        if (access.Everything) return true;
        var now = _clock.UtcNow;
        if (current is { TurnCount: > 0 }) return current.CreatedAt > now.AddDays(-1);
        var since = now.AddDays(-7);
        return await _db.AiTutorSessions.CountAsync(s => s.UserId == userId && s.CreatedAt > since && s.TurnCount > 0, ct) < access.FreeSessions;
    }

    private const string ConsentRequired = "AI_CONSENT_REQUIRED";
    private const string ConsentMessage = "Cần bạn đồng ý trước khi gửi câu chữ cho dịch vụ AI. Bật trong Cài đặt, mục Quyền riêng tư.";

    /// <summary>Chính sách quyền riêng tư hứa chỉ gửi cho nhà cung cấp AI khi người học đã đồng ý.</summary>
    private Task<bool> HasConsentAsync(Guid userId, CancellationToken ct) =>
        _db.UserPrivacyCompliances.AsNoTracking().AnyAsync(c => c.UserId == userId && c.AiTutorConsentGranted, ct);

    /// <summary>
    /// Vì sao người này không dùng được AI lúc này, hoặc null. Dừng khẩn cấp và "chưa ai từng bật" giữ mã cũ,
    /// vì app đang dùng tự ẩn gia sư ở hai trường hợp đó.
    /// </summary>
    private async Task<(string Code, string Message)?> BlockedAsync(Guid userId, AiTutorFlags flags, bool explaining, CancellationToken ct)
    {
        if (flags.IsEmergencyDisabled) return ("AI_TUTOR_DISABLED", "AI Gia sư đang tạm dừng khẩn cấp bởi quản trị viên.");
        if (!await _features.IsOnAsync(FeatureCodes.AiTutor, userId, ct))
        {
            return await _features.IsManagedAsync(FeatureCodes.AiTutor, ct)
                ? (FeatureService.ErrorCode, FeatureService.OffMessage(FeatureCodes.AiTutor))
                : ("AI_TUTOR_DISABLED", "Tính năng AI Gia sư hiện chưa được bật.");
        }
        return explaining && !await _features.IsOnAsync(FeatureCodes.AiExplain, userId, ct)
            ? (FeatureService.ErrorCode, FeatureService.OffMessage(FeatureCodes.AiExplain))
            : null;
    }

    private const string PlanRequired = "AI_PLAN_REQUIRED";
    private const string PlanMessage = "Bạn đã dùng cuộc trò chuyện thử của tuần này. Tuần sau lại có, hoặc xem gói Max để nói chuyện mỗi ngày.";

    public async Task<AiTutorQuotaDto> GetQuotaAsync(Guid userId, CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var usage = await _db.AiTutorUsageLogs.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId && u.UsageDateUtc == today, ct);

        var access = await AccessAsync(userId, flags, ct);
        bool canChat = await CanChatAsync(userId, access, null, ct);
        int used = usage?.TurnsUsed ?? 0;
        int remaining = Math.Max(0, access.Limit - used);
        bool restricted = await _ageGuard.IsRestrictedAsync(userId, ct);
        bool open = await _features.IsOnAsync(FeatureCodes.AiTutor, userId, ct);
        bool available = open && !flags.IsEmergencyDisabled;

        string notice = restricted
            ? AgeGuard.Message
            : !available
            ? (flags.IsEmergencyDisabled
                ? "AI Gia sư đang tạm dừng khẩn cấp để bảo trì an toàn."
                : "AI Gia sư hiện đang TẮT.")
            : remaining == 0
                ? "Bạn đã dùng hết lượt AI Gia sư hôm nay. Quay lại vào ngày mai nhé!"
                : !canChat ? PlanMessage : $"Còn {remaining}/{access.Limit} lượt hội thoại AI hôm nay.";

        return new AiTutorQuotaDto(
            IsFeatureEnabled: (open || flags.IsEmergencyDisabled && flags.IsEnabled) && !restricted,
            IsEmergencyDisabled: flags.IsEmergencyDisabled,
            DailyTurnLimit: access.Limit,
            TurnsUsedToday: used,
            TurnsRemainingToday: remaining,
            EstimatedCostTodayUsd: usage?.TotalEstimatedCostUsd ?? 0m,
            ProviderName: _provider.ProviderName,
            NoticeVi: notice,
            CanChat: canChat,
            CanCall: access.Everything,
            CanExplain: access.Everything && available && await _features.IsOnAsync(FeatureCodes.AiExplain, userId, ct));
    }

    public async Task<Result<AiTutorSessionDto>> StartSessionAsync(
        Guid userId,
        StartAiTutorSessionRequest request,
        CancellationToken ct = default)
    {
        var flags = await ReadFlagsAsync(ct);
        if (await BlockedAsync(userId, flags, false, ct) is { } blocked) return Result<AiTutorSessionDto>.Failure(blocked.Code, blocked.Message);

        if (!await HasConsentAsync(userId, ct)) return Result<AiTutorSessionDto>.Failure(ConsentRequired, ConsentMessage);

        var scenario = AiTutorPolicyAndGuardEngine.FindScenario(request.ScenarioCode);
        if (scenario is null)
        {
            return Result<AiTutorSessionDto>.Failure("INVALID_SCENARIO", "Không tìm thấy tình huống hội thoại.");
        }

        if (!await CanChatAsync(userId, await AccessAsync(userId, flags, ct), null, ct))
        {
            return Result<AiTutorSessionDto>.Failure(PlanRequired, PlanMessage);
        }

        scenario = AiTutorPolicyAndGuardEngine.WithCharacter(scenario, Cast.Find(request.Character));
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
        if (await BlockedAsync(userId, flags, false, ct) is { } blocked) return Result<AiTutorTurnResponse>.Failure(blocked.Code, blocked.Message);

        if (!await HasConsentAsync(userId, ct)) return Result<AiTutorTurnResponse>.Failure(ConsentRequired, ConsentMessage);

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
                    var existingCorrection = ReadNotes(existingReply.GentleCorrectionJson)?.Correction;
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

        var access = await AccessAsync(userId, flags, ct);
        if (!await CanChatAsync(userId, access, session, ct))
        {
            return Result<AiTutorTurnResponse>.Failure(PlanRequired, PlanMessage);
        }

        if (await OverLimitAsync(userUsage, access, flags, today, ct) is { } over)
        {
            return Result<AiTutorTurnResponse>.Failure(over.Code, over.Message);
        }

        var member = Cast.All.FirstOrDefault(c => c.Name == session.PersonaName);
        var scenario = AiTutorPolicyAndGuardEngine.WithCharacter(
            AiTutorPolicyAndGuardEngine.FindScenario(session.ScenarioCode) ?? AiTutorPolicyAndGuardEngine.GetScenarios()[0], member);

        // Bí thì chen tiếng Việt: chỉ khi gõ, vì bộ nhận giọng không nghe được câu trộn
        bool mixed = !request.UsedVoiceInput && MixedText.HasVietnamese(inputCheck.SanitizedText) && await _features.IsOnAsync(LearnerFeatures.MixedChat, userId, ct);
        var systemPrompt = AiTutorPolicyAndGuardEngine.BuildSafeSystemPrompt(scenario, session.CefrLevel, member, mixed);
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
        var (spoken, notes) = AiTutorPolicyAndGuardEngine.Unpack(providerRes.ReplyEn);
        if (providerRes.GentleCorrection is { } fix)
        {
            notes = notes with { OriginalPhrase = fix.OriginalPhrase, SuggestedPhrase = fix.SuggestedPhrase, ExplanationVi = fix.ExplanationVi, GrammarTipVi = fix.GrammarTipVi };
        }

        var outputCheck = AiTutorPolicyAndGuardEngine.ModerateOutput(spoken);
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
            Content = outputCheck.SanitizedText.Length > 2000 ? outputCheck.SanitizedText[..2000] : outputCheck.SanitizedText,
            GentleCorrectionJson = notes.IsEmpty ? null : JsonSerializer.Serialize(notes, JsonOpts),
            PromptTokens = providerRes.PromptTokens,
            CompletionTokens = providerRes.CompletionTokens,
            EstimatedCostUsd = costUsd,
            ProviderName = providerRes.ProviderName,
            CreatedAt = now.AddMilliseconds(10),
            UpdatedAt = now.AddMilliseconds(10)
        };

        // EF tự nối hai tin vào session.Messages; thêm tay nữa là câu trả về bị lặp đôi
        _db.AiTutorMessages.Add(userMsg);
        _db.AiTutorMessages.Add(assistantMsg);
        session.TurnCount += 1;
        session.EstimatedCostUsd += costUsd;
        session.MarkUpdated(now);

        Charge(userId, userUsage, today, providerRes, costUsd, now);
        await _db.SaveChangesAsync(ct);

        var drill = !mixed && notes.Correction is { } correction ? AiTutorPolicyAndGuardEngine.BuildPracticeDrillFromCorrection(correction) : null;
        var quota = await GetQuotaAsync(userId, ct);

        return Result<AiTutorTurnResponse>.Success(new AiTutorTurnResponse(
            MapSession(session),
            MapMessage(userMsg),
            MapMessage(assistantMsg),
            notes.Correction,
            drill,
            quota));
    }

    /// <summary>Hết lượt của người này, hoặc cả hệ thống đã chạm ngân sách trong ngày.</summary>
    private async Task<(string Code, string Message)?> OverLimitAsync(AiTutorUsageLog? usage, Access access, AiTutorFlags flags, DateOnly today, CancellationToken ct)
    {
        if (usage is not null && usage.TurnsUsed >= access.Limit)
        {
            return ("AI_DAILY_QUOTA_EXCEEDED", $"Bạn đã dùng hết {access.Limit} lượt AI hôm nay. Mai lại có lượt mới nhé!");
        }

        var costs = await _db.AiTutorUsageLogs.AsNoTracking().Where(u => u.UsageDateUtc == today).Select(u => u.TotalEstimatedCostUsd).ToListAsync(ct);
        return costs.Sum() >= flags.DailyGlobalCostCapUsd ? ("AI_GLOBAL_BUDGET_CAP", "Hôm nay AI đã phục vụ hết khả năng. Bạn quay lại vào ngày mai nhé.") : null;
    }

    private void Charge(Guid userId, AiTutorUsageLog? usage, DateOnly today, AiTutorProviderResponse reply, decimal cost, DateTime now)
    {
        if (usage is null)
        {
            _db.AiTutorUsageLogs.Add(usage = new AiTutorUsageLog { UserId = userId, UsageDateUtc = today, CreatedAt = now });
        }

        usage.TurnsUsed += 1;
        usage.TotalPromptTokens += reply.PromptTokens;
        usage.TotalCompletionTokens += reply.CompletionTokens;
        usage.TotalEstimatedCostUsd += cost;
        usage.MarkUpdated(now);
    }

    public async Task<Result<AiExplanationDto>> ExplainAsync(Guid userId, AiExplainRequest request, CancellationToken ct = default)
    {
        static Result<AiExplanationDto> Fail(string code, string message) => Result<AiExplanationDto>.Failure(code, message);

        var flags = await ReadFlagsAsync(ct);
        if (await BlockedAsync(userId, flags, true, ct) is { } blocked) return Fail(blocked.Code, blocked.Message);
        if (!await HasConsentAsync(userId, ct)) return Fail(ConsentRequired, ConsentMessage);
        var access = await AccessAsync(userId, flags, ct);
        if (!access.Everything) return Fail(PlanRequired, "Giải thích cặn kẽ từng câu sai là quyền lợi của gói Max.");

        var exercise = await _db.Exercises.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == request.ExerciseId && e.Lesson!.Status == ContentStatus.Published, ct);
        if (exercise is null) return Fail("EXERCISE_NOT_FOUND", "Không tìm thấy câu này.");

        string answer = (request.Answer ?? string.Empty).Trim(), question = (request.Question ?? string.Empty).Trim();
        foreach (string text in new[] { answer, question }.Where(t => t.Length > 0))
        {
            var check = AiTutorPolicyAndGuardEngine.ModerateInput(text);
            if (check.Outcome != AiModerationOutcome.Allowed) return Fail("MODERATION_INPUT_BLOCKED", check.ReasonVi ?? "Nội dung không phù hợp.");
        }

        // Cùng một câu, cùng một kiểu sai thì cùng một lời giải: không gọi AI lại, không trừ lượt
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{exercise.Prompt}\n{exercise.PayloadJson}\n{answer.ToLowerInvariant()}")));
        var shared = await _db.AiExplanations.FirstOrDefaultAsync(e => e.ExerciseId == exercise.Id && e.ContentKey == key, ct);
        if (question.Length == 0 && shared is not null)
        {
            shared.Uses++;
            await _db.SaveChangesAsync(ct);
            return Result<AiExplanationDto>.Success(new AiExplanationDto(shared.TextVi, await GetQuotaAsync(userId, ct)));
        }

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var usage = await _db.AiTutorUsageLogs.FirstOrDefaultAsync(u => u.UserId == userId && u.UsageDateUtc == today, ct);
        if (await OverLimitAsync(usage, access, flags, today, ct) is { } over) return Fail(over.Code, over.Message);

        string payload = exercise.PayloadJson.Length > 1500 ? exercise.PayloadJson[..1500] : exercise.PayloadJson;
        string about = $"Exercise: {exercise.Prompt}\nExercise data: {payload}\nEditor's note: {exercise.Explanation}\nLearner's answer: {(answer.Length == 0 ? "(none)" : answer)}";
        AiTutorConversationTurn[] history = question.Length == 0 ? [] :
            [new(AiTutorRole.User, about), new(AiTutorRole.Assistant, shared?.TextVi ?? exercise.Explanation ?? "Bạn muốn hỏi thêm chỗ nào?")];
        var reply = await _provider.GenerateReplyAsync(new AiTutorProviderRequest(
            AiTutorPolicyAndGuardEngine.BuildExplainPrompt(), AiTutorPolicyAndGuardEngine.Explaining, "A2", history, question.Length == 0 ? about : question), ct);
        if (!reply.IsSuccess) return Fail(reply.ErrorCode ?? "AI_PROVIDER_ERROR", reply.ErrorMessage ?? "AI đang nghỉ một lát. Bạn thử lại sau nhé.");

        var now = _clock.UtcNow;
        Charge(userId, usage, today, reply, AiTutorPolicyAndGuardEngine.EstimateCostUsd(reply.PromptTokens, reply.CompletionTokens, reply.ProviderName), now);
        var output = AiTutorPolicyAndGuardEngine.ModerateOutput(reply.ReplyEn);
        string textVi = output.SanitizedText.Length > 2000 ? output.SanitizedText[..2000] : output.SanitizedText;
        await _db.SaveChangesAsync(ct);
        if (output.Outcome != AiModerationOutcome.Allowed) return Fail("AI_PROVIDER_ERROR", "AI chưa giải thích được câu này. Bạn xem lại đáp án nhé.");

        if (question.Length == 0)
        {
            var saved = new AiExplanation { ExerciseId = exercise.Id, ContentKey = key, TextVi = textVi, ProviderName = reply.ProviderName, Uses = 1, CreatedAt = now, UpdatedAt = now };
            _db.AiExplanations.Add(saved);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Người khác vừa hỏi đúng câu này: giữ bản của họ, người này vẫn đọc bản vừa soạn
                _db.Entry(saved).State = EntityState.Detached;
            }
        }

        return Result<AiExplanationDto>.Success(new AiExplanationDto(textVi, await GetQuotaAsync(userId, ct)));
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

        var correction = session.Messages.Select(m => ReadNotes(m.GentleCorrectionJson)?.Correction).FirstOrDefault(c => c is not null);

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
        if (reason is null || reason.Trim().Length < FeatureAdminService.MinReason)
        {
            return Result<bool>.Failure("REASON_REQUIRED", $"Bắt buộc nhập lý do, tối thiểu {FeatureAdminService.MinReason} ký tự.");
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
            AiTutorPolicyAndGuardEngine.EmergencyDisabledKey,
            AiTutorPolicyAndGuardEngine.DailyTurnLimitKey,
            AiTutorPolicyAndGuardEngine.DailyGlobalCostCapUsdKey
        };

        var settings = await _db.AppSettings.AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.ValueJson.Trim().Trim('"'), StringComparer.OrdinalIgnoreCase, ct);

        bool enabled = await _features.IsOnForAnyoneAsync(FeatureCodes.AiTutor, ct);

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

    private static AiTutorMessageDto MapMessage(AiTutorMessage m)
    {
        var notes = ReadNotes(m.GentleCorrectionJson);
        return new(m.Id, m.Role, m.Content, notes?.Correction, m.UsedVoiceInput, m.CreatedAt, notes?.Hints, notes?.Words);
    }

    private static AiTutorNotes? ReadNotes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<AiTutorNotes>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }
}
