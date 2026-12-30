using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Unit;

public sealed class LoopbackReturnTests
{
    [Fact]
    public async Task ItIgnoresNoise_AndTakesTheRealAnswer()
    {
        using var back = new LoopbackReturn();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{back.Port}") };
        // Chrome hay mở sẵn một kết nối rỗng rồi để đó
        using var idle = new TcpClient();
        await idle.ConnectAsync(IPAddress.Loopback, back.Port);
        var waiting = back.WaitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(30)).Token);

        (await http.GetAsync("/favicon.ico")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        waiting.IsCompleted.Should().BeFalse();
        string page = await http.GetStringAsync("/?code=abc-123");

        page.Should().Contain("Xong rồi!");
        (await waiting).Query.Should().Be("?code=abc-123");
    }

    [Fact]
    public async Task ItStopsWhenTheLearnerGivesUp()
    {
        using var back = new LoopbackReturn();
        using var stop = new CancellationTokenSource();
        var waiting = back.WaitAsync(stop.Token);

        await stop.CancelAsync();

        await waiting.Invoking(w => w).Should().ThrowAsync<OperationCanceledException>();
    }
}
