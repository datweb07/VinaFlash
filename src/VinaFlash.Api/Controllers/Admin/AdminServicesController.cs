using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Application.Common;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Trang Sức khỏe hệ thống: dịch vụ nào đã cấu hình, thử gọi từng cái. Không bao giờ trả giá trị khóa.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/services")]
public sealed class AdminServicesController : ControllerBase
{
    private readonly IServiceHealth _health;

    public AdminServicesController(IServiceHealth health) => _health = health;

    [HttpGet]
    public async Task<IActionResult> List([FromServices] IFeatureAdminService features, CancellationToken ct)
    {
        // Giá trị hỏng không làm sập gì vì hệ thống dùng mặc định, nên phải có chỗ nói ra
        var broken = await features.BrokenSettingsAsync(ct);
        return Ok(_health.List().Append(new ServiceStatusDto("settings", "Cài đặt trong hệ thống", "Luật chơi và công tắc", broken.Count == 0, broken)));
    }

    [HttpPost("{key}/test")]
    public async Task<IActionResult> Test(string key, CancellationToken ct) =>
        await _health.TestAsync(key, ct) is { } result ? Ok(result) : NotFound();
}
