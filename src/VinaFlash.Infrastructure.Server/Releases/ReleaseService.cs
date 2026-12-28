using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Infrastructure.Server.Releases;

public interface IReleaseService
{
    /// <summary>Đã từng lấy danh sách từ GitHub về chưa. Chưa thì máy chủ phải trả lời y như trước khi có trang Phiên bản.</summary>
    Task<bool> HasDataAsync(CancellationToken ct);
    Task<LatestAnswer> LatestAsync(string? platform, string? version, CancellationToken ct);

    /// <summary>Lấy lại từ GitHub. Không ép thì chỉ lấy khi dữ liệu đã cũ và không ai khác đang lấy.</summary>
    Task<bool> SyncAsync(bool force, CancellationToken ct);
    Task<ReleaseBoard> BoardAsync(CancellationToken ct);
    Task<int> WaitingAsync(CancellationToken ct);

    Task<Result<bool>> SetStateAsync(Guid adminId, Guid id, SaveReleaseState request, string? ip, CancellationToken ct);
    Task<Result<string>> RevertAsync(Guid adminId, Guid id, string? reason, string? ip, CancellationToken ct);
    Task<Result<bool>> SaveNotesAsync(Guid adminId, string version, SaveReleaseNotes request, string? ip, CancellationToken ct);
    Task<Result<bool>> SaveSupportAsync(Guid adminId, string platform, SaveSupport request, string? ip, CancellationToken ct);
    Task<Result<bool>> SaveNudgeAsync(Guid adminId, string platform, SaveNudge request, string? ip, CancellationToken ct);
    Task SaveSettingsAsync(Guid adminId, ReleaseSettings settings, string? ip, CancellationToken ct);
    Task<Result<Guid>> SaveStoreAsync(Guid adminId, Guid? id, SaveStore request, string? ip, CancellationToken ct);
    Task<bool> DeleteStoreAsync(Guid adminId, Guid id, string? ip, CancellationToken ct);

    Task<IReadOnlyList<PublicRelease>> PublicReleasesAsync(CancellationToken ct);
    Task<IReadOnlyList<PublicSupport>> PublicSupportAsync(CancellationToken ct);
    Task<IReadOnlyList<PublicStore>> PublicStoresAsync(CancellationToken ct);
}

/// <summary>Bản nào được báo cho người dùng, trên hệ máy nào. GitHub giữ tệp, bảng này giữ quyết định.</summary>
public sealed class ReleaseService : IReleaseService
{
    public const int MinReason = 5;
    private static readonly TimeSpan SyncEvery = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);
    private static readonly SemaphoreSlim SyncLock = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _clients;
    private readonly SettingsSnapshot _settings;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;

    public ReleaseService(AppDbContext db, IHttpClientFactory clients, SettingsSnapshot settings, IAuditLogService audit, IDateTimeProvider clock) =>
        (_db, _clients, _settings, _audit, _clock) = (db, clients, settings, audit, clock);

    // ---- App hỏi bản mới ----

    public Task<bool> HasDataAsync(CancellationToken ct) => _db.AppReleases.AnyAsync(ct);

    public async Task<LatestAnswer> LatestAsync(string? platform, string? version, CancellationToken ct)
    {
        var live = await LiveAsync(ct);
        if (platform is null || !PlatformDefaults.All.Contains(platform))
        {
            string? highest = Highest(live)?.Version;
            return new LatestAnswer(highest, live.Where(r => r.Version == highest).Select(r => r.Platform).OrderBy(PlatformOrder).ToList());
        }

        var current = Highest(live.Where(r => r.Platform == platform));
        if (current is null) return new LatestAnswer(null, [], new AppUpdateAdvice("none"));

        var support = await _db.AppPlatformSupports.AsNoTracking().FirstOrDefaultAsync(s => s.Platform == platform, ct);
        // Bản đang báo có thể vừa bị giữ lại sau khi đặt mức này: không ai bị bắt cập nhật lên bản không tồn tại
        string? minimum = support?.MinimumVersion is { } wanted && !AppVersion.IsNewer(wanted, current.Version) ? wanted : null;
        bool outdated = !AppVersion.IsValid(version) || AppVersion.IsNewer(current.Version, version);
        bool below = minimum is not null && AppVersion.IsValid(version) && AppVersion.IsNewer(minimum, version);
        string level = !outdated ? "none" : below ? Name(support!.Nudge) : "gentle";
        var files = Files(current).Select(f => (Kind: AppFileKind.Of(f.Name), File: f)).Where(f => f.Kind is not null)
            .Select(f => new AppFileDto(f.Kind!, f.File.Url, f.File.Size, f.File.Sha256)).ToList();
        var stores = await _db.StoreListings.AsNoTracking().Where(s => s.Platform == platform && s.State == StoreListingState.Open && s.Link != null)
            .OrderBy(s => s.Name).Select(s => new AppStoreDto(s.Name, s.Link!, s.Version)).ToListAsync(ct);
        return new LatestAnswer(current.Version, [platform], new AppUpdateAdvice(level, minimum, below ? support!.NudgeVi : null, below ? support!.NudgeEn : null,
            current.NotesVi ?? current.SourceNotes, current.NotesEn), files, stores);
    }

    private async Task<List<AppRelease>> LiveAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var rows = await _db.AppReleases.AsNoTracking()
            .Where(r => r.State == AppReleaseState.Announced && (r.AnnounceAtUtc == null || r.AnnounceAtUtc <= now)).ToListAsync(ct);
        return rows.Where(r => Files(r).Count > 0).ToList();
    }

    private static AppRelease? Highest(IEnumerable<AppRelease> rows) => rows.Aggregate((AppRelease?)null, (best, row) => best is null || AppVersion.IsNewer(row.Version, best.Version) ? row : best);

    private static IReadOnlyList<ReleaseFile> Files(AppRelease row)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ReleaseFile>>(row.FilesJson, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string Name(UpdateNudge nudge) => nudge.ToString().ToLowerInvariant();

    // ---- Lấy từ GitHub ----

    public async Task<bool> SyncAsync(bool force, CancellationToken ct)
    {
        var state = await SyncStateAsync(ct);
        var now = _clock.UtcNow;
        if (!force && state.LastTryUtc is { } tried && now - tried < (state.Failed ? RetryAfter : SyncEvery)) return !state.Failed;
        if (!await SyncLock.WaitAsync(force ? TimeSpan.FromSeconds(15) : TimeSpan.Zero, ct)) return !state.Failed;
        try
        {
            var found = await GitHubReleases.FetchAsync(_clients.CreateClient(), ct);
            if (found is not null) await StoreAsync(found, ct);
            await SaveSettingAsync(ReleaseSync.SettingKey, new ReleaseSync(found is null ? state.LastSuccessUtc : now, now, found is null), "Lần lấy bản phát hành gần nhất", ct);
            await _db.SaveChangesAsync(ct);
            return found is not null;
        }
        catch (DbUpdateException) when (!force)
        {
            // Máy chủ khác vừa ghi cùng bản này. App vẫn phải nhận được câu trả lời từ dữ liệu đang có
            _db.ChangeTracker.Clear();
            return false;
        }
        finally
        {
            SyncLock.Release();
        }
    }

    private async Task StoreAsync(GitHubReleaseList found, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var known = await _db.AppReleases.ToListAsync(ct);
        bool first = known.Count == 0;
        bool auto = (await SettingsAsync(ct)).AutoAnnounce;
        var seen = new HashSet<(string, string)>();

        foreach (var release in found.Items)
        {
            foreach (var (platform, files) in release.Files)
            {
                seen.Add((release.Version, platform));
                string json = JsonSerializer.Serialize(files, Json);
                var row = known.FirstOrDefault(r => r.Version == release.Version && r.Platform == platform);
                if (row is null)
                {
                    // Bản đang bị giữ hay thu hồi mà vừa có thêm tệp cho hệ khác thì hệ đó cũng phải chờ người xem
                    bool held = known.Any(r => r.Version == release.Version && r.State is AppReleaseState.Held or AppReleaseState.Recalled);
                    var sibling = known.FirstOrDefault(r => r.Version == release.Version);
                    row = new AppRelease
                    {
                        Version = release.Version, Platform = platform, CreatedAt = now, UpdatedAt = now,
                        State = first || auto && !held ? AppReleaseState.Announced : AppReleaseState.New,
                        NotesVi = sibling?.NotesVi, NotesEn = sibling?.NotesEn
                    };
                    known.Add(row);
                    _db.AppReleases.Add(row);
                }

                // Không đổi UpdatedAt: số lượt tải đổi liên tục, không được coi là người khác vừa sửa
                (row.FilesJson, row.SourceNotes, row.PageUrl, row.PublishedAtUtc) = (json, release.Notes, release.PageUrl, release.PublishedAtUtc);
            }
        }

        if (!found.IsComplete) return;
        foreach (var row in known.Where(r => !seen.Contains((r.Version, r.Platform)))) row.FilesJson = "[]";
    }

    private async Task<ReleaseSettings> SettingsAsync(CancellationToken ct) => Read<ReleaseSettings>(await _settings.GetAsync(ReleaseSettings.SettingKey, ct)) ?? new();
    private async Task<ReleaseSync> SyncStateAsync(CancellationToken ct) => Read<ReleaseSync>(await _settings.GetAsync(ReleaseSync.SettingKey, ct)) ?? new();

    private static T? Read<T>(string? json) where T : class
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task SaveSettingAsync<T>(string key, T value, string description, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var row = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null) _db.AppSettings.Add(row = new AppSetting { Key = key, Description = description, CreatedAt = now });
        row.ValueJson = JsonSerializer.Serialize(value, Json);
        row.MarkUpdated(now);
    }

    // ---- Trang quản trị ----

    public async Task<int> WaitingAsync(CancellationToken ct) => await _db.AppReleases.Where(r => r.State == AppReleaseState.New).Select(r => r.Version).Distinct().CountAsync(ct);

    public async Task<ReleaseBoard> BoardAsync(CancellationToken ct)
    {
        var rows = await _db.AppReleases.AsNoTracking().ToListAsync(ct);
        var live = await LiveAsync(ct);
        var current = PlatformDefaults.All.ToDictionary(p => p, p => Highest(live.Where(r => r.Platform == p)));
        var support = await SupportAsync(ct);
        var now = _clock.UtcNow;

        var cards = PlatformDefaults.All.Select(p => new PlatformCard(p, Stage(rows, current[p], support[p]), current[p]?.Version, current[p]?.PublishedAtUtc,
            current[p] is { } row ? Files(row) : [], support[p])).ToList();
        var list = rows.Select(r => new ReleaseRow(r.Id, r.Version, r.Platform,
                r.State == AppReleaseState.Announced && r.AnnounceAtUtc > now ? "scheduled" : r.State.ToString().ToLowerInvariant(), current[r.Platform]?.Id == r.Id,
                r.PublishedAtUtc, r.AnnounceAtUtc, r.Reason, r.NotesVi, r.NotesEn, r.SourceNotes, Files(r), r.PageUrl, r.UpdatedAt))
            .OrderByDescending(r => r.PublishedAtUtc).ThenBy(r => PlatformOrder(r.Platform)).ToList();
        var stores = await _db.StoreListings.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new StoreRow(s.Id, s.Name, s.Platform, s.Version, s.SubmittedOn, s.State, s.Link, s.Note, s.UpdatedAt)).ToListAsync(ct);
        return new ReleaseBoard(cards, list, stores, await SettingsAsync(ct), await SyncStateAsync(ct), now);
    }

    private static int PlatformOrder(string platform) => PlatformDefaults.All.ToList().IndexOf(platform);

    private static string Stage(List<AppRelease> rows, AppRelease? current, PlatformSupport support) =>
        current is not null ? support.IsBeta ? "beta" : "released" : rows.Any(r => r.Platform == support.Platform) ? "paused" : "none";

    private async Task<Dictionary<string, PlatformSupport>> SupportAsync(CancellationToken ct)
    {
        var rows = await _db.AppPlatformSupports.AsNoTracking().ToDictionaryAsync(s => s.Platform, ct);
        return PlatformDefaults.All.ToDictionary(p => p, p => rows.TryGetValue(p, out var s)
            ? new PlatformSupport(p, s.MinOs, s.TestedOs, s.EndsOn, s.NoteVi, s.NoteEn, s.IsBeta, s.MinimumVersion, Name(s.Nudge), s.NudgeVi, s.NudgeEn, s.UpdatedAt)
            : new PlatformSupport(p, PlatformDefaults.MinOs(p), null, null, null, null, PlatformDefaults.IsBeta(p), null, Name(UpdateNudge.Gentle), null, null, null));
    }

    private static Result<T> Fail<T>(string code, string message) => Result<T>.Failure(code, message);
    private static Result<T> Changed<T>() => Fail<T>("DATA_CHANGED", "Người khác vừa đổi mục này. Bạn tải lại trang rồi làm lại nhé.");
    private static Result<T> NoReason<T>() => Fail<T>("REASON_REQUIRED", $"Bắt buộc nhập lý do, từ {MinReason} đến 300 ký tự.");
    private static bool IsReason(string? reason) => reason?.Trim() is { Length: >= MinReason and <= 300 };
    // Giờ không ghi múi là giờ UTC do chính máy chủ này đưa ra
    private static bool IsStale(DateTime saved, DateTime? seen) =>
        seen is { } at && Math.Abs((saved - (at.Kind == DateTimeKind.Unspecified ? at : at.ToUniversalTime())).TotalMilliseconds) > 1;

    private static string? Clean(string? text) => text?.Trim() is { Length: > 0 } value ? value : null;

    public async Task<Result<bool>> SetStateAsync(Guid adminId, Guid id, SaveReleaseState request, string? ip, CancellationToken ct)
    {
        var row = await _db.AppReleases.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (row is null) return Fail<bool>("RELEASE_NOT_FOUND", "Không tìm thấy bản này.");
        if (IsStale(row.UpdatedAt, request.UpdatedAtUtc)) return Changed<bool>();
        if (request.State is not (AppReleaseState.Announced or AppReleaseState.Held or AppReleaseState.Recalled)) return Fail<bool>("INVALID_STATE", "Không chuyển được về trạng thái này.");
        if (request.State != AppReleaseState.Announced && !IsReason(request.Reason)) return NoReason<bool>();

        var now = _clock.UtcNow;
        DateTime? at = request.State == AppReleaseState.Announced ? request.AnnounceAtUtc?.ToUniversalTime() : null;
        if (at <= now) return Fail<bool>("INVALID_SCHEDULE", "Giờ báo phải ở tương lai.");
        if (request.State == AppReleaseState.Announced && Files(row).Count == 0) return Fail<bool>("RELEASE_NO_FILES", "Bản này không còn tệp cài trên GitHub nên không báo được.");

        var before = new { state = row.State.ToString(), announceAt = row.AnnounceAtUtc };
        (row.State, row.AnnounceAtUtc, row.Reason) = (request.State, at, request.State == AppReleaseState.Announced ? null : Clean(request.Reason));
        row.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "RELEASE_STATE", "AppRelease", $"{row.Version} {row.Platform}",
            new { row.Version, row.Platform, before, after = new { state = row.State.ToString(), announceAt = row.AnnounceAtUtc }, reason = Clean(request.Reason) }, ip, ct);
        return Result<bool>.Success(true);
    }

    /// <summary>App không tự hạ bản được. Việc này chỉ ngừng báo bản lỗi và bảo đảm bản liền trước đang được báo.</summary>
    public async Task<Result<string>> RevertAsync(Guid adminId, Guid id, string? reason, string? ip, CancellationToken ct)
    {
        if (!IsReason(reason)) return NoReason<string>();
        var row = await _db.AppReleases.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (row is null) return Fail<string>("RELEASE_NOT_FOUND", "Không tìm thấy bản này.");
        var others = await _db.AppReleases.Where(r => r.Platform == row.Platform && r.Id != id).ToListAsync(ct);
        var earlier = Highest(others.Where(r => r.State != AppReleaseState.Recalled && Files(r).Count > 0 && AppVersion.IsNewer(row.Version, r.Version)));
        if (earlier is null) return Fail<string>("NO_EARLIER_VERSION", "Hệ máy này không có bản cũ hơn để quay về.");

        var now = _clock.UtcNow;
        var before = new { state = row.State.ToString(), earlier = earlier.State.ToString() };
        // Bản mới hơn nữa mà còn đang báo thì trang tải vẫn hiện bản đó, nên phải giữ lại cả chúng
        foreach (var newer in others.Append(row).Where(r => r.State == AppReleaseState.Announced && AppVersion.IsNewer(r.Version, earlier.Version)))
        {
            (newer.State, newer.AnnounceAtUtc, newer.Reason) = (AppReleaseState.Held, null, Clean(reason));
            newer.MarkUpdated(now);
        }
        if (earlier.State != AppReleaseState.Announced || earlier.AnnounceAtUtc > now)
        {
            (earlier.State, earlier.AnnounceAtUtc, earlier.Reason) = (AppReleaseState.Announced, null, null);
            earlier.MarkUpdated(now);
        }
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "RELEASE_REVERT", "AppRelease", $"{row.Version} {row.Platform}",
            new { row.Version, row.Platform, before, after = new { state = row.State.ToString(), currentVersion = earlier.Version }, reason = Clean(reason) }, ip, ct);
        return Result<string>.Success(earlier.Version);
    }

    /// <summary>Nội dung có gì mới thuộc về phiên bản, nên ghi cho mọi hệ máy của bản đó.</summary>
    public async Task<Result<bool>> SaveNotesAsync(Guid adminId, string version, SaveReleaseNotes request, string? ip, CancellationToken ct)
    {
        string? vi = Clean(request.NotesVi), en = Clean(request.NotesEn);
        if (vi?.Length > 8000 || en?.Length > 8000) return Fail<bool>("TEXT_TOO_LONG", "Nội dung dài quá 8000 ký tự.");
        var rows = await _db.AppReleases.Where(r => r.Version == version).ToListAsync(ct);
        if (rows.Count == 0) return Fail<bool>("RELEASE_NOT_FOUND", "Không tìm thấy bản này.");
        if (IsStale(rows.Max(r => r.UpdatedAt), request.UpdatedAtUtc)) return Changed<bool>();

        var before = new { notesVi = rows[0].NotesVi, notesEn = rows[0].NotesEn };
        var now = _clock.UtcNow;
        foreach (var row in rows)
        {
            (row.NotesVi, row.NotesEn) = (vi, en);
            row.MarkUpdated(now);
        }
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "RELEASE_NOTES", "AppRelease", version, new { version, before, after = new { notesVi = vi, notesEn = en } }, ip, ct);
        return Result<bool>.Success(true);
    }

    private async Task<AppPlatformSupport> SupportRowAsync(string platform, CancellationToken ct)
    {
        var row = await _db.AppPlatformSupports.FirstOrDefaultAsync(s => s.Platform == platform, ct);
        if (row is not null) return row;
        row = new AppPlatformSupport { Platform = platform, MinOs = PlatformDefaults.MinOs(platform), IsBeta = PlatformDefaults.IsBeta(platform), CreatedAt = _clock.UtcNow };
        _db.AppPlatformSupports.Add(row);
        return row;
    }

    private async Task<Result<bool>> SaveSupportRowAsync(Guid adminId, string platform, DateTime? seen, string action, Func<AppPlatformSupport, object> view,
        Action<AppPlatformSupport> change, string? ip, CancellationToken ct)
    {
        var row = await SupportRowAsync(platform, ct);
        if (_db.Entry(row).State != EntityState.Added && IsStale(row.UpdatedAt, seen)) return Changed<bool>();
        var before = view(row);
        change(row);
        row.MarkUpdated(_clock.UtcNow);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            return Changed<bool>();
        }
        await _audit.RecordAsync(adminId, action, "AppPlatform", platform, new { platform, before, after = view(row) }, ip, ct);
        return Result<bool>.Success(true);
    }

    public Task<Result<bool>> SaveSupportAsync(Guid adminId, string platform, SaveSupport request, string? ip, CancellationToken ct)
    {
        if (!PlatformDefaults.All.Contains(platform)) return Task.FromResult(Fail<bool>("INVALID_PLATFORM", "Không có hệ máy này."));
        if (request.MinOs?.Length > 40 || request.TestedOs?.Length > 40 || request.NoteVi?.Length > 500 || request.NoteEn?.Length > 500)
        {
            return Task.FromResult(Fail<bool>("TEXT_TOO_LONG", "Nội dung quá dài."));
        }
        return SaveSupportRowAsync(adminId, platform, request.UpdatedAtUtc, "PLATFORM_SUPPORT", s => new { s.MinOs, s.TestedOs, s.EndsOn, s.NoteVi, s.NoteEn, s.IsBeta }, row =>
        {
            (row.MinOs, row.TestedOs, row.EndsOn) = (Clean(request.MinOs), Clean(request.TestedOs), request.EndsOn);
            (row.NoteVi, row.NoteEn, row.IsBeta) = (Clean(request.NoteVi), Clean(request.NoteEn), request.IsBeta);
        }, ip, ct);
    }

    public async Task<Result<bool>> SaveNudgeAsync(Guid adminId, string platform, SaveNudge request, string? ip, CancellationToken ct)
    {
        if (!PlatformDefaults.All.Contains(platform)) return Fail<bool>("INVALID_PLATFORM", "Không có hệ máy này.");
        if (!Enum.IsDefined(request.Nudge)) return Fail<bool>("INVALID_STATE", "Mức nhắc không hợp lệ.");
        if (request.NudgeVi?.Length > 240 || request.NudgeEn?.Length > 240) return Fail<bool>("TEXT_TOO_LONG", "Lời nhắn dài quá 240 ký tự.");
        string? minimum = Clean(request.MinimumVersion)?.TrimStart('v', 'V');
        if (minimum is not null)
        {
            if (!AppVersion.IsValid(minimum)) return Fail<bool>("INVALID_VERSION", "Phiên bản phải có dạng 1.5.0.");
            var current = Highest((await LiveAsync(ct)).Where(r => r.Platform == platform));
            if (current is null || AppVersion.IsNewer(minimum, current.Version))
            {
                return Fail<bool>("MINIMUM_TOO_HIGH", "Phiên bản thấp nhất không được cao hơn bản đang báo, nếu không người dùng bị khóa mà chưa có bản để cập nhật.");
            }
        }
        else if (request.Nudge != UpdateNudge.Gentle)
        {
            return Fail<bool>("INVALID_VERSION", "Bạn cần điền phiên bản thấp nhất trước khi chọn mức nhắc này.");
        }

        return await SaveSupportRowAsync(adminId, platform, request.UpdatedAtUtc, "PLATFORM_NUDGE", s => new { s.MinimumVersion, nudge = Name(s.Nudge), s.NudgeVi, s.NudgeEn }, row =>
            (row.MinimumVersion, row.Nudge, row.NudgeVi, row.NudgeEn) = (minimum, request.Nudge, Clean(request.NudgeVi), Clean(request.NudgeEn)), ip, ct);
    }

    public async Task SaveSettingsAsync(Guid adminId, ReleaseSettings settings, string? ip, CancellationToken ct)
    {
        var before = await SettingsAsync(ct);
        await SaveSettingAsync(ReleaseSettings.SettingKey, settings, "Cách xử lý bản phát hành mới", ct);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "RELEASE_SETTINGS", "AppSetting", ReleaseSettings.SettingKey, new { before, after = settings }, ip, ct);
    }

    public async Task<Result<Guid>> SaveStoreAsync(Guid adminId, Guid? id, SaveStore request, string? ip, CancellationToken ct)
    {
        string? name = Clean(request.Name), link = Clean(request.Link), version = Clean(request.Version), note = Clean(request.Note);
        if (name is null || name.Length > 80) return Fail<Guid>("INVALID_NAME", "Tên cửa hàng cần từ 1 đến 80 ký tự.");
        if (!PlatformDefaults.All.Contains(request.Platform ?? "") || !Enum.IsDefined(request.State)) return Fail<Guid>("INVALID_PLATFORM", "Hệ máy hoặc trạng thái không hợp lệ.");
        if (link is not null && !SafeLink.IsHttps(link)) return Fail<Guid>("INVALID_LINK", "Đường dẫn phải bắt đầu bằng https.");
        if (request.State == StoreListingState.Open && link is null) return Fail<Guid>("LINK_REQUIRED", "Cửa hàng đang mở thì cần có đường dẫn để trang tải hiện nút.");
        if (version?.Length > 32 || note?.Length > 500) return Fail<Guid>("TEXT_TOO_LONG", "Nội dung quá dài.");

        var now = _clock.UtcNow;
        StoreListing? row;
        object? before = null;
        if (id is null)
        {
            _db.StoreListings.Add(row = new StoreListing { CreatedAt = now });
        }
        else
        {
            row = await _db.StoreListings.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (row is null) return Fail<Guid>("STORE_NOT_FOUND", "Không tìm thấy cửa hàng này.");
            if (IsStale(row.UpdatedAt, request.UpdatedAtUtc)) return Changed<Guid>();
            before = View(row);
        }

        (row.Name, row.Platform, row.Version, row.SubmittedOn, row.State, row.Link, row.Note) = (name, request.Platform!, version, request.SubmittedOn, request.State, link, note);
        row.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "STORE_SAVE", "StoreListing", row.Id.ToString(), new { name, before, after = View(row) }, ip, ct);
        return Result<Guid>.Success(row.Id);

        static object View(StoreListing s) => new { s.Name, s.Platform, s.Version, s.SubmittedOn, state = s.State.ToString(), s.Link, s.Note };
    }

    public async Task<bool> DeleteStoreAsync(Guid adminId, Guid id, string? ip, CancellationToken ct)
    {
        var row = await _db.StoreListings.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (row is null) return false;
        row.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(adminId, "STORE_DELETE", "StoreListing", id.ToString(), new { row.Name }, ip, ct);
        return true;
    }

    // ---- Trang web công khai: không lộ lý do nội bộ, ghi chú cửa hàng hay người thao tác ----

    public async Task<IReadOnlyList<PublicRelease>> PublicReleasesAsync(CancellationToken ct) => (await LiveAsync(ct))
        .OrderByDescending(r => r.PublishedAtUtc).ThenBy(r => PlatformOrder(r.Platform))
        .Select(r => new PublicRelease(r.Version, r.Platform, r.PublishedAtUtc, r.NotesVi ?? r.SourceNotes, r.NotesEn, Files(r), r.PageUrl)).ToList();

    public async Task<IReadOnlyList<PublicSupport>> PublicSupportAsync(CancellationToken ct)
    {
        var rows = await _db.AppReleases.AsNoTracking().ToListAsync(ct);
        var live = await LiveAsync(ct);
        return (await SupportAsync(ct)).Values.Select(s => new PublicSupport(s.Platform, Stage(rows, Highest(live.Where(r => r.Platform == s.Platform)), s),
            s.MinOs, s.TestedOs, s.EndsOn, s.NoteVi, s.NoteEn)).ToList();
    }

    public async Task<IReadOnlyList<PublicStore>> PublicStoresAsync(CancellationToken ct) => await _db.StoreListings.AsNoTracking()
        .Where(s => s.State == StoreListingState.Open && s.Link != null).OrderBy(s => s.Name).Select(s => new PublicStore(s.Name, s.Platform, s.Link!)).ToListAsync(ct);
}
