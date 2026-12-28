using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Local.Dictionary;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Integration;

/// <summary>Trí nhớ của Nghé, sổ, chuyện thật đi theo tài khoản: hai máy thấy như nhau, bản sửa sau thắng.</summary>
public sealed class LearnerSyncTests(VinaFlashApiFactory factory) : IClassFixture<VinaFlashApiFactory>, IAsyncLifetime
{
    private sealed record Note(string Text, int Count = 0);

    private sealed class MovingClock : VinaFlash.Application.Interfaces.IDateTimeProvider
    {
        public DateTime UtcNow { get; set; } = DateTime.UtcNow.AddMinutes(-10);
    }

    private sealed class Phone(LocalDbContext database, SqliteLearnerStore store, string path)
    {
        public SqliteLearnerStore Store => store;
        public async Task CloseAsync()
        {
            await database.DisposeAsync();
            File.Delete(path);
        }
    }

    private readonly List<Phone> _phones = [];
    private readonly MovingClock _clock = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var phone in _phones) await phone.CloseAsync();
    }

    private Phone NewPhone()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vinaflash_learner_{Guid.NewGuid():N}.db3");
        var database = new LocalDbContext(new LocalDatabaseOptions(path));
        var phone = new Phone(database, new SqliteLearnerStore(database, _clock, new XpStreakCalculator()), path);
        _phones.Add(phone);
        return phone;
    }

    [Fact]
    public async Task TwoPhones_SeeTheSame_AndTheLaterEditWins()
    {
        var account = await factory.CreateAccountAsync();
        async Task Sync(Phone phone, bool fromStart = false) => await phone.Store.SyncAsync(account.Id.ToString(), async (request, ct) =>
        {
            var answer = await account.Client.PostAsJsonAsync("/api/learner/sync", request, ct);
            answer.EnsureSuccessStatusCode();
            return await answer.Content.ReadFromJsonAsync<LearnerSyncResponse>(ct);
        }, fromStart);

        Phone a = NewPhone(), b = NewPhone();
        await a.Store.SaveAsync(LearnerKinds.CanDo, "goi-mon", new Note("đã học", 1));
        await a.Store.SaveAsync(LearnerKinds.Device, "bi-mat", new Note("chỉ ở máy này"));
        await a.Store.CountAsync(LearnerFeatures.Teach);
        await a.Store.CountAsync(LearnerFeatures.Teach, finished: true);
        await factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new VinaFlash.Domain.Entities.UserPrivacyCompliance { UserId = account.Id, AnalyticsConsentGranted = true });
            return await db.SaveChangesAsync();
        });
        await Sync(a, true);
        await Sync(b, true);
        (await b.Store.GetAsync<Note>(LearnerKinds.CanDo, "goi-mon")).Should().Be(new Note("đã học", 1));
        (await b.Store.GetAsync<Note>(LearnerKinds.Device, "bi-mat")).Should().BeNull();

        // B sửa trước, A sửa sau; ai đồng bộ trước không quan trọng
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        await b.Store.SaveAsync(LearnerKinds.CanDo, "goi-mon", new Note("từ B", 2));
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        await a.Store.SaveAsync(LearnerKinds.CanDo, "goi-mon", new Note("từ A", 3));
        await Sync(a);
        await Sync(b);
        await Sync(a);
        (await a.Store.GetAsync<Note>(LearnerKinds.CanDo, "goi-mon")).Should().Be(new Note("từ A", 3));
        (await b.Store.GetAsync<Note>(LearnerKinds.CanDo, "goi-mon")).Should().Be(new Note("từ A", 3));

        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        await b.Store.RemoveAsync(LearnerKinds.CanDo, "goi-mon");
        await Sync(b);
        await Sync(a);
        (await a.Store.ListAsync<Note>(LearnerKinds.CanDo)).Should().BeEmpty();

        await factory.WithDbAsync(async db =>
        {
            var use = await db.FeatureUses.SingleAsync(u => u.UserId == account.Id);
            (use.Feature, use.Opened, use.Finished).Should().Be((LearnerFeatures.Teach, 1, 1));
            return 0;
        });
    }

    [Fact]
    public async Task WithoutAnalyticsConsent_NothingIsCounted()
    {
        var account = await factory.CreateAccountAsync();
        (await account.Client.PostAsJsonAsync("/api/learner/sync", new LearnerSyncRequest(null, [], [new(LearnerFeatures.Teach, DateOnly.FromDateTime(DateTime.UtcNow), 2, 1)]))).EnsureSuccessStatusCode();
        (await factory.WithDbAsync(db => db.FeatureUses.CountAsync(u => u.UserId == account.Id))).Should().Be(0);
    }

    [Fact]
    public async Task OldServer_LosesNothing()
    {
        var phone = NewPhone();
        await phone.Store.SaveAsync(LearnerKinds.Event, "e1", new Note("phỏng vấn"));
        await phone.Store.CountAsync(LearnerFeatures.RealEvent);
        await phone.Store.SyncAsync("a", (_, _) => Task.FromResult<LearnerSyncResponse?>(null), true);

        LearnerSyncRequest? sent = null;
        await phone.Store.SyncAsync("a", (request, _) =>
        {
            sent = request;
            return Task.FromResult<LearnerSyncResponse?>(new LearnerSyncResponse(DateTime.UtcNow, []));
        }, false);
        sent!.Items.Should().ContainSingle(i => i.Key == "e1");
        sent.Uses.Should().ContainSingle(u => u.Opened == 1);
    }

    [Fact]
    public async Task SharedPhone_NeverSendsOnePersonsDataToAnother()
    {
        var phone = NewPhone();
        List<LearnerSyncRequest> sent = [];
        Task Sync(string who) => phone.Store.SyncAsync(who, (request, _) =>
        {
            sent.Add(request);
            return Task.FromResult<LearnerSyncResponse?>(new LearnerSyncResponse(DateTime.UtcNow, []));
        }, false);

        await phone.Store.SaveAsync(LearnerKinds.Event, "e1", new Note("chuyện của An"));
        await Sync("an");
        sent[^1].Items.Should().ContainSingle(i => i.Key == "e1", "học lúc chưa đăng nhập thì vào tài khoản đầu tiên");
        await phone.Store.SaveAsync(LearnerKinds.Event, "e2", new Note("An chưa kịp gửi"));
        await phone.Store.SaveAsync(LearnerKinds.Device, LearnerKinds.VoicePrefix + "1", new Note("giọng của An"));
        await Sync("binh");
        (await phone.Store.ListAsync<Note>(LearnerKinds.Device)).Should().NotContain(n => n.Key.StartsWith(LearnerKinds.VoicePrefix), "Bình không được nghe giọng An");
        sent[^1].Items.Should().BeEmpty();
        sent[^1].SinceUtc.Should().BeNull();
        (await phone.Store.ListAsync<Note>(LearnerKinds.Event)).Should().BeEmpty();

        await phone.Store.SaveAsync(LearnerKinds.Event, "e1", new Note("chuyện của Bình"));
        await Sync("an");
        (await phone.Store.ListAsync<Note>(LearnerKinds.Event)).Select(n => n.Value.Text).Should().Equal("chuyện của An", "An chưa kịp gửi");
        sent[^1].Items.Select(i => i.Key).Should().BeEquivalentTo("e1", "e2");
        (await phone.Store.ListAsync<Note>(LearnerKinds.Device)).Should().Contain(n => n.Key == LearnerKinds.VoicePrefix + "1");
        sent.SelectMany(r => r.Items).Should().NotContain(i => i.Json.Contains("giọng"));
        sent.SelectMany(r => r.Items).Should().NotContain(i => i.Json.Contains("Bình"));
    }

    [Fact]
    public async Task Server_RefusesUnknownKinds_AndKeepsPeopleApart()
    {
        var one = await factory.CreateAccountAsync();
        var two = await factory.CreateAccountAsync();
        var now = DateTime.UtcNow;
        var answer = await one.Client.PostAsJsonAsync("/api/learner/sync", new LearnerSyncRequest(null,
        [
            new(LearnerKinds.Rule, "past", "{\"a\":1}", now), new("device", "x", "{}", now), new(LearnerKinds.Rule, "hong", "không phải json", now),
            new(LearnerKinds.Rule, "to", "\"" + new string('a', LearnerItemDto.MaxJson) + "\"", now)
        ], [new("tính-năng-lạ", DateOnly.FromDateTime(now), 5, 5)]));
        answer.EnsureSuccessStatusCode();
        (await answer.Content.ReadFromJsonAsync<LearnerSyncResponse>())!.Items.Select(i => i.Key).Should().Equal("past");
        var other = await two.Client.PostAsJsonAsync("/api/learner/sync", new LearnerSyncRequest(null, []));
        (await other.Content.ReadFromJsonAsync<LearnerSyncResponse>())!.Items.Should().BeEmpty();

        var export = await one.Client.GetStringAsync("/api/privacy/export");
        export.Should().Contain("\"past\"");
    }

    [Theory]
    [InlineData("went", "go")]
    [InlineData("Shirts,", "shirt")]
    [InlineData("children", "child")]
    [InlineData("shopping", "shopping")]
    [InlineData("running", "run")]
    [InlineData("stopped", "stop")]
    [InlineData("deadline", "deadline")]
    [InlineData("ate", "eat")]
    [InlineData("wednesday", "Wednesday")]
    [InlineData("new", "new")]
    [InlineData("I'm", null)]
    [InlineData("zzxqy", null)]
    [InlineData("", null)]
    public async Task Dictionary_FindsTheBaseWord(string text, string? word)
    {
        string? found = (await new BundledDictionary().FindAsync(text))?.Word;
        found.Should().Be(word);
    }
}
