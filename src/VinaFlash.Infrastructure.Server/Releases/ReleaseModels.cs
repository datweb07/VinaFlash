using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Releases;

/// <summary>Câu trả lời cho app hỏi bản mới. Ba phần cuối chỉ có khi app nói rõ hệ máy.</summary>
public sealed record LatestAnswer(string? Version, IReadOnlyList<string> Platforms, AppUpdateAdvice? Advice = null,
    IReadOnlyList<AppFileDto>? Files = null, IReadOnlyList<AppStoreDto>? Stores = null);

public sealed record ReleaseSettings(bool AutoAnnounce = true)
{
    public const string SettingKey = "releaseSettings";
}

public sealed record ReleaseSync(DateTime? LastSuccessUtc = null, DateTime? LastTryUtc = null, bool Failed = false)
{
    public const string SettingKey = "releaseSync";
}

/// <param name="State">new, announced, scheduled, held, recalled.</param>
/// <param name="IsCurrent">Bản đang được báo của hệ máy này.</param>
public sealed record ReleaseRow(Guid Id, string Version, string Platform, string State, bool IsCurrent, DateTime PublishedAtUtc, DateTime? AnnounceAtUtc,
    string? Reason, string? NotesVi, string? NotesEn, string? SourceNotes, IReadOnlyList<ReleaseFile> Files, string PageUrl, DateTime UpdatedAtUtc);

/// <param name="Stage">released, beta, paused hoặc none.</param>
public sealed record PlatformCard(string Platform, string Stage, string? CurrentVersion, DateTime? CurrentPublishedAtUtc, IReadOnlyList<ReleaseFile> Files, PlatformSupport Support);

public sealed record PlatformSupport(string Platform, string? MinOs, string? TestedOs, DateOnly? EndsOn, string? NoteVi, string? NoteEn, bool IsBeta,
    string? MinimumVersion, string Nudge, string? NudgeVi, string? NudgeEn, DateTime? UpdatedAtUtc);

public sealed record StoreRow(Guid Id, string Name, string Platform, string? Version, DateOnly? SubmittedOn, StoreListingState State, string? Link, string? Note, DateTime UpdatedAtUtc);

public sealed record ReleaseBoard(IReadOnlyList<PlatformCard> Platforms, IReadOnlyList<ReleaseRow> Releases, IReadOnlyList<StoreRow> Stores,
    ReleaseSettings Settings, ReleaseSync Sync, DateTime ServerTimeUtc);

public sealed record SaveReleaseState(AppReleaseState State, DateTime? AnnounceAtUtc, string? Reason, DateTime? UpdatedAtUtc);
public sealed record SaveReleaseNotes(string? NotesVi, string? NotesEn, DateTime? UpdatedAtUtc);
public sealed record SaveSupport(string? MinOs, string? TestedOs, DateOnly? EndsOn, string? NoteVi, string? NoteEn, bool IsBeta, DateTime? UpdatedAtUtc);
public sealed record SaveNudge(string? MinimumVersion, UpdateNudge Nudge, string? NudgeVi, string? NudgeEn, DateTime? UpdatedAtUtc);
public sealed record SaveStore(string? Name, string? Platform, string? Version, DateOnly? SubmittedOn, StoreListingState State, string? Link, string? Note, DateTime? UpdatedAtUtc);

// ---- Phần công khai cho trang web ----

public sealed record PublicRelease(string Version, string Platform, DateTime PublishedAtUtc, string? NotesVi, string? NotesEn, IReadOnlyList<ReleaseFile> Files, string PageUrl);
public sealed record PublicSupport(string Platform, string Stage, string? MinOs, string? TestedOs, DateOnly? EndsOn, string? NoteVi, string? NoteEn);
public sealed record PublicStore(string Name, string Platform, string Link);
public sealed record PublicBanner(string TextVi, string TextEn, string? Link);

public static class PlatformDefaults
{
    public static readonly IReadOnlyList<string> All = [AppPlatform.Android, AppPlatform.Windows, AppPlatform.MacOS, AppPlatform.IOS, AppPlatform.Linux];

    /// <summary>Đúng với SupportedOSPlatformVersion trong tệp dự án của app 1.4.1.</summary>
    public static string? MinOs(string platform) => platform switch
    {
        AppPlatform.Android => "5.0",
        AppPlatform.Windows => "10",
        AppPlatform.MacOS => "12",
        AppPlatform.IOS => "15",
        _ => null
    };

    /// <summary>Bản iPhone chưa ký nên người dùng phải tự ký, chưa thể gọi là phát hành.</summary>
    public static bool IsBeta(string platform) => platform == AppPlatform.IOS;
}
