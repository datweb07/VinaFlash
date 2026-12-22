using VinaFlash.Application.Rewards;
using VinaFlash.Mobile.Components.Rewards;

namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>
/// Lớp điều phối overlay ăn mừng toàn ứng dụng (gắn vào vòng đời AppShell).
/// Lắng nghe <see cref="IRewardQueue"/> và hiển thị tuần tự từng <see cref="RewardCelebrationPage"/>.
/// </summary>
public interface IRewardCelebrationHost
{
    double LastMeasuredFps { get; }
    void Start();
    void Stop();
}

public sealed class RewardCelebrationHost : IRewardCelebrationHost
{
    private readonly IRewardQueue _rewardQueue;
    private readonly ISoundEffectService _sound;
    private readonly IHapticFeedbackService _haptic;
    private readonly IReduceMotionService _reduceMotion;
    private readonly SemaphoreSlim _presentLock = new(1, 1);

    private bool _started;

    public double LastMeasuredFps { get; private set; }

    public RewardCelebrationHost(
        IRewardQueue rewardQueue,
        ISoundEffectService sound,
        IHapticFeedbackService haptic,
        IReduceMotionService reduceMotion)
    {
        _rewardQueue = rewardQueue;
        _sound = sound;
        _haptic = haptic;
        _reduceMotion = reduceMotion;
    }

    public void Start()
    {
        if (_started) return;
        _started = true;

        _rewardQueue.RewardReady += OnRewardReady;
        _ = InitializeQueueSafeAsync();
    }

    public void Stop()
    {
        if (!_started) return;
        _started = false;
        _rewardQueue.RewardReady -= OnRewardReady;
    }

    private async Task InitializeQueueSafeAsync()
    {
        try
        {
            // Đợi nhẹ để AppShell render trang đầu tiên xong trước khi khôi phục pending rewards
            await Task.Delay(350);
            await _rewardQueue.InitializeAsync();
        }
        catch
        {
            // Không chặn khởi động ứng dụng nếu SQLite chưa sẵn sàng
        }
    }

    private void OnRewardReady(object? sender, RewardEvent reward)
    {
        _ = PresentRewardAsync(reward);
    }

    private async Task PresentRewardAsync(RewardEvent reward)
    {
        await _presentLock.WaitAsync();
        try
        {
            // Đảm bảo Shell.Current đã sẵn sàng (tránh race lúc app vừa khởi động)
            for (int attempt = 0; attempt < 20 && Shell.Current is null; attempt++)
            {
                await Task.Delay(100);
            }

            if (Shell.Current is null)
            {
                return;
            }

            RewardCelebrationPage? page = null;
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                page = new RewardCelebrationPage(
                    reward,
                    _sound,
                    _haptic,
                    _reduceMotion.IsReduceMotionEnabled);

                await Shell.Current.Navigation.PushModalAsync(page, animated: false);
            });

            if (page is not null)
            {
                double fps = await page.ResultTask;
                if (fps > 0)
                {
                    LastMeasuredFps = fps;
                }
            }
        }
        catch
        {
            // Nếu có lỗi UI nền tảng thì vẫn giải phóng hàng đợi ở finally
        }
        finally
        {
            _presentLock.Release();
        }

        // Báo cho hàng đợi biết sự kiện hiện tại đã trình diễn xong -> xóa pending local & phát sự kiện kế tiếp
        await _rewardQueue.CompleteCurrentAsync();
    }
}
