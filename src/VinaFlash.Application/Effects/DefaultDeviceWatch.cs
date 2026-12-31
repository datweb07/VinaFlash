namespace VinaFlash.Application.Effects;

/// <summary>
/// Quyết định lúc nào phải chuyển sang loa hay micro mặc định mới. Luồng đang phát nhớ <see cref="Turn"/> lúc mở thiết bị,
/// thấy số này khác đi thì mở lại. Windows báo mỗi lần đổi tới ba lần (một lần cho mỗi vai trò), và báo cả khi không còn thiết bị nào.
/// </summary>
public sealed class DefaultDeviceWatch(string? now = null)
{
    private readonly object _sync = new();
    private string? _id = now;
    private int _turn;

    public int Turn => Volatile.Read(ref _turn);

    /// <param name="id">Mã thiết bị mặc định mới; null là vừa rút cái cuối cùng.</param>
    /// <returns>True là phải mở lại.</returns>
    public bool Changed(string? id)
    {
        lock (_sync)
        {
            if (id == _id) return false;
            _id = id;
            // Không còn thiết bị nào: luồng đang mở tự báo lỗi. Cắm lại đúng cái cũ thì vẫn phải mở lại
            if (id is null) return false;
            Interlocked.Increment(ref _turn);
            return true;
        }
    }
}

/// <summary>
/// Rút tai nghe thì thiết bị cũ mất trước khi Windows chọn xong cái mới. Thử mở lại vài lần ngắn rồi mới bỏ cuộc,
/// nhưng máy vốn không có loa thì bỏ cuộc ngay.
/// </summary>
public sealed class DeviceRetry
{
    private static readonly int[] Waits = [100, 250, 500, 900];
    private int _failures;
    private bool _worked;

    /// <summary>Thiết bị vừa chạy được.</summary>
    public void Worked() => (_worked, _failures) = (true, 0);

    /// <summary>Số mili giây nên đợi trước khi thử lại; null là thôi.</summary>
    public int? Failed() => _worked && _failures < Waits.Length ? Waits[_failures++] : null;
}
