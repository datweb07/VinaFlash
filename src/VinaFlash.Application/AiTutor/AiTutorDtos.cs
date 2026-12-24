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
    DateTime CreatedAtUtc);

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
    string NoticeVi);

public sealed record StartAiTutorSessionRequest(
    string ScenarioCode,
    string? CefrLevel = null);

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
    string? ErrorMessage = null);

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
    decimal TotalEstimatedCostTodayUsd);
