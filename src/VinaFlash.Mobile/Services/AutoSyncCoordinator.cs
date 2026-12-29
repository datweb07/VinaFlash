using VinaFlash.Application.Common;
using System.Diagnostics;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Services;

public interface IAutoSyncCoordinator
{
    /// <summary>
    /// Bắt đầu theo dõi kết nối mạng và đồng bộ ngầm lần đầu khi mở ứng dụng.
    /// </summary>
    void StartMonitoring();

    /// <summary>
    /// Lên lịch đồng bộ ngầm sau một khoảng debounce ngắn (gộp nhiều thao tác liên tiếp của người dùng).
    /// </summary>
    void ScheduleSync(int debounceMs = 2000);

    /// <summary>
    /// Đồng bộ ngầm ngay lập tức (dùng khi hoàn thành bài học, đăng nhập, hoặc khi thoát/ẩn ứng dụng).
    /// </summary>
    Task SyncNowSilentAsync(CancellationToken ct = default);
}

/// <summary>
/// Điều phối đồng bộ ngầm hoàn toàn tự động giữa SQLite cục bộ và máy chủ:
/// - Tự động đồng bộ khi mở app / quay lại app
/// - Tự động đẩy dữ liệu khi người dùng thao tác (học bài, ôn thẻ, tạo/sửa bộ thẻ, đổi mục tiêu)
/// - Tự động đồng bộ ngay khi có mạng trở lại
/// - Tự động xả (flush) toàn bộ thay đổi khi người dùng ẩn hoặc thoát app
/// </summary>
public sealed class AutoSyncCoordinator : IAutoSyncCoordinator, IDisposable
{
    private readonly ISyncService _syncService;
    private readonly ITokenStorageService _tokenStorage;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly IApiClient _apiClient;

    private readonly DebouncedRunner _runner;
    private bool _isMonitoring;

    // Có mạng nhưng máy chủ đang ngủ hoặc trục trặc thì Windows không báo gì. App trên máy tính hay để mở cả ngày
    // nên tự gửi lại, thưa dần rồi thôi; lần học sau hoặc lần mở sau vẫn gửi tiếp
    private static readonly TimeSpan[] RetryAfter = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
    private int _failures;

    public AutoSyncCoordinator(
        ISyncService syncService,
        ITokenStorageService tokenStorage,
        ILocalLearningRepository learningRepository,
        IApiClient apiClient)
    {
        _syncService = syncService;
        _tokenStorage = tokenStorage;
        _learningRepository = learningRepository;
        _apiClient = apiClient;
        _runner = new DebouncedRunner(SyncAsync);
    }

    public void StartMonitoring()
    {
        if (_isMonitoring) return;
        _isMonitoring = true;

        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        _ = SyncNowSilentAsync();
    }

    public void ScheduleSync(int debounceMs = 2000) => _runner.Schedule(TimeSpan.FromMilliseconds(debounceMs));

    // Không chạy trên luồng giao diện: hỏi trạng thái mạng trên Windows cho tin nhắn khác chen ngang. Đang giữa sự kiện
    // Resumed mà cửa sổ mất tiêu điểm thì MAUI nhận Deactivated trước Activated và app sập.
    public Task SyncNowSilentAsync(CancellationToken ct = default) => Task.Run(() => _runner.RunNowAsync(ct), ct);

    private async Task SyncAsync(CancellationToken ct)
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            return;
        }

        var token = await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        try
        {
            var summary = await _syncService.SyncNowAsync(ct).ConfigureAwait(false);
            if (summary.IsSuccess) _failures = 0;
            else if (ThisDevice.IsDesktop && _failures < RetryAfter.Length) _runner.Schedule(RetryAfter[_failures++]);

            // Best-effort cập nhật nội dung khóa học mới nhất theo ETag
            var courses = await _learningRepository.GetCoursesAsync(ct).ConfigureAwait(false);
            if (courses.Count > 0)
            {
                var courseId = courses[0].Id;
                var etag = await _learningRepository.GetCourseETagAsync(courseId, ct).ConfigureAwait(false);
                var bundle = await _apiClient.GetCourseBundleAsync(courseId, etag, ct).ConfigureAwait(false);
                if (bundle.IsSuccess && bundle.Value is not null)
                {
                    await _learningRepository.SaveCourseBundleAsync(bundle.Value, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(UserMessageMapper.FromException(ex, "[AutoSync] Silent sync skipped. Bạn thử lại nhé."));
        }
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        if (e.NetworkAccess == NetworkAccess.Internet)
        {
            ScheduleSync(debounceMs: 1000);
        }
    }

    public void Dispose()
    {
        if (_isMonitoring)
        {
            Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
            _isMonitoring = false;
        }

        _runner.Dispose();
    }
}
