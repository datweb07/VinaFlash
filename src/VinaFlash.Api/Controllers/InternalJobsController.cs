using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Startup;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Jobs;

namespace VinaFlash.Api.Controllers;

/// <summary>
/// Cửa cho lịch bên ngoài (GitHub Actions) gọi việc định kỳ, thay cho tác vụ nền luôn đánh thức database.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSetup.InternalJobs)]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/internal/jobs")]
public sealed class InternalJobsController : ControllerBase
{
    public const string SecretHeader = "X-Job-Key";
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(10);

    private readonly IJobRunner _runner;
    private readonly IConfiguration _configuration;

    public InternalJobsController(IJobRunner runner, IConfiguration configuration)
    {
        _runner = runner;
        _configuration = configuration;
    }

    [HttpPost("{name}")]
    public async Task<IActionResult> Run(string name)
    {
        var expected = _configuration["Jobs:Secret"];
        if (string.IsNullOrWhiteSpace(expected)) return NotFound();
        if (!IsSecretValid(Request.Headers[SecretHeader].ToString(), expected)) return Unauthorized();

        // Không gắn với RequestAborted: bên gọi ngắt kết nối thì việc vẫn phải chạy xong và ghi kết quả.
        using var timeout = new CancellationTokenSource(MaxDuration);
        var outcome = await _runner.RunAsync(name, timeout.Token);

        if (outcome.Outcome == JobStartOutcome.UnknownJob) return NotFound();
        if (outcome.Outcome == JobStartOutcome.AlreadyRunning)
        {
            return Problem(title: "JOB_ALREADY_RUNNING", detail: "Việc này đang chạy.", statusCode: StatusCodes.Status409Conflict);
        }

        var run = outcome.Run!;
        var body = new
        {
            job = run.JobName,
            status = run.Status.ToString(),
            processed = run.ProcessedCount,
            failed = run.FailedCount,
            summary = run.Summary
        };

        // Lỗi một phần cũng trả 500 để workflow đỏ lên và GitHub gửi email, thay vì âm thầm bỏ qua.
        return run.Status == JobRunStatus.Succeeded ? Ok(body) : StatusCode(StatusCodes.Status500InternalServerError, body);
    }

    /// <summary>So sánh bản băm với thời gian cố định, không để lộ độ dài hay phần khớp của khóa.</summary>
    private static bool IsSecretValid(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}
