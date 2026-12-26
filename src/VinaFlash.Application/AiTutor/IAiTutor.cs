using VinaFlash.Application.Common;

namespace VinaFlash.Application.AiTutor;

/// <summary>
/// Giao diện trừu tượng cho nhà cung cấp AI (Gemini / OpenAI-compatible HTTP hoặc FakeAiTutorProvider cho test).
/// </summary>
public interface IAiTutor
{
    string ProviderName { get; }
    Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default);
}

/// <summary>
/// Dịch vụ nghiệp vụ AI Gia sư phía Server: kiểm tra feature flag, hạn mức/ngày, kiểm duyệt đầu vào/ra, theo dõi chi phí.
/// </summary>
public interface IAiTutorService
{
    Task<AiTutorQuotaDto> GetQuotaAsync(Guid userId, CancellationToken ct = default);
    IReadOnlyList<AiTutorScenarioDto> GetScenarios();
    Task<Result<AiTutorSessionDto>> StartSessionAsync(Guid userId, StartAiTutorSessionRequest request, CancellationToken ct = default);
    Task<Result<AiTutorSessionDto>> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default);
    Task<Result<AiTutorTurnResponse>> SendMessageAsync(Guid userId, Guid sessionId, SendAiTutorMessageRequest request, CancellationToken ct = default);
    Task<Result<AiTutorPracticeDrillDto>> GeneratePracticeFromSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default);
    /// <summary>Lời giải cho một câu làm sai, dùng chung giữa mọi người; hỏi thêm thì trả lời riêng.</summary>
    Task<Result<AiExplanationDto>> ExplainAsync(Guid userId, AiExplainRequest request, CancellationToken ct = default);
    Task<AiTutorAdminCostSummaryDto> GetAdminCostSummaryAsync(CancellationToken ct = default);
    Task<Result<bool>> SetEmergencyKillSwitchAsync(Guid adminUserId, bool emergencyDisabled, string reason, CancellationToken ct = default);
}
