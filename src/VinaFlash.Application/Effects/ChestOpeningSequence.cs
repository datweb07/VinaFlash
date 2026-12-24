namespace VinaFlash.Application.Effects;

public enum ChestPhase
{
    /// <summary>Đóng, chờ chạm.</summary>
    Ready,
    /// <summary>Lấy đà và lắc trong lúc chờ máy chủ.</summary>
    Shaking,
    /// <summary>Máy chủ đã xác nhận, nắp đang bật.</summary>
    Opening,
    /// <summary>Khoe phần thưởng và bay về ví.</summary>
    Revealing,
    /// <summary>Xong, hiện nút đi tiếp.</summary>
    Done,
    /// <summary>Máy chủ từ chối hoặc mất mạng: rương đóng lại, chạm để thử lại.</summary>
    Refused
}

/// <summary>
/// Kết quả nhận thưởng: có <paramref name="Reward"/> là thành công, không thì có lời báo lỗi.
/// <paramref name="CanRetry"/> = false khi thử lại cũng vô ích (đã nhận ở máy khác).
/// </summary>
public sealed record ChestClaim<TReward>(TReward? Reward, string? Error = null, bool CanRetry = true) where TReward : class;

/// <summary>Những gì màn hình phải diễn. Mỗi hàm nhận tín hiệu bỏ qua: đã bỏ qua thì tới thẳng khung cuối.</summary>
public interface IChestStage<in TReward> where TReward : class
{
    Task AnticipateAsync(CancellationToken skip);
    void KeepShaking();
    Task OpenAsync(CancellationToken skip);
    Task RevealAsync(TReward reward, CancellationToken skip);
    void Finish(TReward reward);
    Task RefuseAsync(string? error);
}

/// <summary>
/// Trình tự mở rương trung thực với dữ liệu: chỉ mở nắp khi máy chủ đã xác nhận, lỗi thì đóng lại và cho thử lại,
/// không bao giờ gọi nhận thưởng hai lần cùng lúc. Chạm khi đang diễn thì nhảy tới khung cuối.
/// </summary>
public sealed class ChestOpeningSequence<TReward>(IChestStage<TReward> stage, Func<Task<ChestClaim<TReward>>> claim)
    where TReward : class
{
    private CancellationTokenSource _skip = new();

    public ChestPhase Phase { get; private set; } = ChestPhase.Ready;

    public async Task TapAsync()
    {
        switch (Phase)
        {
            case ChestPhase.Ready or ChestPhase.Refused:
                await RunAsync();
                break;
            case ChestPhase.Shaking or ChestPhase.Opening or ChestPhase.Revealing:
                // Đang chờ máy chủ thì vẫn chờ; có kết quả là hiện ngay khung cuối
                _skip.Cancel();
                break;
        }
    }

    private async Task RunAsync()
    {
        Phase = ChestPhase.Shaking;
        _skip = new CancellationTokenSource();
        var skip = _skip.Token;

        var pending = ClaimSafelyAsync();
        await stage.AnticipateAsync(skip);
        if (!pending.IsCompleted) stage.KeepShaking();

        var result = await pending;
        if (result.Reward is not { } reward)
        {
            Phase = ChestPhase.Refused;
            await stage.RefuseAsync(result.Error);
            return;
        }

        Phase = ChestPhase.Opening;
        await stage.OpenAsync(skip);
        Phase = ChestPhase.Revealing;
        await stage.RevealAsync(reward, skip);
        Phase = ChestPhase.Done;
        stage.Finish(reward);
    }

    private async Task<ChestClaim<TReward>> ClaimSafelyAsync()
    {
        try
        {
            return await claim();
        }
        catch (Exception)
        {
            return new ChestClaim<TReward>(null);
        }
    }
}
