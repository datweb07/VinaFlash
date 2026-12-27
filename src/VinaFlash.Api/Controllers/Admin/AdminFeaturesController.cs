using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Trang Tính năng: bật, tắt, hẹn giờ, chọn người được dùng, và tắt khẩn cấp AI hoặc bán hàng.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/features")]
public sealed class AdminFeaturesController(IFeatureAdminService features, IAiTutorService tutor, IDateTimeProvider clock) : ControllerBase
{
    public sealed record FeatureList(IReadOnlyList<FeatureState> Items, DateTime ServerTimeUtc);
    public sealed record EmergencyRequest(string? Area, bool Stop, string? Reason);

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    [ProducesResponseType(typeof(FeatureList), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(new FeatureList(await features.ListAsync(ct), clock.UtcNow));

    [HttpPut("{code}")]
    [ProducesResponseType(typeof(FeatureState), StatusCodes.Status200OK)]
    public async Task<IActionResult> Save(string code, [FromBody] FeatureChange change, CancellationToken ct) =>
        Answer(await features.SaveAsync(User.GetUserId(), code, change, Ip, ct));

    [HttpGet("{code}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<FeatureHistoryItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(string code, CancellationToken ct) =>
        FeatureCatalog.Find(code) is null ? NotFound() : Ok(await features.HistoryAsync(code, ct));

    /// <summary>AI dừng được và mở lại được. Tiền chỉ dừng ở đây; mở lại từng công tắc để không vô tình bán thứ đang cố ý tắt.</summary>
    [HttpPost("emergency")]
    [ProducesResponseType(typeof(FeatureList), StatusCodes.Status200OK)]
    public async Task<IActionResult> Emergency([FromBody] EmergencyRequest request, CancellationToken ct)
    {
        if (request.Reason?.Trim() is not { Length: >= FeatureAdminService.MinReason and <= 300 } reason)
        {
            return Problem(title: "REASON_REQUIRED", detail: $"Bắt buộc nhập lý do, tối thiểu {FeatureAdminService.MinReason} ký tự.", statusCode: StatusCodes.Status400BadRequest);
        }

        switch (request.Area)
        {
            case "ai":
                var ai = await tutor.SetEmergencyKillSwitchAsync(User.GetUserId(), request.Stop, reason, ct);
                if (!ai.IsSuccess) return Answer(ai);
                break;
            case "money" when request.Stop:
                var money = await features.StopMoneyAsync(User.GetUserId(), reason, Ip, ct);
                if (!money.IsSuccess) return Answer(money);
                break;
            default:
                return Problem(title: "INVALID_AREA", detail: "Chỉ dừng khẩn cấp được AI hoặc bán hàng.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await List(ct);
    }

    private IActionResult Answer<T>(Result<T> result) => result.IsSuccess
        ? Ok(result.Value)
        : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode switch
        {
            "FEATURE_NOT_FOUND" => StatusCodes.Status404NotFound,
            "DATA_CHANGED" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        });
}
