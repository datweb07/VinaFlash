using System.Net;
using System.Net.Sockets;
using System.Text;
using VinaFlash.Application.Common;

namespace VinaFlash.Infrastructure.Local.Services;

/// <summary>
/// Cổng tạm trên chính máy này để trình duyệt trả người dùng về app. Chỉ nghe 127.0.0.1 nên máy khác trong mạng không chạm tới được.
/// </summary>
public sealed class LoopbackReturn : IDisposable
{
    private const int MaxRequest = 8192;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(10);
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public LoopbackReturn() => _listener.Start();

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Chờ địa chỉ có <c>code</c> hoặc <c>error</c>. Trình duyệt hay mở thêm kết nối rỗng hoặc xin biểu tượng trang, những thứ đó bỏ qua.</summary>
    public async Task<Uri> WaitAsync(CancellationToken ct)
    {
        var found = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var accepting = AcceptAsync(found, stop.Token);
        try
        {
            return await await Task.WhenAny(found.Task.WaitAsync(ct), accepting).ConfigureAwait(false);
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
        }
    }

    private async Task<Uri> AcceptAsync(TaskCompletionSource<Uri> found, CancellationToken ct)
    {
        while (true)
        {
            var client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            _ = AnswerAsync(client, found);
        }
    }

    private static async Task AnswerAsync(TcpClient client, TaskCompletionSource<Uri> found)
    {
        try
        {
            using (client)
            using (var timeout = new CancellationTokenSource(ReadTimeout))
            {
                var stream = client.GetStream();
                var url = Target(await ReadAsync(stream, timeout.Token).ConfigureAwait(false));
                string page = url is null ? "" : url.Query.Contains("code=", StringComparison.Ordinal)
                    ? BrowserPage.Html("Xong rồi!", "Bạn đóng trang này và quay lại VinaFlash nhé.")
                    : BrowserPage.Html("Chưa đăng nhập", "Bạn đóng trang này, quay lại VinaFlash rồi thử lại nhé.");
                byte[] body = Encoding.UTF8.GetBytes(page);
                string head = $"HTTP/1.1 {(url is null ? "404 Not Found" : "200 OK")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), timeout.Token).ConfigureAwait(false);
                await stream.WriteAsync(body, timeout.Token).ConfigureAwait(false);
                // Trả trang xong mới báo cho app, để trình duyệt không hiện "không kết nối được"
                if (url is not null) found.TrySetResult(url);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            // Trình duyệt tự bỏ kết nối
        }
    }

    private static async Task<string> ReadAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] buffer = new byte[MaxRequest];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(length), ct).ConfigureAwait(false);
            if (read == 0) break;
            length += read;
            if (Encoding.ASCII.GetString(buffer, 0, length).Contains("\r\n\r\n", StringComparison.Ordinal)) break;
        }

        return Encoding.ASCII.GetString(buffer, 0, length);
    }

    private static Uri? Target(string request)
    {
        string[] first = request.Split("\r\n", 2)[0].Split(' ');
        return first is ["GET", { } path, _] && (path.StartsWith("/?code=", StringComparison.Ordinal) || path.StartsWith("/?error=", StringComparison.Ordinal))
            && Uri.TryCreate("http://127.0.0.1" + path, UriKind.Absolute, out var url) ? url : null;
    }

    public void Dispose() => _listener.Dispose();
}
