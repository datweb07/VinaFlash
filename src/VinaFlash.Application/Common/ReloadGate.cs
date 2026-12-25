namespace VinaFlash.Application.Common;

/// <summary>
/// Tải lại màn hình không chồng nhau mà cũng không bỏ sót: đang tải mà có yêu cầu mới thì tải thêm một lượt sau khi xong.
/// Dùng trên luồng giao diện.
/// </summary>
public sealed class ReloadGate
{
    private bool _running;
    private bool _again;

    public async Task RunAsync(Func<Task> load)
    {
        if (_running)
        {
            _again = true;
            return;
        }

        _running = true;
        try
        {
            do
            {
                _again = false;
                await load();
            }
            while (_again);
        }
        finally
        {
            _running = false;
        }
    }
}
