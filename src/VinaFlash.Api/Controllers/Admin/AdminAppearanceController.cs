using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/appearance")]
public sealed class AdminAppearanceController(AppDbContext db, IDateTimeProvider clock) : ControllerBase
{
    public sealed record AppearanceSnapshot(string Username, bool ProfileInitialized, AvatarConfigDto StoredAvatar,
        AvatarConfigDto Avatar, string AvatarSvg, string? SelectedTitleCode, string? SelectedTitleName, string Version,
        IReadOnlyList<AvatarPartDto> Parts, IReadOnlyList<ProfileTitleDto> Titles);
    public sealed record UserChange(string Reason, Guid IdempotencyKey, string Version,
        string? Username = null, UpdateAvatarRequest? Avatar = null, string? TitleCode = null);
    public sealed record CatalogEntry(Guid Id, string Code, string Name, string Description, int? Layer, string AssetKey,
        AvatarUnlockSource UnlockSource, string? ShopItemCode, bool IsDefault, int SortOrder, bool IsActive, bool IsDeleted, string Version);
    public sealed record CatalogChange(string Name, string Description, int SortOrder, bool IsActive, string Reason, Guid IdempotencyKey, string Version);

    private static string Svg(AvatarConfigDto avatar)
    {
        static string Number(float value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var shapes = AvatarArt.Compose(avatar).Select(s => $"<path d=\"{System.Security.SecurityElement.Escape(s.Path)}\" fill=\"{s.Fill ?? "none"}\" stroke=\"{s.Stroke ?? "none"}\" stroke-width=\"{Number(s.Width)}\" opacity=\"{Number(s.Alpha)}\"{(s.Over ? "" : " clip-path=\"url(#disc)\"")}/>");
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 200\"><defs><clipPath id=\"disc\"><circle cx=\"100\" cy=\"100\" r=\"96\"/></clipPath></defs>{string.Concat(shapes)}</svg>";
    }
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static AvatarConfigDto Stored(UserAvatar? avatar, Guid id) => avatar is null ? AvatarDefaults.For(id) :
        new(avatar.BackgroundCode, avatar.BodyCode, avatar.FaceCode, avatar.HairCode, avatar.HatCode, avatar.AccessoryCode, avatar.FrameCode);
    private static string Version(UserProfileCustomization? profile, UserAvatar? avatar) => Hash(new
    {
        profileId = profile?.Id, username = profile?.Username, titleCode = profile?.SelectedTitleCode, profileUpdatedAt = profile?.UpdatedAt,
        avatarId = avatar?.Id, avatarUpdatedAt = avatar?.UpdatedAt,
        avatar = avatar is null ? null : Stored(avatar, avatar.UserId)
    });
    private static bool TitleUnlocked(ProfileTitle title, HashSet<string> owned) => title.IsDefault || title.UnlockSource == AvatarUnlockSource.FreeDefault ||
        (title.ShopItemCode is not null && owned.Contains(title.ShopItemCode));
    private async Task<HashSet<string>> Owned(Guid id, DateTime now, CancellationToken ct) => (await db.UserInventoryItems.AsNoTracking()
        .Where(i => i.UserId == id && i.Quantity > 0 && (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) && i.ShopItem != null)
        .Select(i => i.ShopItem!.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private async Task<HashSet<string>> Achievements(Guid id, CancellationToken ct) => (await db.UserAchievements.AsNoTracking()
        .Where(a => a.UserId == id && a.Achievement != null).Select(a => a.Achievement!.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static object State(UserProfileCustomization? profile, UserAvatar? avatar, Guid id)
    {
        var look = Stored(avatar, id);
        return new { username = profile?.Username, selectedTitleCode = profile?.SelectedTitleCode,
            backgroundCode = look.BackgroundCode, bodyCode = look.BodyCode, faceCode = look.FaceCode, hairCode = look.HairCode,
            hatCode = look.HatCode, accessoryCode = look.AccessoryCode, frameCode = look.FrameCode };
    }

    [HttpGet("/api/admin/users/{id:guid}/profile/appearance")]
    public async Task<IActionResult> GetUser(Guid id, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
        var profile = await db.UserProfileCustomizations.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == id, ct);
        var avatar = await db.UserAvatars.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == id, ct);
        var now = clock.UtcNow;
        var owned = await Owned(id, now, ct);
        var achievements = await Achievements(id, ct);
        var avatarOf = await db.LoadAvatarsAsync([id], now, ct);
        var titleOf = await db.LoadTitlesAsync([id], now, ct);
        var parts = await db.AvatarParts.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Layer).ThenBy(p => p.SortOrder).ThenBy(p => p.Code).ToListAsync(ct);
        var titles = await db.ProfileTitles.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Code).ToListAsync(ct);
        return Ok(new AppearanceSnapshot(profile?.Username ?? "", profile is not null, Stored(avatar, id), avatarOf(id), Svg(avatarOf(id)), profile?.SelectedTitleCode,
            titleOf(id).Name, Version(profile, avatar), parts.Select(p => new AvatarPartDto(p.Id, p.Code, p.Name, p.Layer, p.AssetKey,
                p.PrimaryColorHex, p.SecondaryColorHex, p.UnlockSource, p.ShopItemCode,
                AvatarProfileService.IsPartUnlocked(p, owned, achievements), false)).ToList(),
            titles.Select(t => new ProfileTitleDto(t.Code, t.Name, t.Description, t.UnlockSource, TitleUnlocked(t, owned), t.Code == titleOf(id).Code)).ToList()));
    }

    [HttpPost("/api/admin/users/{id:guid}/profile/username")]
    public Task<IActionResult> ModerateUsername(Guid id, UserChange request, CancellationToken ct) => ChangeUser(id, request, "USER_USERNAME_MODERATE", ct);
    [HttpPut("/api/admin/users/{id:guid}/profile/avatar")]
    public Task<IActionResult> SetAvatar(Guid id, UserChange request, CancellationToken ct) => ChangeUser(id, request, "USER_AVATAR_UPDATE", ct);
    [HttpPost("/api/admin/users/{id:guid}/profile/avatar/reset")]
    public Task<IActionResult> ResetAvatar(Guid id, UserChange request, CancellationToken ct) => ChangeUser(id, request, "USER_AVATAR_RESET", ct);
    [HttpPut("/api/admin/users/{id:guid}/profile/title")]
    public Task<IActionResult> SetTitle(Guid id, UserChange request, CancellationToken ct) => ChangeUser(id, request, "USER_TITLE_UPDATE", ct);

    private IActionResult Changed() => Problem(title: "APPEARANCE_CHANGED", detail: "Hồ sơ hoặc danh mục vừa thay đổi. Tải lại trước khi thao tác.", statusCode: 409);
    private async Task<IActionResult?> Replay(Guid key, string action, string type, Guid target, string signature, CancellationToken ct)
    {
        var receipt = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == key, ct);
        if (receipt is null) return null;
        if (receipt.ActorUserId == User.GetUserId() && receipt.Action == action && receipt.EntityType == type && receipt.EntityId == target.ToString() && receipt.MetadataJson is not null)
        {
            using var json = JsonDocument.Parse(receipt.MetadataJson);
            if (json.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature) return NoContent();
        }
        return Problem(title: "APPEARANCE_KEY_REUSED", detail: "Mã thao tác đã được dùng cho một yêu cầu khác.", statusCode: 409);
    }
    private void Audit(Guid key, string action, string type, Guid target, string signature, string reason, object before, object after, string? name = null)
    {
        var now = clock.UtcNow;
        db.AuditLogs.Add(new AuditLog { Id = key, ActorUserId = User.GetUserId(), Action = action, EntityType = type, EntityId = target.ToString(),
            CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            MetadataJson = JsonSerializer.Serialize(new { request = signature, reason, name, before, after }) });
    }
    private async Task<IActionResult> Save(Guid key, string action, string type, Guid target, string signature, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            if (await Replay(key, action, type, target, signature, ct) is { } replay) return replay;
            if (ex is DbUpdateConcurrencyException) return Changed();
            if (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" } ||
                ex.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true)
                return Problem(title: "APPEARANCE_CONFLICT", detail: "Tên người dùng hoặc hồ sơ vừa được một yêu cầu khác sử dụng. Tải lại và thử tên khác.", statusCode: 409);
            throw;
        }
        return NoContent();
    }

    private async Task<IActionResult> ChangeUser(Guid id, UserChange request, string action, CancellationToken ct)
    {
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is < 5 or > 300 || request.IdempotencyKey == Guid.Empty || string.IsNullOrEmpty(request.Version))
            return Problem(title: "INVALID_APPEARANCE_CHANGE", detail: "Cần lý do từ 5 đến 300 ký tự, phiên bản hồ sơ và mã thao tác.", statusCode: 400);
        var username = action != "USER_USERNAME_MODERATE" || string.IsNullOrWhiteSpace(request.Username) ? null : request.Username.Trim().ToLowerInvariant();
        var titleCode = action != "USER_TITLE_UPDATE" || string.IsNullOrWhiteSpace(request.TitleCode) ? null : request.TitleCode.Trim();
        var signature = JsonSerializer.Serialize(new { reason, request.Version, username, avatar = action == "USER_AVATAR_UPDATE" ? request.Avatar : null, titleCode });
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay(request.IdempotencyKey, action, "User", id, signature, ct) is { } replay) return replay;
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
            var profile = await db.UserProfileCustomizations.FirstOrDefaultAsync(p => p.UserId == id, ct);
            var avatar = await db.UserAvatars.FirstOrDefaultAsync(a => a.UserId == id, ct);
            if (await db.UserPrivacyCompliances.AnyAsync(p => p.UserId == id && p.AnonymizedAtUtc != null, ct))
                return Problem(title: "ALREADY_ANONYMIZED", detail: "Không thể thay đổi hồ sơ tài khoản đã ẩn danh.", statusCode: 400);
            if (Version(profile, avatar) != request.Version)
                return await Replay(request.IdempotencyKey, action, "User", id, signature, ct) ?? Changed();
            var nextUsername = username ?? $"learner_{Guid.NewGuid():N}"[..24];
            var before = State(profile, avatar, id);
            var now = clock.UtcNow;
            if (action == "USER_USERNAME_MODERATE")
            {
                var check = PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(nextUsername, true);
                if (!check.IsAllowed) return Problem(title: "INVALID_APPEARANCE_USERNAME", detail: check.ErrorMessageVi, statusCode: 400);
                if (await ProfileModeration.IsUsernameRejectedAsync(db, id, nextUsername, ct))
                    return Problem(title: "USERNAME_MODERATED", detail: "Tên này đã bị kiểm duyệt với tài khoản này. Hãy chọn tên khác.", statusCode: 400);
                if (await db.UserProfileCustomizations.IgnoreQueryFilters().AnyAsync(p => p.UserId != id && p.Username == nextUsername, ct))
                    return Problem(title: "USERNAME_TAKEN", detail: "Tên người dùng này đã được sử dụng.", statusCode: 409);
                if (profile?.Username == nextUsername) return Problem(title: "APPEARANCE_UNCHANGED", detail: "Tên mới trùng tên hiện tại.", statusCode: 400);
            }
            if (action is "USER_USERNAME_MODERATE" or "USER_TITLE_UPDATE")
            {
                if (action == "USER_TITLE_UPDATE" && titleCode is not null)
                {
                    var title = await db.ProfileTitles.AsNoTracking().FirstOrDefaultAsync(t => t.Code == titleCode && t.IsActive, ct);
                    if (title is null || !TitleUnlocked(title, await Owned(id, now, ct)))
                        return Problem(title: "APPEARANCE_TITLE_UNAVAILABLE", detail: "Danh hiệu đã bị ẩn hoặc người dùng chưa sở hữu. Cấp bù ở Kho đồ nếu cần.", statusCode: 400);
                }
                if (action == "USER_TITLE_UPDATE" && profile?.SelectedTitleCode == titleCode)
                    return Problem(title: "APPEARANCE_UNCHANGED", detail: "Danh hiệu chưa thay đổi.", statusCode: 400);
                if (profile is null)
                {
                    profile = new UserProfileCustomization { UserId = id, Username = nextUsername, SelectedTitleCode = "title_learner",
                        FriendCode = ProfileContentFilter.GenerateFriendCode(), Visibility = ProfileVisibility.Private, CreatedAt = now, UpdatedAt = now };
                    db.UserProfileCustomizations.Add(profile);
                }
                if (action == "USER_USERNAME_MODERATE") profile.Username = nextUsername;
                else profile.SelectedTitleCode = titleCode;
                profile.MarkUpdated(now);
            }
            if (action is "USER_AVATAR_RESET" or "USER_AVATAR_UPDATE")
            {
                var look = action == "USER_AVATAR_RESET" ? new UpdateAvatarRequest("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none") : request.Avatar;
                if (look is null) return Problem(title: "INVALID_APPEARANCE_CHANGE", detail: "Cần đủ các lớp avatar.", statusCode: 400);
                var selections = new (AvatarLayerType Layer, string? Code)[] { (AvatarLayerType.Background, look.BackgroundCode),
                    (AvatarLayerType.Body, look.BodyCode), (AvatarLayerType.Face, look.FaceCode), (AvatarLayerType.Hair, look.HairCode),
                    (AvatarLayerType.Hat, look.HatCode ?? "hat_none"), (AvatarLayerType.Accessory, look.AccessoryCode ?? "acc_none"), (AvatarLayerType.Frame, look.FrameCode ?? "frame_none") };
                var parts = await db.AvatarParts.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);
                var owned = await Owned(id, now, ct);
                var achievements = await Achievements(id, ct);
                if (selections.Any(s => !parts.Any(p => p.Layer == s.Layer && p.Code == s.Code?.Trim() && AvatarProfileService.IsPartUnlocked(p, owned, achievements))))
                    return Problem(title: "APPEARANCE_PART_UNAVAILABLE", detail: "Một lớp avatar đã bị ẩn, không hợp lệ hoặc chưa được mở khóa.", statusCode: 400);
                var next = new AvatarConfigDto(selections[0].Code!.Trim(), selections[1].Code!.Trim(), selections[2].Code!.Trim(), selections[3].Code!.Trim(),
                    selections[4].Code!.Trim(), selections[5].Code!.Trim(), selections[6].Code!.Trim());
                if (avatar is not null && Stored(avatar, id) == next) return Problem(title: "APPEARANCE_UNCHANGED", detail: "Avatar chưa thay đổi.", statusCode: 400);
                if (avatar is null) { avatar = new UserAvatar { UserId = id, CreatedAt = now }; db.UserAvatars.Add(avatar); }
                (avatar.BackgroundCode, avatar.BodyCode, avatar.FaceCode, avatar.HairCode, avatar.HatCode, avatar.AccessoryCode, avatar.FrameCode) =
                    (next.BackgroundCode, next.BodyCode, next.FaceCode, next.HairCode, next.HatCode, next.AccessoryCode, next.FrameCode);
                avatar.MarkUpdated(now);
            }
            Audit(request.IdempotencyKey, action, "User", id, signature, reason, before, State(profile, avatar, id));
            return await Save(request.IdempotencyKey, action, "User", id, signature, ct);
        });
    }

    private static CatalogEntry Part(AvatarPart p) => new(p.Id, p.Code, p.Name, "", (int)p.Layer, p.AssetKey, p.UnlockSource,
        p.ShopItemCode, p.IsDefault, p.SortOrder, p.IsActive, p.IsDeleted, Hash(new { p.Name, p.SortOrder, p.IsActive, p.UpdatedAt, p.IsDeleted }));
    private static CatalogEntry Title(ProfileTitle t) => new(t.Id, t.Code, t.Name, t.Description, null, "", t.UnlockSource,
        t.ShopItemCode, t.IsDefault, t.SortOrder, t.IsActive, t.IsDeleted, Hash(new { t.Name, t.Description, t.SortOrder, t.IsActive, t.UpdatedAt, t.IsDeleted }));
    [HttpGet("parts")]
    public async Task<IActionResult> Parts(CancellationToken ct) => Ok((await db.AvatarParts.IgnoreQueryFilters().AsNoTracking()
        .OrderBy(p => p.Layer).ThenBy(p => p.SortOrder).ThenBy(p => p.Code).ToListAsync(ct)).Select(Part));
    [HttpGet("titles")]
    public async Task<IActionResult> Titles(CancellationToken ct) => Ok((await db.ProfileTitles.IgnoreQueryFilters().AsNoTracking()
        .OrderBy(t => t.SortOrder).ThenBy(t => t.Code).ToListAsync(ct)).Select(Title));
    [HttpPut("parts/{id:guid}")]
    public Task<IActionResult> UpdatePart(Guid id, CatalogChange request, CancellationToken ct) => ChangeCatalog(id, request, false, ct);
    [HttpPut("titles/{id:guid}")]
    public Task<IActionResult> UpdateTitle(Guid id, CatalogChange request, CancellationToken ct) => ChangeCatalog(id, request, true, ct);

    private async Task<IActionResult> ChangeCatalog(Guid id, CatalogChange request, bool title, CancellationToken ct)
    {
        var name = request.Name?.Trim() ?? "";
        var description = request.Description?.Trim() ?? "";
        var reason = request.Reason?.Trim() ?? "";
        if (name.Length is < 1 or > 120 || description.Length > 300 || (!title && description.Length > 0) || request.SortOrder is < 0 or > 10000 ||
            reason.Length is < 5 or > 300 || request.IdempotencyKey == Guid.Empty || string.IsNullOrEmpty(request.Version))
            return Problem(title: "INVALID_APPEARANCE_CATALOG", detail: "Kiểm tra tên, mô tả, thứ tự, lý do và phiên bản lựa chọn.", statusCode: 400);
        var action = title ? "PROFILE_TITLE_UPDATE" : "AVATAR_PART_UPDATE";
        var type = title ? "ProfileTitle" : "AvatarPart";
        var signature = JsonSerializer.Serialize(new { name, description, request.SortOrder, request.IsActive, reason, request.Version });
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay(request.IdempotencyKey, action, type, id, signature, ct) is { } replay) return replay;
            var part = title ? null : await db.AvatarParts.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == id, ct);
            var profileTitle = title ? await db.ProfileTitles.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == id, ct) : null;
            if (part is null && profileTitle is null) return NotFound();
            var entry = part is not null ? Part(part) : Title(profileTitle!);
            if (entry.IsDeleted) return Problem(title: "APPEARANCE_CATALOG_DELETED", detail: "Lựa chọn đã bị xóa, không thể chỉnh sửa.", statusCode: 400);
            if (entry.Version != request.Version)
                return await Replay(request.IdempotencyKey, action, type, id, signature, ct) ?? Changed();
            if (entry.IsDefault && !request.IsActive) return Problem(title: "APPEARANCE_DEFAULT_PROTECTED", detail: "Không thể ẩn lựa chọn cơ bản dùng làm giá trị dự phòng.", statusCode: 400);
            if (entry.Name == name && entry.Description == description && entry.SortOrder == request.SortOrder && entry.IsActive == request.IsActive)
                return Problem(title: "APPEARANCE_UNCHANGED", detail: "Lựa chọn chưa thay đổi.", statusCode: 400);
            var before = new { name = entry.Name, description = entry.Description, sortOrder = entry.SortOrder, isActive = entry.IsActive };
            if (part is not null) { part.Name = name; part.SortOrder = request.SortOrder; part.IsActive = request.IsActive; part.MarkUpdated(clock.UtcNow); }
            else { profileTitle!.Name = name; profileTitle.Description = description; profileTitle.SortOrder = request.SortOrder; profileTitle.IsActive = request.IsActive; profileTitle.MarkUpdated(clock.UtcNow); }
            Audit(request.IdempotencyKey, action, type, id, signature, reason, before, new { name, description, sortOrder = request.SortOrder, isActive = request.IsActive }, entry.Code);
            return await Save(request.IdempotencyKey, action, type, id, signature, ct);
        });
    }
}
