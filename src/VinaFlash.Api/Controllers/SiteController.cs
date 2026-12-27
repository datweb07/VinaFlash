using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Releases;

namespace VinaFlash.Api.Controllers;

/// <summary>Dữ liệu cho trang web công khai, gom một lần gọi vì máy chủ hay ngủ. Không có gì riêng tư ở đây.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/site")]
public sealed class SiteController(IReleaseService releases, IFeatureService features, SettingsSnapshot settings, IDateTimeProvider clock) : ControllerBase
{
    /// <param name="Releases">Null khi chưa từng lấy danh sách, lúc đó trang web tự đọc GitHub như trước.</param>
    public sealed record SiteInfo(IReadOnlyList<PublicRelease>? Releases, IReadOnlyList<PublicSupport> Platforms, IReadOnlyList<PublicStore> Stores,
        PublicBanner? Banner, bool FeedbackOpen, bool TrialOpen);

    [HttpGet]
    [EnableRateLimiting(RateLimitingSetup.PublicSite)]
    [ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
    [ProducesResponseType(typeof(SiteInfo), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        bool known = await releases.HasDataAsync(ct);
        if (known) await releases.SyncAsync(force: false, ct);
        var banner = WebBanner.Live(await settings.GetAsync(SettingCatalog.WebBannerKey, ct), clock.UtcNow);
        return Ok(new SiteInfo(
            known ? await releases.PublicReleasesAsync(ct) : null,
            await releases.PublicSupportAsync(ct),
            await releases.PublicStoresAsync(ct),
            banner is null ? null : new PublicBanner(banner.TextVi.Trim(), banner.TextEn.Trim(), string.IsNullOrWhiteSpace(banner.Link) ? null : banner.Link.Trim()),
            await features.IsOnAsync(FeatureCodes.WebFeedback, null, ct),
            await features.IsOnAsync(FeatureCodes.WebTrial, null, ct)));
    }
}
