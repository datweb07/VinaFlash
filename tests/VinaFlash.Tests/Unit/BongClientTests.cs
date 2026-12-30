using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Services;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Unit;

/// <summary>Phía app của Bông: nhận luồng trả lời, nối chữ nghe được, tính miệng từ âm thanh.</summary>
public sealed class BongClientTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task EventStream_JoinsLines_AndIgnoresWhatItDoesNotKnow()
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(": chào\n\nid: 1\ndata: một\ndata:hai\n\nevent: x\ndata: bông\n\ndata: dở"));
        var got = new List<string>();
        await foreach (string e in EventStreamReader.ReadAsync(stream, TimeSpan.FromSeconds(5))) got.Add(e);
        got.Should().Equal("một\nhai", "bông");
    }

    [Fact]
    public void Mouth_FollowsTheSound()
    {
        var mouth = new MouthTrack();
        mouth.At(0).Should().BeNull("chưa có tiếng thì không đoán");
        mouth.Start(16000, 1);
        short[] loud = [.. Enumerable.Range(0, 4800).Select(i => (short)(12000 * Math.Sin(i * 0.2)))];
        mouth.Add(loud);
        mouth.Add(new short[4800]);
        mouth.At(100).Should().BeGreaterThan(0.7);
        mouth.At(500).Should().BeLessThan(0.05);
        mouth.At(5000).Should().Be(0, "hết tiếng thì ngậm");
    }

    [Fact]
    public void Mouth_IsTheSame_HoweverTheSoundIsCut()
    {
        byte[] sound = [.. Enumerable.Range(0, 6400).SelectMany(i => BitConverter.GetBytes((short)(9000 * Math.Sin(i * 0.1) * Math.Sin(i * 0.002))))];
        var whole = new MouthTrack();
        whole.Start(16000, 1);
        whole.Add(sound);
        var pieces = new MouthTrack();
        pieces.Start(16000, 1);
        for (int i = 0; i < sound.Length; i += 350) pieces.Add(sound.AsSpan(i, Math.Min(350, sound.Length - i)));
        for (int ms = 0; ms < 380; ms += 10) pieces.At(ms).Should().Be(whole.At(ms));
    }

    [Fact]
    public void Words_AreNeverLost_WhenTheRecogniserRestarts()
    {
        var heard = new HeardSoFar();
        heard.Hear("I want");
        heard.Hear("I want to");
        heard.Hear("");
        heard.Text.Should().Be("I want to");
        heard.Keep("I want two");
        heard.Hear("cups of");
        heard.Text.Should().Be("I want two cups of");
        heard.Keep();
        heard.Keep(null);
        heard.Text.Should().Be("I want two cups of");
    }

    private sealed class Server(params Func<HttpRequestMessage, HttpResponseMessage>[] answers) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!.AbsolutePath.Split('/')[^1]);
            return Task.FromResult(answers[Math.Min(Asked.Count, answers.Length) - 1](request));
        }
    }

    private sealed class Signed : ITokenStorageService
    {
        public Task SaveSessionAsync(AuthResponse auth) => Task.CompletedTask;
        public Task<string?> GetAccessTokenAsync() => Task.FromResult<string?>("a");
        public Task<string?> GetRefreshTokenAsync() => Task.FromResult<string?>("r");
        public Task<DateTime?> GetAccessTokenExpiresAtAsync() => Task.FromResult<DateTime?>(DateTime.UtcNow.AddHours(1));
        public Task<UserProfileDto?> GetCachedUserAsync() => Task.FromResult<UserProfileDto?>(null);
        public Task ClearSessionAsync() => Task.CompletedTask;
        public DateTime? GetLastSyncedAtUtc() => null;
        public void SetLastSyncedAtUtc(DateTime? utcTimestamp) { }
        public string GetApiBaseUrl() => "http://localhost";
        public void SetApiBaseUrl(string url) { }
    }

    private static HttpResponseMessage Stream(params AiTutorStreamEvent[] events) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(string.Concat(events.Select(e => $"data: {JsonSerializer.Serialize(e, Web)}\n\n")), Encoding.UTF8, "text/event-stream")
    };

    private static AiTutorTurnResponse Turn(string says)
    {
        var mine = new AiTutorMessageDto(Guid.NewGuid(), AiTutorRole.User, "Hi", null, false, DateTime.UtcNow);
        var reply = mine with { Id = Guid.NewGuid(), Role = AiTutorRole.Assistant, Content = says, Face = "excited" };
        var quota = JsonSerializer.Deserialize<AiTutorQuotaDto>("{}", Web)!;
        return new AiTutorTurnResponse(new AiTutorSessionDto(Guid.NewGuid(), "bong", "", "Bông", "A2", default, 1, 0, DateTime.UtcNow, [mine, reply]), mine, reply, null, null, quota);
    }

    private static async Task<(Application.Common.Result<AiTutorTurnResponse> Result, List<string> Heard, Server Server)> SendAsync(params Func<HttpRequestMessage, HttpResponseMessage>[] answers)
    {
        var server = new Server(answers);
        var api = new VinaFlashApiClient(new HttpClient(server) { BaseAddress = new Uri("http://localhost") }, new Signed(), new SystemDateTimeProvider());
        var heard = new List<string>();
        var result = await api.StreamAiTutorMessageAsync(Guid.NewGuid(), new SendAiTutorMessageRequest("Hi", false, "k"), e => heard.Add($"{e.Type}:{e.Text}"));
        return (result, heard, server);
    }

    [Fact]
    public async Task AReply_IsHeardSentenceBySentence()
    {
        var turn = Turn("Hello! How are you?");
        var (result, heard, _) = await SendAsync(_ => Stream(new("open"), new("face", "happy"), new("say", "Hello!"), new("say", "How are you?", 1), new("lạ", "bỏ qua"), new("done", Turn: turn)));
        result.Value!.AssistantMessage.Content.Should().Be("Hello! How are you?");
        heard.Should().ContainInOrder("face:happy", "say:Hello!", "say:How are you?");
    }

    [Fact]
    public async Task ACutReply_KeepsWhatWasHeard_AndSaysSo()
    {
        var (result, heard, _) = await SendAsync(_ => Stream(new("open"), new("say", "Hello!")));
        result.ErrorCode.Should().Be(VinaFlashApiClient.StreamCut);
        heard.Should().Contain("say:Hello!");
    }

    [Fact]
    public async Task LeavingMidReply_NeverThrowsAtTheOneWhoLeaves()
    {
        using var here = new CancellationTokenSource();
        var api = new VinaFlashApiClient(new HttpClient(new Server(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StuckStream()) })) { BaseAddress = new Uri("http://localhost") }, new Signed(), new SystemDateTimeProvider());
        var talking = api.StreamAiTutorMessageAsync(Guid.NewGuid(), new SendAiTutorMessageRequest("Hi", false, "k"), _ => { }, here.Token);
        await Task.Delay(100);
        here.Invoking(h => h.Cancel()).Should().NotThrow("nút Home hủy lượt ngay trên luồng giao diện");
        await FluentActions.Awaiting(() => talking.WaitAsync(TimeSpan.FromSeconds(5))).Should().ThrowAsync<Exception>();
    }

    /// <summary>Như tầng mạng của Android: đọc không bao giờ xong, đóng giữa chừng thì ném lỗi.</summary>
    private sealed class StuckStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => new(new TaskCompletionSource<int>().Task);
        protected override void Dispose(bool disposing) => throw new InvalidOperationException("Unbalanced enter/exit");
    }

    [Theory]
    [InlineData("could I have a cup", true)]
    [InlineData("could I have a cup of iced coffee", false)]
    public void AComma_IsNotTheEndOfTheSentence(string heard, bool goesOn)
    {
        int words = "Could I have a cup of iced coffee, please?".Split(' ').Length;
        new Application.Speaking.Dictation("en-US", TimeSpan.FromSeconds(12), UntilPause: true, ExpectedWords: words).StillShort(heard).Should().Be(goesOn);
    }

    [Fact]
    public async Task ANamedRefusal_ReachesTheApp()
    {
        var (result, _, _) = await SendAsync(_ => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("""{"title":"AI_CONSENT_REQUIRED","detail":"Bạn cần đồng ý trước."}""", Encoding.UTF8, "application/problem+json") });
        result.ErrorCode.Should().Be("AI_CONSENT_REQUIRED", "app dựa vào tên này để mở màn xin phép");
        result.ErrorMessage.Should().Contain("đồng ý");
    }

    [Fact]
    public async Task AnOldServer_StillAnswers_InWholeReplies()
    {
        var (result, heard, server) = await SendAsync(_ => new HttpResponseMessage(HttpStatusCode.NotFound), _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(Turn("Hello! How are you?"), Web), Encoding.UTF8, "application/json") });
        result.IsSuccess.Should().BeTrue();
        heard.Should().ContainInOrder("face:excited", "say:Hello!", "say:How are you?");
        server.Asked.Should().Equal("stream", "messages");
    }
}
