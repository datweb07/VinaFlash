using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Mọi thứ hiện đè lên trang đều đi qua đây: hộp thoại (phải quyết định ngay), bảng đáy (xem thêm, chọn),
/// thông báo ngắn (việc đã xong) và màn ăn mừng. Mở trùng một lớp phủ đang hiện thì bị bỏ qua.
/// </summary>
public interface IVfOverlayService
{
    /// <summary>true nếu người dùng đồng ý; false nếu hủy hoặc hộp thoại y hệt đang mở sẵn.</summary>
    Task<bool> DialogAsync(VfDialogPage dialog);

    /// <summary>Mở bảng đáy, xong khi bảng đã đóng.</summary>
    /// <param name="locked">Không cho kéo, chạm ra ngoài hay bấm quay lại để đóng. Chỉ dùng khi buộc phải cập nhật app.</param>
    Task SheetAsync(string title, string? subtitle, View content, bool locked = false);

    /// <summary>Đóng bảng đáy đang mở, xong khi bảng đã trượt xuống hết.</summary>
    Task CloseSheetAsync();

    /// <summary>Đóng mọi hộp thoại và bảng đáy như khi người dùng bấm hủy. Trả false nếu có lớp đang khóa, khi đó không đóng gì.</summary>
    Task<bool> CloseAllAsync();

    void Toast(string message, ToastTone tone = ToastTone.Success);

    /// <summary>Hiện toàn màn hình, mỗi lúc chỉ một màn. Trả về khi người dùng đi tiếp.</summary>
    Task<TResult?> CelebrateAsync<TResult>(Func<ICelebration<TResult>> create);
}

public sealed class VfOverlayService : IVfOverlayService
{
    private readonly SemaphoreSlim _celebrating = new(1, 1);
    private readonly List<VfOverlayPage> _open = [];
    private VfToastView? _toast;

    public Task<bool> DialogAsync(VfDialogPage dialog)
    {
        LabSeen.Note("Dialog", dialog.Key);
        return ShowAsync(dialog);
    }

    public Task SheetAsync(string title, string? subtitle, View content, bool locked = false)
    {
        LabSeen.Note("Sheet", title);
        return MainThread.InvokeOnMainThreadAsync(() => ShowAsync(new VfSheetPage(title, subtitle, content) { IsLocked = locked }));
    }

    public Task CloseSheetAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (_open.OfType<VfSheetPage>().LastOrDefault() is { } sheet) await sheet.CloseAsync(true);
    });

    public Task<bool> CloseAllAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        ForgetLost();
        if (_open.Any(o => o.IsLocked)) return false;
        foreach (var page in Enumerable.Reverse(_open).ToList()) await page.CloseAsync(false);
        return true;
    });

    /// <summary>
    /// Lớp phủ bị gỡ mà không qua nút nào trên nó thì vẫn nằm trong danh sách đang mở, và hộp y hệt không bao giờ mở lại:
    /// bấm nút không thấy gì cho tới khi tắt app.
    /// </summary>
    private void ForgetLost()
    {
        var stack = AppShell.Main?.Navigation.ModalStack;
        foreach (var page in _open.Where(o => o.IsShown && stack?.Contains(o) != true).ToList())
        {
            _open.Remove(page);
            page.Abandon();
        }
    }

    public void Toast(string message, ToastTone tone = ToastTone.Success)
    {
        LabSeen.Note("Toast", message);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (AppShell.Main is not { } shell) return;
            var page = shell.Navigation.ModalStack.LastOrDefault() ?? shell.CurrentPage;
            if (page is null) return;
            _ = _toast?.DismissAsync();
            _toast = VfToastView.Show(page, message, tone);
        });
    }

    public async Task<TResult?> CelebrateAsync<TResult>(Func<ICelebration<TResult>> create)
    {
        await _celebrating.WaitAsync();
        try
        {
            if (AppShell.Main is null) return default;
            var page = await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var celebration = create();
                await AppShell.Main.Navigation.PushModalAsync((Page)celebration, animated: false);
                return celebration;
            });
            LabSeen.Note("Celebrate", page.GetType().Name);
            return await FinishAsync((Page)page, page.ResultTask);
        }
        finally
        {
            _celebrating.Release();
        }
    }

    /// <summary>
    /// App nhảy sang trang khác thì Shell tự gỡ lớp phủ mà không ai bấm gì trên đó. Không tính là xong thì các màn ăn mừng
    /// sau xếp hàng mãi, bấm rương không mở nữa cho tới khi tắt app.
    /// </summary>
    private static async Task<T?> FinishAsync<T>(Page page, Task<T> result)
    {
        var gone = new TaskCompletionSource();
        void Popped(object? sender, ModalPoppedEventArgs e)
        {
            if (e.Modal == page) gone.TrySetResult();
        }

        var app = Microsoft.Maui.Controls.Application.Current;
        if (app is not null) app.ModalPopped += Popped;
        try
        {
            // Đóng bình thường thì kết quả tới ngay sau lúc gỡ
            if (await Task.WhenAny(result, gone.Task) != result) await Task.WhenAny(result, Task.Delay(500));
            return result.IsCompleted ? await result : default;
        }
        finally
        {
            if (app is not null) app.ModalPopped -= Popped;
        }
    }

    private Task<bool> ShowAsync(VfOverlayPage page) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        ForgetLost();
        bool duplicate = _open.Any(o => o.GetType() == page.GetType() && (page is VfSheetPage || o.Key == page.Key));
        if (AppShell.Main is null || duplicate) return false;
        _open.Add(page);
        try
        {
            await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
            page.IsShown = true;
            return await FinishAsync(page, page.Result);
        }
        finally
        {
            _open.Remove(page);
        }
    });
}
