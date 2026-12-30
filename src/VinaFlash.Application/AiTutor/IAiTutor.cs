using VinaFlash.Application.Common;

namespace VinaFlash.Application.AiTutor;

/// <summary>
/// Giao diện trừu tượng cho nhà cung cấp AI (Gemini / OpenAI-compatible HTTP hoặc FakeAiTutorProvider cho test).
/// </summary>
public interface IAiTutor
{
    string ProviderName { get; }
    Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default);

    /// <summary>Đưa chữ ra ngay khi có. Nhà cung cấp không biết trả theo dòng thì đưa cả câu một lần.</summary>
    async Task<AiTutorProviderResponse> StreamReplyAsync(AiTutorProviderRequest request, IAiTextSink sink, CancellationToken ct = default)
    {
        var reply = await GenerateReplyAsync(request, ct);
        if (!reply.IsSuccess) return reply;
        await sink.TextAsync(reply.ReplyEn);
        await sink.EndAsync();
        return reply;
    }

    /// <summary>Mở sẵn đường truyền để lượt đầu tiên không phải chờ bắt tay. Không gọi mô hình nên không tốn lượt.</summary>
    Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;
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
    /// <summary>
    /// Như <see cref="SendMessageAsync"/> nhưng đưa từng phần ra ngay khi có. Thất bại trước mẩu đầu tiên thì trả lỗi như thường;
    /// thất bại sau đó thì đã báo bằng một mẩu error.
    /// </summary>
    Task<Result<bool>> StreamMessageAsync(Guid userId, Guid sessionId, SendAiTutorMessageRequest request, Func<AiTutorStreamEvent, Task> send, CancellationToken ct = default);
    Task<AiMemoryDto> GetMemoryAsync(Guid userId, CancellationToken ct = default);
    Task ForgetAsync(Guid userId, Guid? memoryId, CancellationToken ct = default);
    Task SetMemoryAsync(Guid userId, bool isOn, CancellationToken ct = default);
    Task<Result<AiTutorPracticeDrillDto>> GeneratePracticeFromSessionAsync(Guid userId, Guid sessionId, CancellationToken ct = default);
    /// <summary>Lời giải cho một câu làm sai, dùng chung giữa mọi người; hỏi thêm thì trả lời riêng.</summary>
    Task<Result<AiExplanationDto>> ExplainAsync(Guid userId, AiExplainRequest request, CancellationToken ct = default);
    Task<AiTutorAdminCostSummaryDto> GetAdminCostSummaryAsync(CancellationToken ct = default);
    Task<Result<bool>> SetEmergencyKillSwitchAsync(Guid adminUserId, bool emergencyDisabled, string reason, CancellationToken ct = default);
}
