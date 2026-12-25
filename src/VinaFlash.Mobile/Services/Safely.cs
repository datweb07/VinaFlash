using System.Diagnostics;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Cửa duy nhất để chạy việc bất đồng bộ từ sự kiện giao diện. Lỗi lọt ra khỏi một hàm "async void" làm văng app,
/// nên việc nào bắt đầu từ chạm, mở trang hay hoạt họa đều đi qua đây: lỗi được ghi lại, màn hình vẫn dùng được.
/// </summary>
public static class Safely
{
    public static async void Run(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (OperationCanceledException)
        {
            // Rời trang giữa chừng là chuyện bình thường
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
#if ANDROID
            Android.Util.Log.Warn("VinaFlash", ex.ToString());
#endif
        }
    }

    public static Command Command(Func<Task> work) => new(() => Run(work));

    public static Command Command(Func<Task> work, Func<bool> canExecute) => new(() => Run(work), canExecute);

    public static Command<T> Command<T>(Func<T, Task> work) => new(value => Run(() => work(value)));
}
