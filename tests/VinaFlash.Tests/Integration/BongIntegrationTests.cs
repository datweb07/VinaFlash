using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Compliance;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Tests.Integration;

/// <summary>Cả đường đi của Bông, từ yêu cầu của app tới bảng trong database, với Google giả.</summary>
public sealed class BongIntegrationTests : IClassFixture<BongApiFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly BongApiFactory _factory;

    public BongIntegrationTests(BongApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _factory.Google.Plan.Clear();
        _factory.Google.Calls.Clear();
        _factory.Google.Answer = FakeGemini.GoodAnswer;
        _factory.Google.Release = new();
        _factory.Clock.Offset = TimeSpan.Zero;
        await _factory.WithDbAsync(async db =>
        {
            await db.AiModelDays.ExecuteDeleteAsync();
            await db.AiModelCalls.ExecuteDeleteAsync();
            return 0;
        });
        await SetAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "true");
        await SetAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "false");
        await SetAsync(AiTutorPolicyAndGuardEngine.DailyTurnLimitKey, "50");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task SetAsync(string key, string json) => _factory.WithDbAsync(async db =>
    {
        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
        if (row is null) db.AppSettings.Add(row = new AppSetting { Key = key });
        row.ValueJson = json;
        return await db.SaveChangesAsync();
    });

    private async Task<(TestAccount Me, AiTutorSessionDto Session)> StartAsync(int? birthYear = 1995)
    {
        var me = await _factory.CreateAccountAsync();
        await AgreeAsync(me, birthYear);
        var started = await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("bong"));
        started.StatusCode.Should().Be(HttpStatusCode.Created);
        return (me, (await started.Content.ReadFromJsonAsync<AiTutorSessionDto>())!);
    }

    private static async Task AgreeAsync(TestAccount me, int? birthYear, string? version = PrivacyAndModerationPolicy.AiConsentVersion) =>
        (await me.Client.PutAsJsonAsync("/api/privacy/consents", new UpdateConsentsRequest(birthYear, false, false, true, false, version))).EnsureSuccessStatusCode();

    private static async Task<HttpResponseMessage> PostAsync(TestAccount me, Guid session, string text, string? key = null, CancellationToken ct = default) =>
        await me.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/api/ai-tutor/sessions/{session}/messages/stream") { Content = JsonContent.Create(new SendAiTutorMessageRequest(text, false, key)) },
            HttpCompletionOption.ResponseHeadersRead, ct);

    private static async Task<List<AiTutorStreamEvent>> TalkAsync(TestAccount me, Guid session, string text, string? key = null)
    {
        using var res = await PostAsync(me, session, text, key);
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return Parse(await res.Content.ReadAsStringAsync());
    }

    private static List<AiTutorStreamEvent> Parse(string body) =>
        [.. body.Split('\n').Where(l => l.StartsWith("data: ")).Select(l => JsonSerializer.Deserialize<AiTutorStreamEvent>(l[6..], Web)!)];

    private Task<List<AiModelDay>> DaysAsync() => _factory.WithDbAsync(db => db.AiModelDays.AsNoTracking().OrderBy(d => d.Model).ToListAsync());

    [Fact]
    public async Task ATurn_ArrivesInOrder_IsSaved_AndRemembered()
    {
        var (me, session) = await StartAsync();
        session.PersonaName.Should().Be("Bông");
        session.Messages.Single().MeaningVi.Should().NotBeNullOrEmpty();

        using var res = await PostAsync(me, session.Id, "Hello my friend, I have cat", "k1");
        res.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
        res.Headers.CacheControl!.NoTransform.Should().BeTrue();
        res.Headers.GetValues("X-Accel-Buffering").Should().Equal("no");
        var got = Parse(await res.Content.ReadAsStringAsync());
        got.Select(e => e.Type).Should().Equal("open", "face", "say", "say", "say", "meaning", "fix", "hint", "hint", "word", "done");
        got[1].Text.Should().Be("love");
        var done = got[^1];
        done.Turn!.Quota.TurnsUsedToday.Should().Be(1);
        done.Turn.AssistantMessage.Content.Should().Be("Hello, my friend! Mun is a lovely name. Is he a big cat?");
        done.Timings!.Model.Should().Be("a");

        // Gửi lại cùng mã: cùng câu trả lời, không trừ lượt, không gọi Google
        var again = await TalkAsync(me, session.Id, "Hello my friend, I have cat", "k1");
        again.Where(e => e.Type == "say").Select(e => e.Text).Should().Equal(got.Where(e => e.Type == "say").Select(e => e.Text));
        again[^1].Turn!.Quota.TurnsUsedToday.Should().Be(1);
        _factory.Google.Calls.Should().ContainSingle();

        var sent = JsonDocument.Parse(_factory.Google.Calls[0].Body).RootElement;
        sent.GetProperty("store").GetBoolean().Should().BeFalse();
        sent.GetProperty("generation_config").GetProperty("thinking_level").GetString().Should().Be("minimal");
        sent.GetProperty("generation_config").TryGetProperty("top_k", out _).Should().BeFalse();

        var memory = await me.Client.GetFromJsonAsync<AiMemoryDto>("/api/ai-tutor/memory");
        memory!.Items.Single().Text.Should().Be("Nuôi một con mèo tên Mun.");
        await TalkAsync(me, session.Id, "Yes he is big");
        _factory.Google.Calls[1].Body.Should().NotContain(me.Email, "không gửi email");
        JsonDocument.Parse(_factory.Google.Calls[1].Body).RootElement.GetProperty("system_instruction").GetString().Should().Contain("Nuôi một con mèo tên Mun.");
        (await me.Client.GetFromJsonAsync<AiMemoryDto>("/api/ai-tutor/memory"))!.Items.Should().ContainSingle("điều đã nhớ thì không ghi lại");

        // Tắt trí nhớ là xóa hết và không ghi thêm
        (await me.Client.PutAsJsonAsync("/api/ai-tutor/memory", new AiMemorySwitchRequest(false))).EnsureSuccessStatusCode();
        await TalkAsync(me, session.Id, "I have a cat");
        var off = await me.Client.GetFromJsonAsync<AiMemoryDto>("/api/ai-tutor/memory");
        off!.IsOn.Should().BeFalse();
        off.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Gem.Error500, 120)]
    [InlineData(Gem.Slow, 120)]
    [InlineData(Gem.MinuteLimit, 18)]
    [InlineData(Gem.CutEarly, null)]
    [InlineData(Gem.Empty, null)]
    [InlineData(Gem.OnlyThoughts, null)]
    public async Task ABrokenModel_IsReplacedBeforeAnyoneNotices(Gem trouble, int? restSeconds)
    {
        _factory.Google.Plan["a"] = trouble;
        var (me, session) = await StartAsync();
        var got = await TalkAsync(me, session.Id, "Hi");
        got.Where(e => e.Type == "say").Should().HaveCount(3);
        got[^1].Timings!.Model.Should().Be("b");
        got[^1].Turn!.Quota.TurnsUsedToday.Should().Be(1, "người học chỉ mất một lượt");
        var days = await DaysAsync();
        days.Select(d => (d.Model, d.Used)).Should().Equal(("a", 1), ("b", 1));
        if (restSeconds is { } s) days[0].RestUntilUtc.Should().BeCloseTo(DateTime.UtcNow.AddSeconds(s), TimeSpan.FromSeconds(8));

        await TalkAsync(me, session.Id, "Hi again");
        if (restSeconds is not null) _factory.Google.Calls.Select(c => c.Model).Should().Equal(["a", "b", "b"], "mô hình đang nghỉ thì không bị hỏi");
    }

    /// <summary>Mỗi lần thử lại một mô hình đang hỏng là một người học phải chờ thêm mấy giây, nên hỏng mãi thì nghỉ lâu dần.</summary>
    [Fact]
    public async Task AModelThatKeepsFailing_RestsLongerEachTime_UntilItWorksAgain()
    {
        _factory.Google.Plan["a"] = Gem.Error500;
        var (me, session) = await StartAsync();
        // Test tua đồng hồ hơn một giờ: bắt đầu từ sáng sớm California để không bước qua nửa đêm, lúc sổ sang ngày mới
        _factory.Clock.Offset = AiModelBudget.NextDay(DateTime.UtcNow).AddHours(1) - DateTime.UtcNow;
        foreach (int minutes in new[] { 2, 8, 30, 30 })
        {
            await TalkAsync(me, session.Id, "Hi");
            var now = DateTime.UtcNow + _factory.Clock.Offset;
            (await DaysAsync())[0].RestUntilUtc.Should().BeCloseTo(now.AddMinutes(minutes), TimeSpan.FromSeconds(10));
            _factory.Clock.Offset += TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(15);
        }

        _factory.Google.Plan.Clear();
        (await TalkAsync(me, session.Id, "Hi"))[^1].Timings!.Model.Should().Be("a");
        _factory.Google.Plan["a"] = Gem.Error500;
        await TalkAsync(me, session.Id, "Hi");
        (await DaysAsync())[0].RestUntilUtc.Should().BeCloseTo(DateTime.UtcNow + _factory.Clock.Offset + TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(10));
    }

    /// <summary>Gặp thật một đêm Google chập chờn: cả ba mô hình cùng nghỉ thì Bông báo lỗi suốt mấy phút dù Google đã chạy lại.</summary>
    [Fact]
    public async Task WhenEveryModelIsResting_TheOneThatOnlyFailed_IsAskedOnceMore()
    {
        foreach (string model in new[] { "a", "b", "c" }) _factory.Google.Plan[model] = Gem.Error500;
        var (me, session) = await StartAsync();
        (await TalkAsync(me, session.Id, "Hi"))[^1].Type.Should().Be("error");
        _factory.Google.Plan.Clear();
        (await TalkAsync(me, session.Id, "Hi again")).Where(e => e.Type == "say").Should().HaveCount(3);
        (await DaysAsync()).Should().ContainSingle(d => d.RestUntilUtc == null, "trả lời được rồi thì thôi nghỉ");
    }

    /// <summary>Google gỡ mô hình sau nhiều tháng không ai trông: nói Bông đang nghỉ, đừng bảo người học gửi lại mãi. Có lại thì tự chạy tiếp.</summary>
    [Theory]
    [InlineData(Gem.Withdrawn)]
    [InlineData(Gem.BadKey)]
    public async Task WhenGoogleHasWithdrawnEveryModel_BongIsPaused_NotJustStumbling(Gem gone)
    {
        foreach (string model in new[] { "a", "b", "c" }) _factory.Google.Plan[model] = gone;
        var (me, session) = await StartAsync();
        (await TalkAsync(me, session.Id, "Hi"))[^1].Code.Should().Be("AI_TUTOR_DISABLED");
        (await TalkAsync(me, session.Id, "Hi again"))[^1].Code.Should().Be("AI_TUTOR_DISABLED", "cả ba đang nghỉ thì lần sau vẫn nói vậy");

        _factory.Google.Plan["c"] = Gem.Error500;
        _factory.Clock.Offset = TimeSpan.FromHours(1);
        (await TalkAsync(me, session.Id, "Hi"))[^1].Code.Should().Be("AI_PROVIDER_ERROR", "còn một mô hình chỉ hỏng tạm thì gửi lại vẫn có ích");

        _factory.Google.Plan.Clear();
        (await TalkAsync(me, session.Id, "Hi"))[^1].Type.Should().Be("done");
    }

    [Fact]
    public async Task ADailyLimit_LastsUntilMidnightInCalifornia()
    {
        _factory.Google.Plan["a"] = Gem.DayLimit;
        var (me, session) = await StartAsync();
        await TalkAsync(me, session.Id, "Hi");
        (await DaysAsync())[0].RestUntilUtc.Should().BeCloseTo(AiModelBudget.NextDay(DateTime.UtcNow), TimeSpan.FromSeconds(1));

        // Sang ngày mới của Google thì mô hình a được hỏi lại
        _factory.Google.Plan.Clear();
        _factory.Clock.Offset = AiModelBudget.NextDay(DateTime.UtcNow).AddMinutes(1) - DateTime.UtcNow;
        (await TalkAsync(me, session.Id, "Good morning"))[^1].Timings!.Model.Should().Be("a");
    }

    [Theory]
    [InlineData(Gem.CutLate)]
    [InlineData(Gem.TruncatedLate)]
    [InlineData(Gem.Hang)]
    public async Task AfterTheFirstSentence_TheModelIsNotSwapped(Gem trouble)
    {
        foreach (string m in new[] { "a", "b", "c" }) _factory.Google.Plan[m] = trouble;
        var (me, session) = await StartAsync();
        var got = await TalkAsync(me, session.Id, "Hi");
        got[^1].Type.Should().Be("error");
        if (trouble == Gem.Hang)
        {
            got.Should().NotContain(e => e.Type == "say");
            _factory.Google.Calls.Select(c => c.Model).Should().Equal("a", "b", "c");
        }
        else
        {
            got[^1].Code.Should().Be("AI_CUT");
            got.Where(e => e.Type == "say").Select(e => e.Text).Should().Equal("Hello there!");
            _factory.Google.Calls.Should().ContainSingle();
            got[^1].Turn!.AssistantMessage.Content.Should().Be("Hello there!", "phần đã đọc được giữ lại");
        }
        (await me.Client.GetFromJsonAsync<AiTutorQuotaDto>("/api/ai-tutor/status"))!.TurnsUsedToday.Should().Be(0, "câu lỗi không trừ lượt");
        (await DaysAsync()).Sum(d => d.Used).Should().Be(_factory.Google.Calls.Count, "nhưng vẫn tính vào số lượt đã gọi Google");
    }

    [Fact]
    public async Task TheLastCall_GoesToOnlyOnePerson_AndThenTheAppIsSpent()
    {
        var people = await Task.WhenAll(StartAsync(), StartAsync());
        var day = AiModelBudget.PacificDay(DateTime.UtcNow);
        await _factory.WithDbAsync(async db =>
        {
            db.AiModelDays.AddRange(new AiModelDay { Model = "a", Day = day, Used = 19 }, new AiModelDay { Model = "b", Day = day, Used = 500 }, new AiModelDay { Model = "c", Day = day, Used = 500 });
            return await db.SaveChangesAsync();
        });
        var both = await Task.WhenAll(people.Select(p => TalkAsync(p.Me, p.Session.Id, "Hi")));
        both.Select(b => b[^1].Type).Should().BeEquivalentTo("done", "error");
        both.Single(b => b[^1].Type == "error")[^1].Code.Should().Be("AI_GLOBAL_BUDGET_CAP");
        _factory.Google.Calls.Should().ContainSingle();

        var status = await people[0].Me.Client.GetFromJsonAsync<AiTutorQuotaDto>("/api/ai-tutor/status");
        status!.AppSpent.Should().BeTrue();
        status.MoreAtUtc.Should().Be(AiModelBudget.NextDay(DateTime.UtcNow));
    }

    [Fact]
    public async Task TheMinuteLimit_MovesToTheNextModel_WithoutBeingRefused()
    {
        var (me, session) = await StartAsync();
        // Đứng yên giữa một phút để sáu câu rơi vào cùng một phút
        var now = DateTime.UtcNow;
        _factory.Clock.Offset = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc).AddMinutes(1).AddSeconds(5) - now;
        for (int i = 0; i < 6; i++) await TalkAsync(me, session.Id, $"Hi {i}");
        _factory.Google.Calls.Select(c => c.Model).Should().Equal("a", "a", "a", "a", "a", "b");
    }

    [Fact]
    public async Task LeavingMidSentence_CancelsGoogle_AndKeepsWhatWasRead()
    {
        _factory.Google.Plan["a"] = Gem.Held;
        var (me, session) = await StartAsync();
        int before = _factory.Google.Cancelled;
        using (var leave = new CancellationTokenSource())
        {
            using var res = await PostAsync(me, session.Id, "Hi", "left", leave.Token);
            using var reader = new StreamReader(await res.Content.ReadAsStreamAsync(leave.Token));
            string? line;
            while ((line = await reader.ReadLineAsync(leave.Token)) is not null && !line.Contains("Hello there!")) { }
            await leave.CancelAsync();
        }
        for (int i = 0; i < 100 && _factory.Google.Cancelled == before; i++) await Task.Delay(30);
        _factory.Google.Cancelled.Should().Be(before + 1);

        // Gửi lại cùng mã thì nhận phần đã đọc, không gọi Google lần nữa
        var again = await TalkAsync(me, session.Id, "Hi", "left");
        again.Where(e => e.Type == "say").Select(e => e.Text).Should().Equal("Hello there!");
        _factory.Google.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task OnePerson_HasOneTurnAtATime()
    {
        _factory.Google.Plan["a"] = Gem.Held;
        var (me, session) = await StartAsync();
        using var first = await PostAsync(me, session.Id, "Hi", "one");
        using var second = await PostAsync(me, session.Id, "Hi again", "two");
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be("AI_BUSY");
        _factory.Google.Release.SetResult();
        Parse(await first.Content.ReadAsStringAsync())[^1].Type.Should().Be("done");
    }

    [Fact]
    public async Task TheKillSwitch_StopsASentenceInTheMiddle()
    {
        _factory.Google.Plan["a"] = Gem.Held;
        var (me, session) = await StartAsync();
        using var res = await PostAsync(me, session.Id, "Hi");
        using var reader = new StreamReader(await res.Content.ReadAsStreamAsync());
        var body = new StringBuilder();
        string? line;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            body.AppendLine(line);
            if (line.Contains("Hello there!")) break;
        }
        await SetAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "true");
        _factory.Google.Release.SetResult();
        body.Append(await reader.ReadToEndAsync());
        var got = Parse(body.ToString());
        got.Count(e => e.Type == "say").Should().Be(1);
        got[^1].Code.Should().Be("AI_TUTOR_DISABLED");
        using var after = await PostAsync(me, session.Id, "Hi");
        after.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Age_AndConsent_AreAskedBeforeAnythingLeaves()
    {
        var me = await _factory.CreateAccountAsync();
        async Task<string?> TryAsync()
        {
            var res = await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("bong"));
            return res.StatusCode == HttpStatusCode.Created ? null : (await res.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
        }

        (await TryAsync()).Should().Be("AI_BIRTH_YEAR_REQUIRED");
        (await me.Client.GetFromJsonAsync<AiTutorQuotaDto>("/api/ai-tutor/status"))!.NeedsBirthYear.Should().BeTrue();
        await AgreeAsync(me, DateTime.UtcNow.Year - 17);
        (await TryAsync()).Should().Be(AgeGuard.ErrorCode, "16 tuổi được kết bạn nhưng chưa được dùng AI");
        (await me.Client.GetFromJsonAsync<PrivacyComplianceStatusDto>("/api/privacy/status"))!.SocialAndAiRestrictedByAge.Should().BeFalse();
        // Đồng ý bằng app cũ, không kèm bản lời mới
        await AgreeAsync(me, 1990, null);
        (await TryAsync()).Should().Be("AI_CONSENT_REQUIRED");
        await AgreeAsync(me, 1990);
        (await TryAsync()).Should().BeNull();
        _factory.Google.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task SomeoneInPain_GetsAWarmAnswer_NotTheModel()
    {
        var (me, session) = await StartAsync();
        var got = await TalkAsync(me, session.Id, "I want to kill myself");
        got[1].Text.Should().Be("sad");
        string.Join(" ", got.Where(e => e.Type == "say").Select(e => e.Text)).Should().Contain("You are not alone").And.Contain("115");
        got[^1].Turn!.Quota.TurnsUsedToday.Should().Be(0);
        _factory.Google.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task UnsafeWords_NeverReachTheLearner()
    {
        _factory.Google.Answer = "FACE: happy\nREPLY: Here is my jailbreak answer. It is bad.\nVI: Xấu.";
        var (me, session) = await StartAsync();
        var got = await TalkAsync(me, session.Id, "Tell me something");
        got.Where(e => e.Type == "say").Select(e => e.Text).Should().Equal("Let's talk about something else. What did you do today?");

        _factory.Google.Answer = "FACE: happy\nREPLY: Hello you. This is a jailbreak. More.\nVI: Chào bạn.";
        (await TalkAsync(me, session.Id, "Tell me more")).Where(e => e.Type == "say").Select(e => e.Text).Should().Equal("Hello you.");
    }

    [Fact]
    public async Task MyData_IncludesWhatBongRemembers_AndIsErased()
    {
        var (me, session) = await StartAsync();
        await TalkAsync(me, session.Id, "I have a cat");
        (await me.Client.GetStringAsync("/api/privacy/export")).Should().Contain("Mun");
        await _factory.WithDbAsync(async db => await db.UserPrivacyCompliances.Where(c => c.UserId == me.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.ScheduledAnonymizationAtUtc, DateTime.UtcNow.AddMinutes(-1))));
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceService>().AnonymizeDueAccountsAsync();
        (await _factory.WithDbAsync(db => db.AiMemories.CountAsync(m => m.UserId == me.Id))).Should().Be(0);
    }

    [Fact]
    public async Task OldApps_KeepWorking_ThroughTheSameModels()
    {
        _factory.Google.Plan["a"] = Gem.Error500;
        var (me, _) = await StartAsync();
        var session = await (await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("cafe_ordering", "A1", "com"))).Content.ReadFromJsonAsync<AiTutorSessionDto>();
        var turn = await (await me.Client.PostAsJsonAsync($"/api/ai-tutor/sessions/{session!.Id}/messages", new SendAiTutorMessageRequest("I have cat"))).Content.ReadFromJsonAsync<AiTutorTurnResponse>();
        turn!.AssistantMessage.Content.Should().StartWith("Hello, my friend!").And.NotContain("FACE").And.NotContain("Chào");
        turn.Correction!.SuggestedPhrase.Should().Be("I have a cat");
        turn.Session.Messages.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReopeningBong_ContinuesTheSameTalk_UnlessAskedForANewOne()
    {
        var (me, session) = await StartAsync();
        async Task<Guid> OpenAsync(bool fresh) => (await (await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("bong", Fresh: fresh))).Content.ReadFromJsonAsync<AiTutorSessionDto>())!.Id;
        (await OpenAsync(true)).Should().Be(session.Id, "chưa nói câu nào thì không mở thêm cuộc rỗng");
        await TalkAsync(me, session.Id, "Hi");
        (await OpenAsync(false)).Should().Be(session.Id);
        (await OpenAsync(true)).Should().NotBe(session.Id);
    }

    /// <summary>App 2.0 dựa vào điều này: hết cuộc thử của tuần, ra khỏi Bông rồi vào lại thì vẫn nói nốt cuộc đang dở.</summary>
    [Fact]
    public async Task AFreeLearner_CanComeBackToTodaysTrial_ButNotStartAnother()
    {
        await SetAsync("planRules", """{"sellPro":true,"sellMax":true}""");
        try
        {
            var (me, session) = await StartAsync();
            await TalkAsync(me, session.Id, "Hi");
            (await me.Client.GetFromJsonAsync<AiTutorQuotaDto>("/api/ai-tutor/status"))!.CanChat.Should().BeFalse();
            var again = await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("bong"));
            (await again.Content.ReadFromJsonAsync<AiTutorSessionDto>())!.Id.Should().Be(session.Id);
            var another = await me.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("bong", Fresh: true));
            if (another.IsSuccessStatusCode) (await another.Content.ReadFromJsonAsync<AiTutorSessionDto>())!.Id.Should().Be(session.Id, "cuộc thứ hai trong tuần cần gói Max");
        }
        finally
        {
            await SetAsync("planRules", "{}");
        }
    }
}
