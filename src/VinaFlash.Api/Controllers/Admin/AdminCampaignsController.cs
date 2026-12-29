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
    private readonly ICampaignSender _campaigns;

    public AdminCampaignsController(AppDbContext db, IAuditLogService audit, IDateTimeProvider clock, ICampaignSender campaigns)
    {
        _db = db;
        _audit = audit;
        _clock = clock;
        _campaigns = campaigns;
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

        if (request.Title.Trim().Length > 200 || request.Body.Trim().Length > 600)
        {
            return Problem(title: "INVALID_CAMPAIGN", detail: "Tiêu đề tối đa 200 ký tự, nội dung tối đa 600 ký tự.", statusCode: StatusCodes.Status400BadRequest);
        }

        string segment = string.IsNullOrWhiteSpace(request.AudienceSegment) ? "All" : request.AudienceSegment.Trim();
        if (!CampaignSender.Segments.Contains(segment))
        {
            return Problem(title: "INVALID_SEGMENT", detail: "Nhóm người nhận không hợp lệ.", statusCode: StatusCodes.Status400BadRequest);
        }

        var now = _clock.UtcNow;
        var adminId = User.GetUserId();
        var campaign = new NotificationCampaign
        {
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            AudienceSegment = segment,
            Status = request.ScheduledAtUtc.HasValue ? "Scheduled" : "Draft",
            ScheduledAtUtc = request.ScheduledAtUtc?.ToUniversalTime(),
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
        var existing = await _db.NotificationCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == campaignId, ct);
        if (existing is null)
        {
            return NotFound();
        }

        if (existing.Status == "Sent")
        {
            return Problem(title: "ALREADY_SENT", detail: "Chiến dịch này đã được gửi trước đó.", statusCode: StatusCodes.Status400BadRequest);
        }

        var campaign = (await _campaigns.SendAsync(campaignId, ct))!;

        await _audit.RecordAsync(
            User.GetUserId(), "CAMPAIGN_SEND", "NotificationCampaign", campaign.Id.ToString(),
            new { campaign.Title, campaign.AudienceSegment, campaign.TargetCount, campaign.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(campaign);
    }
}
