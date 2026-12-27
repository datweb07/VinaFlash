using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Services;
using VinaFlash.Api.Extensions;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Api.Controllers;

public sealed record FeedbackRequest(string? Message, string? ReplyTo);

/// <summary>Form góp ý trên web. Chỉ mở khi có cả kiểm tra bot lẫn gửi thư, để không ai dùng nó làm máy gửi thư rác.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/feedback")]
public sealed class FeedbackController : ControllerBase
{
    [HttpPost]
    [RequiresFeature(FeatureCodes.WebFeedback)]
    [EnableRateLimiting(RateLimitingSetup.AuthPassword)]
    public async Task<IActionResult> Send([FromBody] FeedbackRequest request, [FromServices] IHumanCheck human,
        [FromServices] IEmailSender email, [FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!human.IsConfigured || !email.IsConfigured)
        {
            return Problem(title: "FEEDBACK_OFF", detail: "Form góp ý đang tắt. Bạn gửi qua email giúp nhé.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        string message = request.Message?.Trim() ?? "";
        if (message.Length is < 10 or > 2000)
        {
            return Problem(title: "FEEDBACK_LENGTH", detail: "Góp ý cần từ 10 đến 2000 ký tự.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (!await human.PassesAsync(Request.Headers[HumanCheckHeader.Name], ct)) return HumanCheckHeader.Rejected(this);

        string replyTo = request.ReplyTo?.Trim() is { Length: > 0 and <= 200 } address ? address : "không để lại";
        bool sent = await email.SendAsync(configuration["Email:FromAddress"]!.Trim(), "Góp ý VinaFlash từ trang web", $"{message}\n\nEmail người gửi: {replyTo}", ct);
        return sent ? NoContent() : Problem(title: "FEEDBACK_FAILED", detail: "Chưa gửi được góp ý. Bạn thử lại sau nhé.", statusCode: StatusCodes.Status502BadGateway);
    }
}

public static class HumanCheckHeader
{
    public const string Name = "X-Turnstile-Token";

    public static ObjectResult Rejected(ControllerBase controller) => controller.Problem(
        title: "HUMAN_CHECK_FAILED",
        detail: "Chưa xác nhận được bạn là người thật. Bạn tải lại trang rồi thử lại nhé.",
        statusCode: StatusCodes.Status400BadRequest);
}
