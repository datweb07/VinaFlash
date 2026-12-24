using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet("preferences")]
    [ProducesResponseType(typeof(NotificationPreferenceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPreferences(CancellationToken ct)
    {
        return Ok(await _notificationService.GetPreferencesAsync(User.GetUserId(), ct));
    }

    [HttpPut("preferences")]
    [ProducesResponseType(typeof(NotificationPreferenceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePreferences([FromBody] NotificationPreferenceDto request, CancellationToken ct)
    {
        return Ok(await _notificationService.UpdatePreferencesAsync(User.GetUserId(), request, ct));
    }

    [HttpPost("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterDevice([FromBody] RegisterDeviceTokenRequest request, CancellationToken ct)
    {
        var res = await _notificationService.RegisterDeviceTokenAsync(User.GetUserId(), request, ct);
        if (!res.IsSuccess)
        {
            return Problem(title: res.ErrorCode, detail: res.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return NoContent();
    }

    [HttpDelete("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UnregisterDevice([FromBody] UnregisterDeviceTokenRequest request, CancellationToken ct)
    {
        await _notificationService.UnregisterDeviceTokenAsync(User.GetUserId(), request.Token, ct);
        return NoContent();
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(IReadOnlyList<NotificationHistoryItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory([FromQuery] int limit = 30, CancellationToken ct = default)
    {
        return Ok(await _notificationService.GetHistoryAsync(User.GetUserId(), limit, ct));
    }

    [HttpPost("read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await _notificationService.MarkAllReadAsync(User.GetUserId(), ct);
        return NoContent();
    }

    public sealed record TestSelfDispatchRequest(NotificationCategory Category, string? SubjectName = null);

    [HttpPost("test-dispatch")]
    [ProducesResponseType(typeof(NotificationDispatchResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> TestSelfDispatch([FromBody] TestSelfDispatchRequest request, CancellationToken ct)
    {
        var result = await _notificationService.DispatchAsync(
            new NotificationDispatchRequest(User.GetUserId(), request.Category, request.SubjectName), ct);
        return Ok(result);
    }
}
