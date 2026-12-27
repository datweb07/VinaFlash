using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Một phiên bản trên một hệ máy. Mỗi hệ có trạng thái riêng vì một bản có thể lỗi trên Windows mà vẫn tốt trên Android.
/// Dòng không bao giờ bị xóa: GitHub mất tệp thì chỉ để trống danh sách tệp.
/// </summary>
public class AppRelease : BaseEntity
{
    public string Version { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public AppReleaseState State { get; set; }
    public DateTime PublishedAtUtc { get; set; }

    /// <summary>Giờ bắt đầu báo cho người dùng. Null là báo ngay khi trạng thái là đang báo.</summary>
    public DateTime? AnnounceAtUtc { get; set; }

    /// <summary>Nội dung có gì mới lấy từ GitHub, dùng khi người quản trị chưa viết bản riêng.</summary>
    public string? SourceNotes { get; set; }
    public string? NotesVi { get; set; }
    public string? NotesEn { get; set; }
    public string? Reason { get; set; }
    public string FilesJson { get; set; } = "[]";
    public string PageUrl { get; set; } = string.Empty;
}

/// <summary>Hệ điều hành nào còn được hỗ trợ, và mức nhắc cập nhật dành cho bản app biết gửi phiên bản của mình.</summary>
public class AppPlatformSupport : BaseEntity
{
    public string Platform { get; set; } = string.Empty;
    public string? MinOs { get; set; }
    public string? TestedOs { get; set; }
    public DateOnly? EndsOn { get; set; }
    public string? NoteVi { get; set; }
    public string? NoteEn { get; set; }
    public bool IsBeta { get; set; }

    public string? MinimumVersion { get; set; }
    public UpdateNudge Nudge { get; set; }
    public string? NudgeVi { get; set; }
    public string? NudgeEn { get; set; }
}

/// <summary>Sổ theo dõi do người quản trị tự điền, không lấy tự động từ cửa hàng nào.</summary>
public class StoreListing : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string? Version { get; set; }
    public DateOnly? SubmittedOn { get; set; }
    public StoreListingState State { get; set; }
    public string? Link { get; set; }
    public string? Note { get; set; }
}
