using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VinaFlash.Api.Extensions;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Infrastructure.Server.Payments;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

/// <summary>Nạp kim cương bằng chuyển khoản. App chỉ gửi mã gói; giá luôn lấy từ máy chủ.</summary>
[ApiController]
[Authorize]
[Route("api/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _payments;

    public PaymentsController(IPaymentService payments) => _payments = payments;

    private string ReturnBase => $"{Request.Scheme}://{Request.Host}";

    [HttpGet("packages")]
    [ProducesResponseType(typeof(TopUpCatalogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Packages(CancellationToken ct) =>
        Ok(await _payments.GetCatalogAsync(User.GetUserId(), User.IsInRole(AppRoles.Admin), ct));

    [HttpGet("orders")]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentOrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(CancellationToken ct) =>
        Ok(await _payments.GetHistoryAsync(User.GetUserId(), ReturnBase, ct));

    [HttpPost("orders")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Purchases)]
    [EnableRateLimiting(RateLimitingSetup.PaymentCreate)]
    [ProducesResponseType(typeof(PaymentOrderDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Create([FromBody] CreatePaymentOrderRequest request, CancellationToken ct) =>
        Answer(await _payments.CreateOrderAsync(User.GetUserId(), User.IsInRole(AppRoles.Admin), request, ReturnBase, ct));

    [HttpGet("orders/{id:guid}")]
    [ProducesResponseType(typeof(PaymentOrderDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Answer(await _payments.GetOrderAsync(User.GetUserId(), id, ReturnBase, ct));

    [HttpPost("orders/{id:guid}/check")]
    [EnableRateLimiting(RateLimitingSetup.PaymentCheck)]
    [ProducesResponseType(typeof(PaymentOrderDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Check(Guid id, CancellationToken ct) =>
        Answer(await _payments.CheckAsync(User.GetUserId(), id, ReturnBase, ct));

    [HttpPost("orders/{id:guid}/cancel")]
    [ProducesResponseType(typeof(PaymentOrderDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) =>
        Answer(await _payments.CancelAsync(User.GetUserId(), id, ReturnBase, ct));

    private IActionResult Answer(Result<PaymentOrderDto> result) => result.IsSuccess
        ? Ok(result.Value)
        : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode switch
        {
            "ORDER_NOT_FOUND" or "PACKAGE_NOT_FOUND" => StatusCodes.Status404NotFound,
            "AGE_RESTRICTED" or FeatureService.ErrorCode => StatusCodes.Status403Forbidden,
            "PAYMENT_DISABLED" => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status409Conflict
        });

    /// <summary>
    /// SePay báo tiền vào. Tắt bán vẫn nhận để đơn đang chờ không mất tiền.
    /// Chỉ trả 200 khi đã ghi xong hoặc khoản tiền không liên quan, còn lại trả lỗi để SePay gửi lại.
    /// </summary>
    [HttpPost("sepay/webhook")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.PaymentWebhook)]
    [RequestSizeLimit(MaxWebhookBytes)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> SepayWebhook(
        [FromServices] IOptions<PaymentOptions> options,
        [FromServices] IDateTimeProvider clock,
        [FromServices] ILogger<PaymentsController> logger)
    {
        string secret = options.Value.Sepay.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret))
        {
            logger.LogError("SePay gọi tới nhưng chưa đặt Sepay__WebhookSecret.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false });
        }

        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, HttpContext.RequestAborted);
        byte[] body = buffer.ToArray();
        if (!PaymentRules.IsSignatureValid(body, Request.Headers["X-SePay-Timestamp"], Request.Headers["X-SePay-Signature"], secret, clock.UtcNow))
        {
            logger.LogWarning("Từ chối webhook có chữ ký sai, thiếu hoặc quá cũ.");
            return Unauthorized(new { success = false });
        }

        var (reading, transfer) = SepayPayload.ReadWebhook(body, options.Value.AccountNumber);
        if (reading == WebhookReading.Malformed)
        {
            logger.LogWarning("Webhook đúng chữ ký nhưng không đọc được nội dung.");
            return BadRequest(new { success = false });
        }

        // Không gắn với RequestAborted: SePay ngắt kết nối thì vẫn phải ghi xong
        if (transfer is not null) await _payments.RecordTransferAsync(transfer, CancellationToken.None);
        return Ok(new { success = true });
    }

    private const int MaxWebhookBytes = 64 * 1024;

    /// <summary>App ngân hàng mở lại trang này sau khi chuyển xong; trang đưa người dùng về đúng đơn trong VinaFlash.</summary>
    [HttpGet("/payment/return/{id:guid}")]
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult Return(Guid id)
    {
        string link = $"vinaflash://payment?order={id:N}";
        string html = $$"""
            <!doctype html>
            <html lang="vi">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta http-equiv="refresh" content="0;url={{link}}">
              <title>Quay lại VinaFlash</title>
              <style>
                body{font-family:system-ui,sans-serif;text-align:center;padding:40px 24px;color:#4b4b4b}
                a{display:inline-block;background:#58cc02;color:#fff;text-decoration:none;font-weight:800;padding:14px 28px;border-radius:16px}
              </style>
            </head>
            <body>
              <h1>Quay lại VinaFlash</h1>
              <p>Kim cương sẽ tự vào ví khi ngân hàng báo tiền đã tới.</p>
              <p><a href="{{link}}">MỞ VINAFLASH</a></p>
            </body>
            </html>
            """;
        return Content(html, "text/html; charset=utf-8");
    }
}
