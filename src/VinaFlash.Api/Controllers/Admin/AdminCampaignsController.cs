using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/campaigns")]
public sealed class AdminCampaignsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;

    public AdminCampaignsController(AppDbContext db, IAuditLogService audit, IDateTimeProvider clock)
    {
        _db = db;
        _audit = audit;
        _clock = clock;
    }

    [HttpGet]
    public async Task<IActionResult> ListCampaigns(CancellationToken ct)
    {
        var list = await _db.NotificationCampaigns.AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Take(100)
            .ToListAsync(ct);
        return Ok(list);
    }

    public sealed record CreateCampaignRequest(
        string Title,
        string Body,
        string AudienceSegment,
        DateTime? ScheduledAtUtc);

    [HttpPost]
    public async Task<IActionResult> CreateCampaign([FromBody] CreateCampaignRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Body))
        {
            return Problem(title: "INVALID_CAMPAIGN", detail: "Tiêu đề và nội dung chiến dịch không được để trống.", statusCode: StatusCodes.Status400BadRequest);
        }

        var now = _clock.UtcNow;
        var adminId = User.GetUserId();
        var campaign = new NotificationCampaign
        {
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            AudienceSegment = string.IsNullOrWhiteSpace(request.AudienceSegment) ? "All" : request.AudienceSegment.Trim(),
            Status = request.ScheduledAtUtc.HasValue ? "Scheduled" : "Draft",
            ScheduledAtUtc = request.ScheduledAtUtc,
            CreatedByAdminId = adminId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.NotificationCampaigns.Add(campaign);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            adminId, "CAMPAIGN_CREATE", "NotificationCampaign", campaign.Id.ToString(),
            new { campaign.Title, campaign.AudienceSegment, campaign.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, campaign);
    }

    [HttpPost("{campaignId:guid}/send")]
    public async Task<IActionResult> SendCampaignNow(Guid campaignId, CancellationToken ct)
    {
        var campaign = await _db.NotificationCampaigns.FirstOrDefaultAsync(c => c.Id == campaignId, ct);
        if (campaign is null)
        {
            return NotFound();
        }

        if (campaign.Status == "Sent")
        {
            return Problem(title: "ALREADY_SENT", detail: "Chiến dịch này đã được gửi trước đó.", statusCode: StatusCodes.Status400BadRequest);
        }

        var now = _clock.UtcNow;
        int targetCount = campaign.AudienceSegment switch
        {
            "StreakAtRisk" => await _db.UserProfileStats.AsNoTracking().CountAsync(s => s.CurrentStreak > 0, ct),
            "Active7Days" => await _db.DailyActivities.AsNoTracking()
                .Where(d => d.ActivityDateLocal >= DateOnly.FromDateTime(now.AddDays(-7)))
                .Select(d => d.UserId).Distinct().CountAsync(ct),
            _ => await _db.Users.AsNoTracking().CountAsync(ct)
        };

        campaign.Status = "Sent";
        campaign.SentAtUtc = now;
        campaign.TargetCount = targetCount;
        campaign.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "CAMPAIGN_SEND", "NotificationCampaign", campaign.Id.ToString(),
            new { campaign.Title, campaign.AudienceSegment, campaign.TargetCount },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(campaign);
    }
}
