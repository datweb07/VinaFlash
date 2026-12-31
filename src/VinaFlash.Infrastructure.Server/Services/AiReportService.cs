using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Nhận báo cáo về câu do AI viết. Microsoft Store bắt buộc có (chính sách 11.16).</summary>
public sealed class AiReportService(AppDbContext db, IDateTimeProvider clock)
{
    public const int MostPerDay = 50, LongestText = 2000;

    public async Task<Result<AiReportReceiptDto>> CreateAsync(Guid userId, CreateAiReportRequest request, CancellationToken ct = default)
    {
        static Result<AiReportReceiptDto> Fail(string code, string message) => Result<AiReportReceiptDto>.Failure(code, message);

        if (!Enum.IsDefined(request.Reason) || request.MessageId is null == request.ExerciseId is null) return Fail("REPORT_INVALID", "Báo cáo chưa đủ thông tin.");
        var report = request.MessageId is { } messageId
            ? await FromTalkAsync(userId, messageId, ct)
            : await FromLessonAsync(request, ct);
        if (report is null) return Fail("REPORT_SUBJECT_NOT_FOUND", "Không tìm thấy câu này.");

        // Bấm hai lần, hoặc gửi lại vì mạng chập chờn: vẫn là một báo cáo
        var same = await db.AiReports.AsNoTracking()
            .Where(r => r.UserId == userId && r.SubjectId == report.SubjectId && r.AiText == report.AiText)
            .Select(r => (Guid?)r.Id).FirstOrDefaultAsync(ct);
        if (same is { } known) return Result<AiReportReceiptDto>.Success(new AiReportReceiptDto(known));

        var now = clock.UtcNow;
        var dayAgo = now.AddDays(-1);
        if (await db.AiReports.CountAsync(r => r.UserId == userId && r.CreatedAt > dayAgo, ct) >= MostPerDay) return Fail("REPORT_LIMIT", "Hôm nay bạn đã gửi rất nhiều báo cáo. Mai bạn gửi tiếp nhé.");

        report.UserId = userId;
        report.Reason = request.Reason;
        report.CreatedAt = report.UpdatedAt = now;
        db.AiReports.Add(report);
        await db.SaveChangesAsync(ct);
        return Result<AiReportReceiptDto>.Success(new AiReportReceiptDto(report.Id));
    }

    private async Task<AiReport?> FromTalkAsync(Guid userId, Guid messageId, CancellationToken ct)
    {
        var said = await db.AiTutorMessages.AsNoTracking()
            .Where(m => m.Id == messageId && m.Role == AiTutorRole.Assistant && m.Session!.UserId == userId)
            .Select(m => new { m.SessionId, m.Content, m.CreatedAt, m.Session!.ScenarioCode }).FirstOrDefaultAsync(ct);
        if (said is null) return null;
        string? asked = await db.AiTutorMessages.AsNoTracking()
            .Where(m => m.SessionId == said.SessionId && m.Role == AiTutorRole.User && m.CreatedAt <= said.CreatedAt)
            .OrderByDescending(m => m.CreatedAt).Select(m => m.Content).FirstOrDefaultAsync(ct);
        return new AiReport
        {
            Source = said.ScenarioCode == BongPersona.Code ? AiReportSource.Bong : AiReportSource.Roleplay,
            SubjectId = messageId, AiText = Cut(said.Content)!, AskedText = Cut(asked)
        };
    }

    private async Task<AiReport?> FromLessonAsync(CreateAiReportRequest request, CancellationToken ct)
    {
        if (Cut(request.Text) is not { } text || !await db.Exercises.AnyAsync(e => e.Id == request.ExerciseId, ct)) return null;
        return new AiReport { Source = AiReportSource.Explanation, SubjectId = request.ExerciseId!.Value, AiText = text, AskedText = Cut(request.Asked) };
    }

    private static string? Cut(string? text) => text?.Trim() is { Length: > 0 } kept ? kept.Length > LongestText ? kept[..LongestText] : kept : null;
}
