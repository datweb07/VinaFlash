using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

/// <summary>Đồng hồ máy chủ chỉnh được, để test sang ngày mới mà không phải đợi.</summary>
public sealed class MovableClock : IDateTimeProvider
{
    public TimeSpan Offset { get; set; }
    public DateTime UtcNow => DateTime.UtcNow + Offset;
}

/// <summary>Nhà cung cấp AI giả nhưng mang tên thật, để phần bán gói coi như AI đã được cấu hình.</summary>
public sealed class ReadyAi : IAiTutor
{
    public string ProviderName => "TestAi";
    public Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default) =>
        new FakeAiTutorProvider().GenerateReplyAsync(request, ct);
}

public class EnergyApiFactory : PaymentApiFactory
{
    public MovableClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
            services.RemoveAll<IAiTutor>();
            services.AddSingleton<IAiTutor, ReadyAi>();
        });
    }

    public Task SetAsync(string key, string json) => this.WithDbAsync(async db =>
    {
        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
        if (row is null) db.AppSettings.Add(row = new AppSetting { Key = key });
        row.ValueJson = json;
        return await db.SaveChangesAsync();
    });

    /// <summary>Tài khoản đã hết những ngày đầu học thoải mái và đã từng học một bài.</summary>
    public async Task<TestAccount> CreateLearnerAsync(int balance = 30)
    {
        var account = await this.CreateAccountAsync();
        await account.Client.GetFromJsonAsync<EnergyDto>("/api/energy");
        await this.WithDbAsync(async db =>
        {
            var lesson = await db.Lessons.OrderByDescending(l => l.Id).FirstAsync();
            db.LessonAttempts.Add(new LessonAttempt { UserId = account.Id, LessonId = lesson.Id, TotalQuestions = 1, CorrectCount = 0, WrongCount = 1, DurationSeconds = 5,
                CompletedAt = Clock.UtcNow.AddDays(-2), CreatedAt = Clock.UtcNow.AddDays(-2) });
            await db.SaveChangesAsync();
            var past = Clock.UtcNow.AddMinutes(-1);
            return await db.EnergyAccounts.Where(a => a.UserId == account.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.WelcomeUntilUtc, past).SetProperty(a => a.Balance, balance));
        });
        return account;
    }
}

public sealed class EnergyIntegrationTests : IClassFixture<EnergyApiFactory>, IDisposable
{
    private readonly EnergyApiFactory _factory;

    public EnergyIntegrationTests(EnergyApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.Offset = TimeSpan.Zero;
    }

    public void Dispose() => _factory.Clock.Offset = TimeSpan.Zero;

    private Task<List<Guid>> LessonsAsync() => _factory.WithDbAsync(db => db.Lessons.OrderBy(l => l.Id).Select(l => l.Id).Take(6).ToListAsync());

    private static async Task<EnergyDto> EnergyAsync(TestAccount a) => (await a.Client.GetFromJsonAsync<EnergyDto>("/api/energy"))!;

    private static async Task<StartLessonResult> StartAsync(TestAccount a, Guid lesson, Guid? key = null)
    {
        var response = await a.Client.PostAsJsonAsync("/api/energy/start", new StartLessonRequest(key ?? Guid.NewGuid(), lesson));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<StartLessonResult>())!;
    }

    private static async Task<LessonAttemptResultDto> FinishAsync(TestAccount a, Guid lesson, int won = 0)
    {
        var response = await a.Client.PostAsJsonAsync("/api/progress/attempts", new SubmitLessonAttemptRequest(Guid.NewGuid(), lesson, 6, 6, 0, 60, EnergyWon: won));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LessonAttemptResultDto>())!;
    }

    private async Task LedgerMatchesAsync(TestAccount a, int startedWith)
    {
        var (sum, balance) = await _factory.WithDbAsync(async db =>
            (await db.EnergyTransactions.Where(t => t.UserId == a.Id).SumAsync(t => t.Amount), (await db.EnergyAccounts.SingleAsync(x => x.UserId == a.Id)).Balance));
        balance.Should().Be(startedWith + sum, "số dư phải luôn khớp sổ");
        balance.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task NewLearner_HasThreeFreeDays_ThenPaysPerLesson()
    {
        var a = await _factory.CreateAccountAsync();
        var first = await EnergyAsync(a);
        first.Should().Match<EnergyDto>(e => e.Enabled && e.Balance == 30 && e.Unlimited == UnlimitedReason.Newcomer);
        first.UnlimitedUntilUtc.Should().BeCloseTo(DateTime.UtcNow.AddDays(3), TimeSpan.FromMinutes(2));
        var lessons = await LessonsAsync();
        (await StartAsync(a, lessons[0])).Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 0);
        await FinishAsync(a, lessons[0]);

        _factory.Clock.Offset = TimeSpan.FromDays(3.1);
        (await EnergyAsync(a)).IsUnlimited.Should().BeFalse();
        (await StartAsync(a, lessons[1])).Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 15 && r.Energy.Balance == 15);
    }

    [Fact]
    public async Task AccountFromBeforeEnergyExisted_GetsAWeek()
    {
        var a = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == a.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.CreatedAt, DateTime.UtcNow.AddMonths(-2))));
        var energy = await EnergyAsync(a);
        energy.Unlimited.Should().Be(UnlimitedReason.Welcome);
        energy.UnlimitedUntilUtc.Should().BeCloseTo(DateTime.UtcNow.AddDays(7), TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task ChargesOnce_ResumingAndReplayingAreFree_AndRunningOutBlocksNothingElse()
    {
        var a = await _factory.CreateLearnerAsync();
        var lessons = await LessonsAsync();
        var key = Guid.NewGuid();
        (await StartAsync(a, lessons[0], key)).Charged.Should().Be(15);
        (await StartAsync(a, lessons[0], key)).Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 15 && r.Energy.Balance == 15, "gửi lại cùng mã chỉ tính một lần");
        var resumed = await StartAsync(a, lessons[0]);
        resumed.Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 0 && r.Energy.Balance == 15);
        resumed.Energy.OpenLessonIds.Should().Equal(lessons[0]);
        await FinishAsync(a, lessons[0]);
        (await StartAsync(a, lessons[0])).Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 0 && r.Energy.OpenLessonIds.Count == 0);

        (await StartAsync(a, lessons[1])).Energy.Balance.Should().Be(0);
        (await StartAsync(a, lessons[2])).Should().Match<StartLessonResult>(r => !r.Allowed && r.Charged == 0 && r.Energy.Balance == 0);
        (await StartAsync(a, lessons[1])).Allowed.Should().BeTrue("bài đang học dở luôn vào lại được");
        // App bản cũ không biết năng lượng vẫn nộp bài được
        (await FinishAsync(a, lessons[2])).XpAwarded.Should().BeGreaterThan(0);
        await LedgerMatchesAsync(a, 30);
    }

    [Fact]
    public async Task TwoDevicesAtOnce_ChargeTheSameLessonOnce_AndNeverGoNegative()
    {
        var a = await _factory.CreateLearnerAsync();
        var lessons = await LessonsAsync();
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => StartAsync(a, lessons[0])));
        (await EnergyAsync(a)).Balance.Should().Be(15);

        var results = await Task.WhenAll(lessons.Skip(1).Take(4).Select(l => StartAsync(a, l)));
        results.Count(r => r.Allowed).Should().Be(1);
        (await EnergyAsync(a)).Balance.Should().Be(0);
        await LedgerMatchesAsync(a, 30);
    }

    [Fact]
    public async Task MidnightRefillsOnce_AndMovingTimeZoneGivesNothingExtra()
    {
        var a = await _factory.CreateLearnerAsync();
        var lessons = await LessonsAsync();
        await StartAsync(a, lessons[0]);
        await StartAsync(a, lessons[1]);
        var empty = await EnergyAsync(a);
        empty.Balance.Should().Be(0);

        _factory.Clock.Offset = empty.NextRefillAtUtc - DateTime.UtcNow - TimeSpan.FromSeconds(30);
        (await EnergyAsync(a)).Balance.Should().Be(0);
        _factory.Clock.Offset = empty.NextRefillAtUtc - DateTime.UtcNow + TimeSpan.FromSeconds(30);
        var refilled = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => EnergyAsync(a)));
        refilled.Should().OnlyContain(e => e.Balance == 30);

        await StartAsync(a, lessons[2]);
        foreach (string zone in new[] { "Pacific/Pago_Pago", "Asia/Ho_Chi_Minh", "America/New_York", "Asia/Ho_Chi_Minh" })
        {
            await _factory.WithDbAsync(async db =>
            {
                var stats = await db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == a.Id);
                if (stats is null) db.UserProfileStats.Add(stats = new UserProfileStats { UserId = a.Id });
                stats.TimeZoneId = zone;
                return await db.SaveChangesAsync();
            });
            (await EnergyAsync(a)).Balance.Should().Be(15, "đổi múi giờ sang {0} không được đầy lại lần nữa", zone);
        }

        await LedgerMatchesAsync(a, 30);
    }

    [Fact]
    public async Task Refund_GivesBackExactlyWhatWasPaid_OnlyBeforeAnyResult()
    {
        var a = await _factory.CreateLearnerAsync();
        var lessons = await LessonsAsync();
        async Task<int> RefundAsync(Guid lesson) =>
            (await (await a.Client.PostAsJsonAsync("/api/energy/refund", new RefundLessonRequest(lesson))).Content.ReadFromJsonAsync<EnergyDto>())!.Balance;

        (await RefundAsync(lessons[0])).Should().Be(30, "chưa học thì không có gì để hoàn");
        await StartAsync(a, lessons[0]);
        (await RefundAsync(lessons[0])).Should().Be(30);
        (await RefundAsync(lessons[0])).Should().Be(30, "một lần học chỉ hoàn một lần");
        (await StartAsync(a, lessons[0])).Charged.Should().Be(15);
        await FinishAsync(a, lessons[0]);
        (await RefundAsync(lessons[0])).Should().Be(15);
        for (int i = 0; i < 3; i++)
        {
            await StartAsync(a, lessons[1]);
            await RefundAsync(lessons[1]);
        }

        (await EnergyAsync(a)).Balance.Should().Be(0, "mỗi ngày chỉ hoàn 3 lần");
        await LedgerMatchesAsync(a, 30);
    }

    [Fact]
    public async Task Practice_AddsEnergyUpToTheDailyLimit_AndComboIsCapped()
    {
        var a = await _factory.CreateLearnerAsync(0);
        var ids = await _factory.WithDbAsync(db => db.Exercises.Select(e => e.Id).Take(5).ToListAsync());
        for (int i = 1; i <= 7; i++)
        {
            var request = new SubmitPracticeResultRequest(Guid.NewGuid(), PracticeMode.SmartDaily, null, null, 5,
                ids.Select(id => new PracticeAnswerItemDto(id, SkillType.Reading, "Ôn", true)).ToList());
            var result = (await (await a.Client.PostAsJsonAsync("/api/practice/submit", request)).Content.ReadFromJsonAsync<SubmitPracticeResultDto>())!;
            result.EnergyAwarded.Should().Be(i <= 6 ? 5 : 0);
            await a.Client.PostAsJsonAsync("/api/practice/submit", request);
        }

        (await EnergyAsync(a)).Should().Match<EnergyDto>(e => e.Balance == 30 && e.PracticeRewardsLeft == 0);
        var lessons = await LessonsAsync();
        (await FinishAsync(a, lessons[0], won: 999)).EnergyAwarded.Should().Be(5);
        (await FinishAsync(a, lessons[0], won: 4)).EnergyAwarded.Should().Be(4);
        (await FinishAsync(a, lessons[0], won: 5)).EnergyAwarded.Should().Be(1, "một ngày tối đa 10");
        (await EnergyAsync(a)).Balance.Should().Be(40, "phần thưởng được vượt mức đầy");
        await LedgerMatchesAsync(a, 0);
    }

    [Fact]
    public async Task Buying_TakesCoinsAndGivesEnergyTogether_OrNeither()
    {
        var a = await _factory.CreateLearnerAsync(0);
        var broke = await a.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, Guid.NewGuid()));
        broke.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await EnergyAsync(a)).Balance.Should().Be(0);

        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IEconomyService>().CreditAsync(a.Id, CurrencyType.Coin, 500, WalletTransactionReason.AdminAdjustment,
                $"test:{a.Id}", enforceDailyCoinCap: false);
        }

        var key = Guid.NewGuid();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => a.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, key))));
        (await EnergyAsync(a)).Should().Match<EnergyDto>(e => e.Balance == 30 && e.RefillsLeft == 2);
        await a.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, Guid.NewGuid()));
        await a.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, Guid.NewGuid()));
        (await a.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await EnergyAsync(a)).Balance.Should().Be(90);
        (await a.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Coins.Should().Be(500 - 3 * 45);
        await LedgerMatchesAsync(a, 0);
    }

    [Fact]
    public async Task OfflineWork_IsNeverRejected_AndIsCountedOnce()
    {
        var a = await _factory.CreateLearnerAsync(20);
        var lessons = await LessonsAsync();
        var now = DateTime.UtcNow;
        var entries = new List<OfflineEnergyEntry>
        {
            new(Guid.NewGuid(), OfflineEnergyKind.Lesson, lessons[0], now.AddDays(-2)),
            new(Guid.NewGuid(), OfflineEnergyKind.Lesson, lessons[1], now),
            new(Guid.NewGuid(), OfflineEnergyKind.Lesson, lessons[2], now.AddYears(3)),
            new(Guid.NewGuid(), OfflineEnergyKind.Lesson, lessons[2], now.AddYears(3)),
            new(Guid.NewGuid(), OfflineEnergyKind.Lesson, Guid.NewGuid(), now),
            new(Guid.NewGuid(), OfflineEnergyKind.Practice, null, now),
            new(Guid.NewGuid(), OfflineEnergyKind.RanOut, lessons[3], now)
        };
        async Task<EnergyDto> SyncAsync() => (await (await a.Client.PostAsJsonAsync("/api/energy/sync", new SyncEnergyRequest(entries))).Content.ReadFromJsonAsync<EnergyDto>())!;

        // Bài hôm trước không trừ vào hôm nay; bài hôm nay trừ 15; bài kế tiếp chỉ còn 5 thì trừ hết chứ không âm
        (await SyncAsync()).Balance.Should().Be(0);
        (await Task.WhenAll(SyncAsync(), SyncAsync(), SyncAsync())).Should().OnlyContain(e => e.Balance == 0);
        (await _factory.WithDbAsync(db => db.EnergyTransactions.CountAsync(t => t.UserId == a.Id && t.Reason == EnergyReason.LessonStart))).Should().Be(3);
        await LedgerMatchesAsync(a, 20);
    }

    [Fact]
    public async Task KillSwitch_StopsChargingAtOnce()
    {
        var a = await _factory.CreateLearnerAsync(0);
        var lessons = await LessonsAsync();
        try
        {
            await _factory.SetAsync(EnergyRules.SettingKey, """{"enabled":false}""");
            (await EnergyAsync(a)).Enabled.Should().BeFalse();
            (await StartAsync(a, lessons[0])).Should().Match<StartLessonResult>(r => r.Allowed && r.Charged == 0);
        }
        finally
        {
            await _factory.SetAsync(EnergyRules.SettingKey, "{}");
        }

        (await StartAsync(a, lessons[0])).Allowed.Should().BeFalse();
    }

    [Fact]
    public async Task EverythingNeedsSignIn()
    {
        var guest = _factory.CreateClient();
        foreach (string path in new[] { "/api/energy", "/api/plans", "/api/plans/mine", "/api/admin/plans/settings" })
        {
            (await guest.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }

        var a = await _factory.CreateAccountAsync();
        (await a.Client.GetAsync("/api/admin/plans/settings")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
