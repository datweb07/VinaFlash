using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Releases;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Khung "Cần bạn xử lý" ở trang Tổng quan và số đếm trên thanh bên.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/todo")]
public sealed class AdminTodoController(AppDbContext db, IFeatureAdminService features, IReleaseService releases) : ControllerBase
{
    public sealed record Todo(int LessonsInReview, int OpenReports, int UnusualXp, int UnmatchedPayments, IReadOnlyList<string> FailingServices,
        IReadOnlyList<string> FeaturesOff, int ReleasesWaiting);

    [HttpGet]
    [ProducesResponseType(typeof(Todo), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var states = await features.ListAsync(ct);
        var failing = new List<string>();
        if (AiHealth.IsFailing) failing.Add("ai");
        if ((await features.BrokenSettingsAsync(ct)).Count > 0) failing.Add("settings");
        // Việc định kỳ lỗi ở lần chạy gần nhất. Dịch vụ chưa cấu hình là lựa chọn của chủ app, không tính là hỏng
        var lastRuns = await db.JobRuns.AsNoTracking().GroupBy(j => j.JobName).Select(g => g.OrderByDescending(j => j.StartedAtUtc).First().Status).ToListAsync(ct);
        if (lastRuns.Any(s => s is JobRunStatus.Failed or JobRunStatus.PartiallyFailed)) failing.Add("jobs");

        return Ok(new Todo(
            await db.Lessons.CountAsync(l => l.Status == ContentStatus.InReview, ct),
            await db.UserReports.CountAsync(r => r.Status == ReportStatus.Open, ct) + await db.AiReports.CountAsync(r => r.Status == ReportStatus.Open, ct),
            await db.XpAnomalyFlags.CountAsync(f => f.Status == AnomalyFlagStatus.Open, ct),
            await db.PaymentEvents.CountAsync(e => e.NeedsAttention, ct) + await db.PaymentOrders.CountAsync(o => o.Status == PaymentOrderStatus.NeedsReview, ct),
            failing,
            // Chỉ nhắc công tắc bình thường vẫn bật mà đang tắt; thứ mặc định tắt thì không phải việc cần làm
            states.Where(s => !s.IsOn && FeatureCatalog.Find(s.Code)!.DefaultOn || s.Why == "emergency" && s.Code == FeatureCodes.AiTutor).Select(s => s.Code).ToList(),
            await releases.WaitingAsync(ct)));
    }
}
