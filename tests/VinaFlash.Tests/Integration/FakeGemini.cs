using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Tests.Integration;

public enum Gem { Good, Slow, CutEarly, CutLate, Empty, OnlyThoughts, TruncatedLate, MinuteLimit, DayLimit, Error500, Withdrawn, BadKey, Hang, Held }

/// <summary>Google giả, nói đúng khuôn trả lời theo dòng của Interactions API. Mỗi mô hình bảo sao làm vậy.</summary>
public sealed class FakeGemini : HttpMessageHandler
{
    public Dictionary<string, Gem> Plan { get; } = [];
    public List<(string Model, string Body)> Calls { get; } = [];
    public string Answer { get; set; } = GoodAnswer;
    /// <summary>Với <see cref="Gem.Held"/>: câu thứ hai chỉ tới sau khi test cho phép.</summary>
    public TaskCompletionSource Release { get; set; } = new();
    public int Cancelled;

    public const string GoodAnswer = "FACE: love\nREPLY: Hello, my friend! Mun is a lovely name. Is he a big cat?\nVI: Chào bạn của mình! Mun là một cái tên đáng yêu. Bạn ấy có to không?\n"
        + "FIX: I have cat => I have a cat | Danh từ đếm được cần có a. | a + danh từ số ít\nHINT: Yes, he is very big.\nHINT: No, he is small.\nWORD: lovely = đáng yêu\nKEEP: Nuôi một con mèo tên Mun.";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Method == HttpMethod.Get) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        string body = await request.Content!.ReadAsStringAsync(ct);
        string model = JsonDocument.Parse(body).RootElement.GetProperty("model").GetString()!;
        lock (Calls) Calls.Add((model, body));
        var act = Plan.GetValueOrDefault(model, Gem.Good);
        switch (act)
        {
            case Gem.Error500: return Json(HttpStatusCode.ServiceUnavailable, """{"error":{"code":503,"status":"UNAVAILABLE"}}""");
            case Gem.Withdrawn: return Json(HttpStatusCode.NotFound, """{"error":{"code":404,"status":"NOT_FOUND"}}""");
            case Gem.BadKey: return Json(HttpStatusCode.BadRequest, """{"error":{"code":400,"details":[{"reason":"API_KEY_INVALID"}]}}""");
            case Gem.MinuteLimit: return Json(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"details":[{"violations":[{"quotaId":"GenerateRequestsPerMinutePerProjectPerModel-FreeTier"}]},{"retryDelay":"17s"}]}}""");
            case Gem.DayLimit: return Json(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"details":[{"violations":[{"quotaId":"GenerateRequestsPerDayPerProjectPerModel-FreeTier"}]},{"retryDelay":"17s"}]}}""");
        }

        var line = Channel.CreateUnbounded<byte[]>();
        _ = Task.Run(() => TalkAsync(act, line.Writer, ct), CancellationToken.None);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ChannelStream(line.Reader, () => Interlocked.Increment(ref Cancelled))) };
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string body) => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private async Task TalkAsync(Gem act, ChannelWriter<byte[]> to, CancellationToken ct)
    {
        void Send(object e) => to.TryWrite(Encoding.UTF8.GetBytes($"event: x\ndata: {JsonSerializer.Serialize(e)}\n\n"));
        void Say(string text) => Send(new { event_type = "step.delta", index = 1, delta = new { type = "text", text } });
        void End(string status) => Send(new { event_type = "interaction.completed", interaction = new { status, usage = new { total_input_tokens = 400, total_output_tokens = 90, total_thought_tokens = 10 } } });
        Send(new { event_type = "interaction.created", interaction = new { status = "in_progress" } });
        Send(new { event_type = "step.delta", index = 0, delta = new { type = "thought_signature", signature = "xx" } });
        string[] parts = [.. Answer.Chunk(7).Select(c => new string(c))];
        switch (act)
        {
            case Gem.Good:
                foreach (string p in parts) Say(p);
                End("completed");
                break;
            case Gem.Slow:
                await Task.Delay(2500, CancellationToken.None);
                goto case Gem.Good;
            case Gem.CutEarly:
                Say("FACE: happy\nREPLY: Hel");
                break;
            case Gem.CutLate:
                Say("FACE: happy\nREPLY: Hello there! How are");
                break;
            case Gem.TruncatedLate:
                Say("FACE: happy\nREPLY: Hello there! How are");
                End("incomplete");
                break;
            case Gem.Empty:
                End("completed");
                break;
            case Gem.OnlyThoughts:
                Say("FACE: happy\nHINT: I am fine.\n");
                End("completed");
                break;
            case Gem.Hang:
                return;
            case Gem.Held:
                Say("FACE: happy\nREPLY: Hello there! ");
                await Release.Task;
                Say("How are you today? I am good.\nVI: Chào bạn! Bạn khỏe không?");
                End("completed");
                break;
        }
        to.TryWrite("event: done\ndata: [DONE]\n\n"u8.ToArray());
        to.Complete();
    }

    private sealed class ChannelStream(ChannelReader<byte[]> from, Action left) : Stream
    {
        private ReadOnlyMemory<byte> _rest;
        private bool _ended;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            while (_rest.IsEmpty)
            {
                if (!await from.WaitToReadAsync(ct))
                {
                    _ended = true;
                    return 0;
                }
                if (from.TryRead(out byte[]? next)) _rest = next;
            }
            int n = Math.Min(buffer.Length, _rest.Length);
            _rest[..n].CopyTo(buffer);
            _rest = _rest[n..];
            return n;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !_ended) left();
            _ended = true;
            base.Dispose(disposing);
        }
        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

/// <summary>Máy chủ thật của VinaFlash, chỉ có Google là giả. Ba mô hình a, b, c; đồng hồ chỉnh được.</summary>
public sealed class BongApiFactory : VinaFlashApiFactory
{
    public FakeGemini Google { get; } = new();
    public MovableClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiTutor:Provider"] = "Gemini", ["AiTutor:ApiKey"] = "test-key-not-real", ["AiTutor:Models"] = "a:minimal:5:20,b:minimal:15:500,c:low:15:500",
            ["AiTutor:FirstTextSeconds"] = "1", ["AiTutor:TimeoutSeconds"] = "4"
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
            services.AddHttpClient<IAiTutor, HttpAiTutorProvider>().ConfigurePrimaryHttpMessageHandler(() => Google);
        });
    }
}
