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

    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private readonly object _debounceLock = new();
    private CancellationTokenSource? _debounceCts;
    private bool _isMonitoring;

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
    }

    public void StartMonitoring()
    {
        if (_isMonitoring) return;
        _isMonitoring = true;

        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        _ = Task.Run(() => SyncNowSilentAsync());
    }

    public void ScheduleSync(int debounceMs = 2000)
    {
        CancellationToken token;
        lock (_debounceLock)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            token = _debounceCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(debounceMs, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested)
                {
                    await SyncNowSilentAsync(token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Đã có thao tác mới thay thế lịch đồng bộ trước đó
            }
        });
    }

    public async Task SyncNowSilentAsync(CancellationToken ct = default)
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

        // Hủy debounce đang chờ vì sắp đồng bộ ngay
        lock (_debounceLock)
        {
            _debounceCts?.Cancel();
        }

        if (!await _syncLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            // Đang có một phiên đồng bộ chạy song song
            return;
        }

        try
        {
            await _syncService.SyncNowAsync(ct).ConfigureAwait(false);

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
        finally
        {
            _syncLock.Release();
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

        lock (_debounceLock)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = null;
        }

        _syncLock.Dispose();
    }
}
