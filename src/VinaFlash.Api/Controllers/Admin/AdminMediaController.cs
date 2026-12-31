using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;
using VinaFlash.Infrastructure.Server.Storage;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/media")]
public sealed class AdminMediaController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IMediaStorageService _storage;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<PresignMediaRequest> _presignValidator;
    private readonly IWebHostEnvironment _environment;

    public AdminMediaController(
        AppDbContext db,
        IMediaStorageService storage,
        IAuditLogService audit,
        IDateTimeProvider clock,
        IValidator<PresignMediaRequest> presignValidator,
        IWebHostEnvironment environment)
    {
        _db = db;
        _storage = storage;
        _audit = audit;
        _clock = clock;
        _presignValidator = presignValidator;
        _environment = environment;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MediaAssetDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMedia([FromQuery] int page = 1, [FromQuery] int pageSize = 24, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.MediaAssets.AsNoTracking().Where(m => m.Url != "");
        int totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MediaAssetDto(m.Id, m.StorageKey, m.Url, m.ContentType, m.SizeBytes, m.UploadedByUserId, m.CreatedAt))
            .ToListAsync(ct);

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResult<MediaAssetDto>(items, page, pageSize, totalCount, totalPages));
    }

    [HttpPost("presign")]
    [ProducesResponseType(typeof(PresignMediaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Presign([FromBody] PresignMediaRequest request, CancellationToken ct)
    {
        if (!_storage.IsCloudConfigured && !IsLocalStorageAllowed) return StorageNotConfigured();

        var validation = await _presignValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var now = _clock.UtcNow;
        var assetId = Guid.NewGuid();
        var ext = Path.GetExtension(request.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext) || ext.Length > 10) ext = ".bin";

        var folder = PresignMediaRequestValidator.AllowedImageTypes.Contains(request.ContentType) ? "images" : "audio";
        var storageKey = $"media/{folder}/{now:yyyy/MM}/{assetId}{ext}";
        var fallbackBaseUrl = $"{Request.Scheme}://{Request.Host}";

        var presigned = _storage.CreatePresignedPutUrl(assetId, storageKey, request.ContentType, fallbackBaseUrl, now);

        var asset = new MediaAsset
        {
            Id = assetId,
            StorageKey = storageKey,
            Url = presigned.PublicUrl,
            ContentType = request.ContentType.Trim(),
            SizeBytes = request.SizeBytes,
            UploadedByUserId = User.GetUserId(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.MediaAssets.Add(asset);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(User.GetUserId(), "MEDIA_PRESIGN", "MediaAsset", asset.Id.ToString(),
            new { asset.StorageKey, asset.ContentType, asset.SizeBytes, presigned.Provider },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new PresignMediaResponse(
            asset.Id,
            asset.StorageKey,
            presigned.UploadUrl,
            presigned.PublicUrl,
            "PUT",
            presigned.ExpiresAtUtc,
            presigned.Provider));
    }

    /// <summary>Kho cần chữ ký của máy chủ (Cloudinary): trình duyệt gửi tệp tới đây, máy chủ ký rồi chuyển tiếp.</summary>
    [HttpPut("upload/{id:guid}")]
    [RequestSizeLimit(PresignMediaRequestValidator.MaxAudioBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Upload(Guid id, CancellationToken ct)
    {
        if (!_storage.UploadsThroughServer || !_storage.IsCloudConfigured) return StorageNotConfigured();

        var asset = await _db.MediaAssets.FirstOrDefaultAsync(m => m.Id == id && m.Url == "", ct);
        if (asset is null) return NotFound();

        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        if (buffer.Length == 0 || buffer.Length > asset.SizeBytes)
        {
            return Problem(title: "MEDIA_SIZE", detail: "Tệp gửi lên không khớp dung lượng đã báo.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!FileKind.Matches(asset.ContentType, buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 16)))) return WrongKind();
        buffer.Position = 0;
        try
        {
            asset.Url = await _storage.UploadAsync(asset.StorageKey, asset.ContentType, buffer, ct);
        }
        catch (HttpRequestException)
        {
            return Problem(title: "MEDIA_REJECTED", detail: "Kho ảnh chưa nhận tệp này. Thử lại hoặc xem trang Tình trạng hoạt động.", statusCode: StatusCodes.Status502BadGateway);
        }
        asset.SizeBytes = buffer.Length;
        asset.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Fallback upload cục bộ khi dev chưa cấu hình Cloudflare R2.
    /// </summary>
    [HttpPut("local-upload/{id:guid}")]
    [RequestSizeLimit(PresignMediaRequestValidator.MaxAudioBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LocalUpload(Guid id, CancellationToken ct)
    {
        if (!_storage.IsCloudConfigured && !IsLocalStorageAllowed) return StorageNotConfigured();

        if (_storage.IsCloudConfigured)
        {
            return Problem(title: "CLOUD_ENABLED", detail: "Hệ thống đang dùng Cloudflare R2, vui lòng upload bằng presigned URL.", statusCode: StatusCodes.Status400BadRequest);
        }

        var asset = await _db.MediaAssets.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (asset is null) return NotFound();

        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        if (!FileKind.Matches(asset.ContentType, buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 16)))) return WrongKind();
        buffer.Position = 0;

        var localDir = GetLocalMediaDirectory();
        Directory.CreateDirectory(localDir);

        var ext = Path.GetExtension(asset.StorageKey);
        var filePath = Path.Combine(localDir, $"{id}{ext}");

        await using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await buffer.CopyToAsync(fs, ct);

        asset.SizeBytes = fs.Length;
        asset.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        return NoContent();
    }

    [HttpGet("local-file/{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetLocalFile(Guid id, CancellationToken ct)
    {
        var asset = await _db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct);
        if (asset is null) return NotFound();

        var ext = Path.GetExtension(asset.StorageKey);
        var filePath = Path.Combine(GetLocalMediaDirectory(), $"{id}{ext}");
        if (!System.IO.File.Exists(filePath)) return NotFound();

        return PhysicalFile(filePath, asset.ContentType);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMedia(Guid id, CancellationToken ct)
    {
        var asset = await _db.MediaAssets.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (asset is null) return NotFound();

        asset.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(User.GetUserId(), "MEDIA_DELETE", "MediaAsset", id.ToString(),
            new { asset.StorageKey }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return NoContent();
    }

    /// <summary>Ổ đĩa của Render mất sạch mỗi lần triển khai hoặc ngủ dậy, nên chỉ máy dev mới được lưu tại chỗ.</summary>
    private bool IsLocalStorageAllowed => _environment.IsDevelopment() || _environment.IsEnvironment("Testing");

    private ObjectResult WrongKind() => Problem(
        title: "MEDIA_WRONG_KIND", detail: "Nội dung tệp không khớp với loại ảnh hoặc âm thanh đã khai. Hãy chọn đúng tệp gốc.", statusCode: StatusCodes.Status400BadRequest);

    private ObjectResult StorageNotConfigured() => Problem(
        title: "MEDIA_STORAGE_NOT_CONFIGURED",
        detail: "Chưa cấu hình nơi lưu ảnh và âm thanh nên không thể tải lên. Hãy đặt các biến R2__* hoặc Cloudinary__* trên Render rồi thử lại.",
        statusCode: StatusCodes.Status503ServiceUnavailable);

    private static string GetLocalMediaDirectory() =>
        Path.Combine(AppContext.BaseDirectory, "AppData", "media");
}
