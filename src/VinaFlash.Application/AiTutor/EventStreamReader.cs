using System.Runtime.CompilerServices;
using System.Text;

namespace VinaFlash.Application.AiTutor;

/// <summary>Đọc text/event-stream: ghép các dòng data của một sự kiện, bỏ qua lời chú và trường lạ.</summary>
public static class EventStreamReader
{
    /// <param name="quietest">Không có chữ nào trong chừng này thì coi như đường truyền đã chết.</param>
    public static async IAsyncEnumerable<string> ReadAsync(Stream stream, TimeSpan quietest, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var data = new StringBuilder();
        while (true)
        {
            string? line = await reader.ReadLineAsync(ct).AsTask().WaitAsync(quietest, ct).ConfigureAwait(false);
            if (line is null) yield break; // sự kiện chưa có dòng trống ở cuối là sự kiện dở, bỏ
            if (line.Length == 0)
            {
                if (data.Length > 0) yield return data.ToString();
                data.Clear();
                continue;
            }

            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
            if (data.Length > 0) data.Append('\n');
            data.Append(line.AsSpan(line.Length > 5 && line[5] == ' ' ? 6 : 5));
        }
    }
}
