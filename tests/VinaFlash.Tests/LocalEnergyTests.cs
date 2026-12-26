using System.Reflection;
using VinaFlash.Application.Common;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Persistence.Models;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests;

/// <summary>Năng lượng trên máy khi chưa đăng nhập, khi mất mạng và khi nghe máy chủ.</summary>
public sealed class LocalEnergyTests : IAsyncLifetime
{
    private sealed class Clock : IDateTimeProvider, IBootClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 26, 3, 0, 0, DateTimeKind.Utc);
        public long Milliseconds { get; set; } = 1_000_000;

        public void Pass(TimeSpan time)
        {
            UtcNow += time;
            Milliseconds += (long)time.TotalMilliseconds;
        }
    }

    public class FakeApi : DispatchProxy
    {
        public Dictionary<string, Func<object?[], object>> Answers { get; } = [];
        public List<(string Name, object? Body)> Calls { get; } = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Calls.Add((method!.Name, args!.FirstOrDefault()));
            if (Answers.TryGetValue(method.Name, out var answer)) return answer(args!);
            var result = method.ReturnType.GetGenericArguments()[0];
            var failure = result.GetMethod("Failure", [typeof(string), typeof(string)])!.Invoke(null, ["NETWORK_ERROR", "x"]);
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(result).Invoke(null, [failure]);
        }
    }

    private static readonly Guid Lesson = Guid.NewGuid(), Other = Guid.NewGuid(), Third = Guid.NewGuid();
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vf_energy_{Guid.NewGuid():N}.db3");
    private readonly Clock _clock = new();
    private readonly IApiClient _api = DispatchProxy.Create<IApiClient, FakeApi>();
    private ITokenStorageService _tokens = null!;
    private bool _signedIn;
    private LocalDbContext _db = null!;
    private LocalEnergyService _energy = null!;

    private FakeApi Api => (FakeApi)(object)_api;

    public async Task InitializeAsync()
    {
        _db = new LocalDbContext(new LocalDatabaseOptions(_path));
        _tokens = DispatchProxy.Create<ITokenStorageService, FakeApi>();
        ((FakeApi)(object)_tokens).Answers["GetAccessTokenAsync"] = _ => Task.FromResult(_signedIn ? "phiên" : null);
        _energy = new LocalEnergyService(_db, _api, _tokens, _clock, new XpStreakCalculator(), _clock);
        Api.Answers["GetAuthFeaturesAsync"] = _ => Task.FromResult(Result<AuthFeaturesDto>.Success(new AuthFeaturesDto(true, null, EnergyRules.Default)));
        // Đã học một bài từ trước, nên bài đầu tiên miễn phí không còn áp dụng
        var conn = await _db.GetConnectionAsync();
        await conn.InsertAsync(new LessonAttemptRecord { Id = Guid.NewGuid(), LessonId = Guid.NewGuid(), IsPassed = true, CompletedAt = _clock.UtcNow });
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
            // Windows đôi khi giữ file thêm một lúc
        }
    }

    private async Task PastWelcomeAsync()
    {
        await _energy.RefreshAsync();
        _clock.Pass(TimeSpan.FromDays(8));
    }

    [Fact]
    public async Task OldServer_MeansNoEnergyAtAll()
    {
        Api.Answers["GetAuthFeaturesAsync"] = _ => Task.FromResult(Result<AuthFeaturesDto>.Success(new AuthFeaturesDto(true)));
        Assert.False((await _energy.RefreshAsync()).Enabled);
        var pass = await _energy.StartLessonAsync(Lesson);
        Assert.True(pass is { Allowed: true, Charged: 0 });
    }

    [Fact]
    public async Task Guest_HasAWelcomeWeek_ThenPaysOncePerLesson_AndRunsOut()
    {
        Assert.Equal(UnlimitedReason.Welcome, (await _energy.RefreshAsync()).Unlimited);
        Assert.Equal(0, (await _energy.StartLessonAsync(Lesson)).Charged);

        _clock.Pass(TimeSpan.FromDays(8));
        Assert.Equal(15, (await _energy.StartLessonAsync(Lesson)).Charged);
        Assert.Equal(0, (await _energy.StartLessonAsync(Lesson)).Charged); // quay lại bài dở
        Assert.Equal(15, (await _energy.StartLessonAsync(Other)).Charged);
        var last = await _energy.StartLessonAsync(Third);
        Assert.True(last is { Allowed: false, Charged: 0 });

        Assert.Equal(5, await _energy.RewardGuestPracticeAsync());
        _clock.Pass(TimeSpan.FromDays(1));
        Assert.Equal(30, (await _energy.GetAsync()).Balance);
    }

    [Fact]
    public async Task Refund_GivesBack_AndIsLimited()
    {
        await PastWelcomeAsync();
        for (int i = 0; i < 3; i++)
        {
            await _energy.StartLessonAsync(Lesson);
            Assert.True(await _energy.RefundAsync(Lesson));
            Assert.Equal(30, (await _energy.GetAsync()).Balance);
        }

        await _energy.StartLessonAsync(Lesson);
        Assert.False(await _energy.RefundAsync(Lesson));
        Assert.Equal(0, (await _energy.StartLessonAsync(Lesson)).Charged); // không hoàn được thì vào lại vẫn miễn phí
    }

    [Fact]
    public async Task MovingTheClockForward_GivesNothing()
    {
        await PastWelcomeAsync();
        await _energy.StartLessonAsync(Lesson);
        _clock.UtcNow += TimeSpan.FromDays(1); // chỉ đồng hồ đổi, máy chưa chạy thêm
        Assert.Equal(15, (await _energy.GetAsync()).Balance);
    }

    [Fact]
    public async Task LostAnswer_IsSentAgainWithTheSameKey()
    {
        await PastWelcomeAsync();
        _signedIn = true;
        Assert.Equal(15, (await _energy.StartLessonAsync(Lesson)).Charged);
        var tried = (StartLessonRequest)Api.Calls.Last(c => c.Name == "StartEnergyLessonAsync").Body!;

        var server = await _energy.GetAsync();
        Api.Answers["SyncEnergyAsync"] = _ => Task.FromResult(Result<EnergyDto>.Success(server with { Balance = 12 }));
        Api.Answers["GetEnergyAsync"] = _ => Task.FromResult(Result<EnergyDto>.Success(server with { Balance = 11 }));
        Assert.Equal(12, (await _energy.RefreshAsync()).Balance);
        var sent = (SyncEnergyRequest)Api.Calls.Last(c => c.Name == "SyncEnergyAsync").Body!;
        Assert.Equal(tried.Key, Assert.Single(sent.Entries).Key);
        Assert.Equal(11, (await _energy.RefreshAsync()).Balance); // đã gửi rồi thì không gửi lại
    }

    [Fact]
    public async Task Combo_HasADailyCeiling()
    {
        await PastWelcomeAsync();
        Assert.Equal(6, await _energy.AddComboAsync(6));
        Assert.Equal(4, await _energy.AddComboAsync(6));
        Assert.Equal(0, await _energy.AddComboAsync(6));
    }

    [Fact]
    public void Redo_RepeatsMisses_AtMostTwice_InOrder()
    {
        var queue = new RedoQueue<string>();
        queue.Miss("a");
        queue.Miss("b");
        queue.Miss("a");
        Assert.Equal("a", queue.Next());
        queue.Record(false);
        Assert.Equal("b", queue.Next());
        queue.Record(true);
        Assert.Equal("a", queue.Next());
        queue.Record(false);
        Assert.Null(queue.Next());
        Assert.Equal((1, 2), (queue.Fixed, queue.Settled));
    }

    [Fact]
    public void Redo_CanDropWhatCannotBeDoneNow()
    {
        var queue = new RedoQueue<string>();
        foreach (string item in new[] { "nghe 1", "đọc", "nghe 2" }) queue.Miss(item);
        queue.Next();
        queue.Drop(i => i.StartsWith("nghe"));
        Assert.Null(queue.Current);
        Assert.Equal("đọc", queue.Next());
        Assert.False(queue.HasMore);
        Assert.Equal(2, queue.Settled);
    }
}
