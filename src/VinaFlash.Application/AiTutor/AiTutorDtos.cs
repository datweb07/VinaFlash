using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.AiTutor;

public sealed record AiTutorScenarioDto(
    string Code,
    string Title,
    string DescriptionVi,
    AiTutorScenarioCategory Category,
    string PersonaName,
    string PersonaRoleVi,
    string DefaultCefrLevel,
    string OpeningLineEn,
    string OpeningTranslationVi,
    IReadOnlyList<string> LearningGoalsVi);

public sealed record AiTutorCorrectionDto(
    string OriginalPhrase,
    string SuggestedPhrase,
    string ExplanationVi,
    string GrammarTipVi);

public sealed record AiTutorPracticeDrillDto(
    string PromptEn,
    string InstructionVi,
    IReadOnlyList<string> Options,
    string CorrectAnswer,
    string ExplanationVi,
    string SourceMistake);

public sealed record AiTutorMessageDto(
    Guid Id,
    AiTutorRole Role,
    string Content,
    AiTutorCorrectionDto? Correction,
    bool UsedVoiceInput,
    DateTime CreatedAtUtc,
    IReadOnlyList<string>? Hints = null,
    IReadOnlyList<AiTutorWordDto>? Words = null,
    string? MeaningVi = null,
    string? Face = null);

/// <summary>Từ mới gặp trong hội thoại, lưu thành thẻ được.</summary>
public sealed record AiTutorWordDto(string Word, string MeaningVi);

/// <summary>Những gì kèm theo một câu trả lời. Lưu chung cột với góp ý cũ: tên trường giữ nguyên nên tin cũ vẫn đọc được.</summary>
public sealed record AiTutorNotes(
    string? OriginalPhrase = null,
    string? SuggestedPhrase = null,
    string? ExplanationVi = null,
    string? GrammarTipVi = null,
    IReadOnlyList<string>? Hints = null,
    IReadOnlyList<AiTutorWordDto>? Words = null,
    string? MeaningVi = null,
    string? Face = null)
{
    public AiTutorCorrectionDto? Correction => string.IsNullOrWhiteSpace(SuggestedPhrase)
        ? null
        : new AiTutorCorrectionDto(OriginalPhrase ?? string.Empty, SuggestedPhrase, ExplanationVi ?? string.Empty, GrammarTipVi ?? string.Empty);

    public bool IsEmpty => Correction is null && Hints is not { Count: > 0 } && Words is not { Count: > 0 } && MeaningVi is null && Face is null;
}

/// <param name="ExerciseId">Câu đang hỏi.</param>
/// <param name="Answer">Câu trả lời của người học, để nói đúng chỗ sai.</param>
/// <param name="Question">Hỏi thêm sau khi đã đọc lời giải; để trống là xin lời giải.</param>
public sealed record AiExplainRequest(Guid ExerciseId, string? Answer = null, string? Question = null);

public sealed record AiExplanationDto(string TextVi, AiTutorQuotaDto Quota);

public sealed record AiTutorSessionDto(
    Guid Id,
    string ScenarioCode,
    string ScenarioTitle,
    string PersonaName,
    string CefrLevel,
    AiTutorSessionStatus Status,
    int TurnCount,
    decimal EstimatedCostUsd,
    DateTime CreatedAtUtc,
    IReadOnlyList<AiTutorMessageDto> Messages);

public sealed record AiTutorQuotaDto(
    bool IsFeatureEnabled,
    bool IsEmergencyDisabled,
    int DailyTurnLimit,
    int TurnsUsedToday,
    int TurnsRemainingToday,
    decimal EstimatedCostTodayUsd,
    string ProviderName,
    string NoticeVi,
    bool CanChat = true,
    bool CanCall = true,
    bool CanExplain = true,
    bool HasBong = false,
    bool NeedsBirthYear = false,
    bool TooYoung = false,
    bool NeedsConsent = false,
    int MinimumAge = 0,
    bool AppSpent = false,
    DateTime? MoreAtUtc = null);

public sealed record StartAiTutorSessionRequest(
    string ScenarioCode,
    string? CefrLevel = null,
    string? Character = null,
    bool Fresh = false);

public sealed record SendAiTutorMessageRequest(
    string Message,
    bool UsedVoiceInput = false,
    string? ClientIdempotencyKey = null);

public sealed record AiTutorTurnResponse(
    AiTutorSessionDto Session,
    AiTutorMessageDto UserMessage,
    AiTutorMessageDto AssistantMessage,
    AiTutorCorrectionDto? Correction,
    AiTutorPracticeDrillDto? GeneratedPracticeDrill,
    AiTutorQuotaDto Quota);

public sealed record AiTutorConversationTurn(
    AiTutorRole Role,
    string Content);

public sealed record AiTutorProviderRequest(
    string SystemPrompt,
    AiTutorScenarioDto Scenario,
    string CefrLevel,
    IReadOnlyList<AiTutorConversationTurn> History,
    string LatestUserMessage);

public sealed record AiTutorProviderResponse(
    bool IsSuccess,
    string ReplyEn,
    AiTutorCorrectionDto? GentleCorrection,
    int PromptTokens,
    int CompletionTokens,
    string ProviderName,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public int FirstTextMs { get; init; }
    /// <summary>Đã gọi bao nhiêu mô hình mới xong.</summary>
    public int Tries { get; init; } = 1;
}

public sealed record AiModerationResult(
    AiModerationOutcome Outcome,
    string SanitizedText,
    string? ReasonVi = null);

public sealed record AiTutorAdminCostSummaryDto(
    DateOnly DateUtc,
    bool IsFeatureEnabled,
    bool IsEmergencyDisabled,
    int DailyTurnLimitPerUser,
    decimal DailyGlobalCostCapUsd,
    int TotalTurnsToday,
    int ActiveUsersToday,
    int TotalTokensToday,
    decimal TotalEstimatedCostTodayUsd,
    IReadOnlyList<AiModelUsageDto>? Models = null,
    DateTime? ModelDayEndsAtUtc = null);
