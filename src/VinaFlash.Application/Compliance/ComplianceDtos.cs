namespace VinaFlash.Application.Compliance;

public sealed record PrivacyComplianceStatusDto(
    int? BirthYear,
    bool IsUnder16,
    bool SocialAndAiRestrictedByAge,
    string PolicyVersionAccepted,
    string CurrentPolicyVersion,
    DateTime? PolicyAcceptedAtUtc,
    bool MicrophoneConsentGranted,
    bool AiTutorConsentGranted,
    bool AnalyticsConsentGranted,
    DateTime? DeletionRequestedAtUtc,
    DateTime? ScheduledAnonymizationAtUtc,
    int DeletionGraceDays,
    string MonetizationStatus,
    int AiMinimumAge = 0,
    bool AiTooYoung = false);

public sealed record UpdateConsentsRequest(
    int? BirthYear,
    bool AcceptCurrentPolicy,
    bool MicrophoneConsentGranted,
    bool AiTutorConsentGranted,
    bool AnalyticsConsentGranted,
    string? AiConsentVersion = null);

public sealed record RequestAccountDeletionRequest(
    string? Reason,
    string ConfirmPhrase);

public sealed record DisplayNameValidationResult(
    bool IsAllowed,
    string? ErrorCode = null,
    string? ErrorMessageVi = null);

public sealed record PrivacyPolicySectionDto(
    string Heading,
    string ContentVi);

public sealed record PrivacyPolicyDocumentDto(
    string Version,
    string EffectiveDate,
    string MonetizationNote,
    IReadOnlyList<PrivacyPolicySectionDto> Sections);

public sealed record UserDataExportDto(
    DateTime ExportedAtUtc,
    string PolicyVersion,
    object Account,
    object? ProfileStats,
    object? Wallet,
    object Consents,
    int RecentActivitiesCount,
    int RecentTransactionsCount,
    int FriendshipsCount,
    string PrivacyNoteVi,
    IReadOnlyList<LearnerItemExportDto>? LearnerItems = null,
    IReadOnlyList<VinaFlash.Application.Learner.FeatureUseDto>? FeatureUses = null,
    IReadOnlyList<string>? BongMemories = null);

/// <summary>Trí nhớ của Nghé, truyện đang đọc, chuyện thật, sổ làm được.</summary>
public sealed record LearnerItemExportDto(string Kind, string Key, string Json, DateTime UpdatedAt);
