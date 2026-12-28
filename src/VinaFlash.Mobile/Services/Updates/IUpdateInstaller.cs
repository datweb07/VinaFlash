namespace VinaFlash.Mobile.Services.Updates;

public enum InstallResult
{
    /// <summary>Hệ thống đã nhận việc: app sắp được thay hoặc sắp đóng.</summary>
    Started,
    Cancelled,
    NeedsPermission,
    /// <summary>Tệp không phải bản chính thức. Người gọi phải xóa tệp.</summary>
    NotOurs,
    Blocked,
    NoSpace,
    Incompatible,
    Failed
}

/// <summary>Cài một tệp đã tải và đã khớp SHA-256.</summary>
public interface IUpdateInstaller
{
    /// <summary>Bản này có quyền tự cài không. Không thì app chỉ mở trang tải.</summary>
    bool CanInstall { get; }

    string Extension { get; }

    Task<InstallResult> InstallAsync(string path, string version);

    /// <summary>Mở đúng trang cho phép cài từ VinaFlash.</summary>
    void OpenPermission();
}

/// <summary>Bản mới trên Microsoft Store. Tách riêng để thử bằng bản giả: phần thật chỉ chạy trong gói cài từ Store.</summary>
public interface IStoreUpdates
{
    /// <summary>Đang chạy bản cài từ Store.</summary>
    bool IsStoreApp { get; }

    /// <summary>Null khi chưa hỏi được Store.</summary>
    Task<bool?> HasUpdateAsync();

    Task<InstallResult> InstallAsync(IProgress<double> progress);
}

/// <summary>Hệ máy không tự cài được: macOS, iOS.</summary>
public sealed class NoInstaller : IUpdateInstaller, IStoreUpdates
{
    public bool CanInstall => false;
    public string Extension => string.Empty;
    public bool IsStoreApp => false;
    public Task<InstallResult> InstallAsync(string path, string version) => Task.FromResult(InstallResult.Failed);
    public void OpenPermission() { }
    public Task<bool?> HasUpdateAsync() => Task.FromResult<bool?>(false);
    public Task<InstallResult> InstallAsync(IProgress<double> progress) => Task.FromResult(InstallResult.Failed);
}
