using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using VinaFlash.Application.Common;

namespace VinaFlash.Infrastructure.Local.Updates;

public enum DownloadOutcome { Ready, Cancelled, NoNetwork, NoSpace, Damaged }

/// <summary>
/// Tải tệp cài vào thư mục tạm. Rớt mạng thì giữ phần đã tải để lần sau tải tiếp;
/// tệp chỉ được đổi sang tên thật sau khi khớp dung lượng và SHA-256.
/// </summary>
public sealed class UpdateDownloader(HttpClient http, string folder, Func<string, long>? freeSpace = null, TimeSpan? stallLimit = null)
{
    private const long Spare = 64L << 20;
    private readonly Func<string, long> _freeSpace = freeSpace ?? FreeSpace;
    private readonly TimeSpan _stallLimit = stallLimit ?? TimeSpan.FromSeconds(45);

    public async Task<(DownloadOutcome Outcome, string? Path)> FetchAsync(AppFileDto file, string extension, IProgress<double>? progress, CancellationToken ct)
    {
        string sha = file.Sha256!.ToLowerInvariant();
        string done = Path.Combine(folder, sha + extension), part = Path.Combine(folder, sha + ".part");
        try
        {
            Directory.CreateDirectory(folder);
            Clean(sha);
            if (File.Exists(done))
            {
                if (await MatchesAsync(done, file, ct).ConfigureAwait(false)) return (DownloadOutcome.Ready, done);
                File.Delete(done);
            }

            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have > file.Size)
            {
                File.Delete(part);
                have = 0;
            }

            if (have < file.Size)
            {
                // Bộ cài còn chép ra thêm một bản nên cần chỗ cho cả hai
                if (_freeSpace(folder) < file.Size * 2 - have + Spare) return (DownloadOutcome.NoSpace, null);
                await ReceiveAsync(file, part, have, progress, ct).ConfigureAwait(false);
            }

            if (new FileInfo(part).Length < file.Size) return (DownloadOutcome.NoNetwork, null);
            if (!await MatchesAsync(part, file, ct).ConfigureAwait(false))
            {
                File.Delete(part);
                return (DownloadOutcome.Damaged, null);
            }

            File.Move(part, done, overwrite: true);
            progress?.Report(1);
            return (DownloadOutcome.Ready, done);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return (DownloadOutcome.Cancelled, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or HttpIOException)
        {
            return (DownloadOutcome.NoNetwork, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Android báo hết chỗ bằng IOException không có mã riêng nên phải tự nhìn lại dung lượng
            return (_freeSpace(folder) < Spare ? DownloadOutcome.NoSpace : DownloadOutcome.NoNetwork, null);
        }
    }

    private async Task ReceiveAsync(AppFileDto file, string part, long have, IProgress<double>? progress, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, file.Url);
        if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        try
        {
            response.EnsureSuccessStatusCode();
            // Máy chủ không hỗ trợ tải tiếp thì gửi lại từ đầu
            bool resumed = have > 0 && response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.From == have;
            long total = resumed ? have : 0;

            var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var target = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write);
            var buffer = new byte[128 * 1024];
            while (true)
            {
                int read = await ReadAsync(source, buffer, ct).ConfigureAwait(false);
                if (read == 0) return;
                total += read;
                if (total > file.Size) throw new HttpRequestException("Tệp dài hơn đã báo.");
                await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                progress?.Report((double)total / file.Size);
            }
        }
        finally
        {
            // Đóng đường truyền đang treo có thể phải chờ, nên không để người dùng chờ theo
            _ = Task.Run(() => Quietly(response.Dispose), CancellationToken.None);
        }
    }

    /// <summary>Luồng tải của Android không nghe lệnh hủy khi mạng treo, nên tự ngừng chờ thay vì đợi nó trả lời.</summary>
    private async Task<int> ReadAsync(Stream source, byte[] buffer, CancellationToken ct)
    {
        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stalled.CancelAfter(_stallLimit);
        var reading = Task.Run(() => source.ReadAsync(buffer, stalled.Token).AsTask(), CancellationToken.None);
        try
        {
            return await reading.WaitAsync(stalled.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Lần đọc bị bỏ lại rồi cũng lỗi khi đường truyền đóng; lỗi đó không còn ý nghĩa
            _ = reading.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            throw;
        }
    }

    private static void Quietly(Action work)
    {
        try
        {
            work();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    /// <summary>Kiểm lại ngay trước khi cài, phòng tệp trong thư mục tạm bị đổi.</summary>
    public static async Task<bool> MatchesAsync(string path, AppFileDto file, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(path);
        if (stream.Length != file.Size) return false;
        byte[] hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Xóa tệp của bản khác. Không truyền gì thì dọn hết.</summary>
    public void Clean(string? keep = null)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string path in Directory.GetFiles(folder))
        {
            if (keep is not null && Path.GetFileName(path).StartsWith(keep, StringComparison.Ordinal)) continue;
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }
    }

    private static long FreeSpace(string path)
    {
        try
        {
            return new DriveInfo(Path.GetFullPath(path)).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return long.MaxValue; // không đo được thì cứ thử, lúc ghi hết chỗ vẫn có lỗi riêng
        }
    }
}
