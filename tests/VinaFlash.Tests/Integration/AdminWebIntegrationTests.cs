using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Tests.Integration;

/// <summary>Các API nhỏ mà trang quản trị mới cần: khóa cài đặt, lọc và tải nhật ký, sắp xếp người dùng, việc cần xử lý.</summary>
public sealed class AdminWebIntegrationTests : IClassFixture<EnergyApiFactory>, IAsyncLifetime
{
    private readonly EnergyApiFactory _factory;
    private TestAccount _admin = null!;

    public AdminWebIntegrationTests(EnergyApiFactory factory) => _factory = factory;

    public async Task InitializeAsync() => _admin = await _factory.CreateAccountAsync(admin: true);
    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> SaveAsync(string key, string json, string? reason = null, DateTime? seen = null) =>
        _admin.Client.PutAsJsonAsync($"/api/admin/settings/{Uri.EscapeDataString(key)}", new UpdateAppSettingRequest(json, null, reason, seen));

    private static async Task<string?> CodeAsync(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Title;

    [Theory]
    [InlineData("system.seed.version", "99", "SETTING_NOT_EDITABLE")]
    [InlineData("events.content.tet", "1", "SETTING_NOT_EDITABLE")]
    [InlineData("feature.push", "{}", "SETTING_NOT_EDITABLE")]
    [InlineData("ai.tutor.enabled", "true", "SETTING_NOT_EDITABLE")]
    [InlineData("releaseSync", "{}", "SETTING_NOT_EDITABLE")]
    [InlineData("anything.else", "1", "SETTING_NOT_EDITABLE")]
    [InlineData("dailyXpCapPerLesson", "0", "INVALID_SETTING")]
    [InlineData("dailyXpCapPerLesson", "\"nhiều\"", "INVALID_SETTING")]
    [InlineData("heartsEnabled", "maybe", "INVALID_SETTING")]
    [InlineData("ai.tutor.daily_turn_limit", "1000", "INVALID_SETTING")]
    [InlineData("web.banner", """{"on":true,"textVi":"Xin chào","textEn":""}""", "INVALID_SETTING")]
    [InlineData("web.banner", """{"on":true,"textVi":"a","textEn":"b","link":"javascript:alert(1)"}""", "INVALID_SETTING")]
    public async Task Settings_OnlyTakeKnownKeysAndSaneValues(string key, string json, string code)
    {
        var before = await _factory.WithDbAsync(db => db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.ValueJson).FirstOrDefaultAsync());
        var response = await SaveAsync(key, json);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CodeAsync(response)).Should().Be(code);
        (await _factory.WithDbAsync(db => db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.ValueJson).FirstOrDefaultAsync())).Should().Be(before);
    }

    [Fact]
    public async Task Settings_HideMarkers_AndRecordBeforeAndAfter()
    {
        var list = (await _admin.Client.GetFromJsonAsync<List<AppSettingDto>>("/api/admin/settings"))!;
        list.Should().NotContain(s => s.Key.StartsWith("system.") || s.Key.StartsWith("feature.") || s.Key.StartsWith("events.content."));
        list.Should().Contain(s => s.Key == "dailyXpCapPerLesson");

        (await SaveAsync("dailyXpCapPerLesson", "60")).StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = (await (await SaveAsync("dailyXpCapPerLesson", "70", "Thử mức mới")).Content.ReadFromJsonAsync<AppSettingDto>())!;
        (await CodeAsync(await SaveAsync("dailyXpCapPerLesson", "80", "Ghi đè", saved.UpdatedAt.AddMinutes(-1)))).Should().Be("DATA_CHANGED");
        (await CodeAsync(await SaveAsync("dailyXpCapPerLesson", "80", "ừ"))).Should().Be("REASON_REQUIRED");

        var log = await _factory.WithDbAsync(db => db.AuditLogs.AsNoTracking().Where(l => l.EntityId == "dailyXpCapPerLesson").OrderByDescending(l => l.CreatedAt).FirstAsync());
        using var details = JsonDocument.Parse(log.MetadataJson!);
        details.RootElement.GetProperty("before").GetInt32().Should().Be(60);
        details.RootElement.GetProperty("after").GetInt32().Should().Be(70);
        details.RootElement.GetProperty("reason").GetString().Should().Be("Thử mức mới");
    }

    [Fact]
    public async Task Banner_ShowsOnTheWebsite_OnlyWhileItIsDue()
    {
        async Task<string?> ShownAsync() => (await _factory.CreateClient().GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!.Banner?.TextVi;
        string Json(bool on, DateTime? from, DateTime? to) => JsonSerializer.Serialize(new WebBanner(on, "Bảo trì tối nay", "Maintenance tonight", "https://example.com/tin", from, to), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var now = DateTime.UtcNow;
        (await SaveAsync(SettingCatalog.WebBannerKey, Json(true, null, null))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ShownAsync()).Should().Be("Bảo trì tối nay");
        await SaveAsync(SettingCatalog.WebBannerKey, Json(true, now.AddHours(1), null));
        (await ShownAsync()).Should().BeNull();
        await SaveAsync(SettingCatalog.WebBannerKey, Json(true, null, now.AddHours(-1)));
        (await ShownAsync()).Should().BeNull();
        await SaveAsync(SettingCatalog.WebBannerKey, Json(false, null, null));
        (await ShownAsync()).Should().BeNull();
    }

    [Fact]
    public async Task AuditLog_FiltersByVietnamDay_AndExportsSafely()
    {
        string action = $"TEST_{Guid.NewGuid():N}"[..20];
        await _factory.WithDbAsync(async db =>
        {
            // 23:30 ngày 9 và 00:30 ngày 10 theo giờ Việt Nam, tức là cùng ngày 9 theo giờ UTC
            foreach (var (at, id) in new[] { (new DateTime(2026, 11, 9, 16, 30, 0, DateTimeKind.Utc), "=1+1"), (new DateTime(2026, 11, 9, 17, 30, 0, DateTimeKind.Utc), "@SUM(A1)") })
            {
                db.AuditLogs.Add(new AuditLog { ActorUserId = _admin.Id, Action = action, EntityType = "Test", EntityId = id, IpAddress = "203.0.113.7", CreatedAt = at });
            }
            return await db.SaveChangesAsync();
        });

        async Task<int> CountAsync(string query) => (await _admin.Client.GetFromJsonAsync<PagedResult<AuditLogDto>>($"/api/admin/audit-logs?action={action}&{query}"))!.TotalCount;
        (await CountAsync("")).Should().Be(2);
        (await CountAsync("from=2026-11-10")).Should().Be(1);
        (await CountAsync("to=2026-11-09")).Should().Be(1);
        (await CountAsync("from=2026-11-09&to=2026-11-10")).Should().Be(2);
        (await CountAsync($"actorUserId={Guid.NewGuid()}")).Should().Be(0);

        string csv = await _admin.Client.GetStringAsync($"/api/admin/audit-logs/export?action={action}");
        csv.Should().Contain("'=1+1").And.Contain("'@SUM(A1)").And.Contain("2026-11-10 00:30:00").And.NotContain("203.0.113.7");
        csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Should().HaveCount(3);
        (await _factory.WithDbAsync(db => db.AuditLogs.AnyAsync(l => l.Action == "AUDIT_EXPORT" && l.ActorUserId == _admin.Id))).Should().BeTrue();
    }

    [Fact]
    public async Task Users_CanBeSortedByNameAndXp()
    {
        string tag = $"sort{Guid.NewGuid():N}"[..12];
        foreach (var (name, xp) in new[] { ("B", 5), ("A", 50), ("C", 20) })
        {
            var a = await _factory.CreateAccountAsync();
            await _factory.WithDbAsync(async db =>
            {
                var user = await db.Users.SingleAsync(u => u.Id == a.Id);
                user.DisplayName = $"{tag} {name}";
                var stats = await db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == a.Id);
                if (stats is null) db.UserProfileStats.Add(stats = new UserProfileStats { UserId = a.Id });
                stats.TotalXp = xp;
                return await db.SaveChangesAsync();
            });
        }
        async Task<string> OrderAsync(string sort) => string.Concat((await _admin.Client.GetFromJsonAsync<JsonElement>($"/api/admin/users?search={tag}&sort={sort}"))
            .GetProperty("items").EnumerateArray().Select(u => u.GetProperty("displayName").GetString()![^1]));
        (await OrderAsync("name")).Should().Be("ABC");
        (await OrderAsync("-name")).Should().Be("CBA");
        (await OrderAsync("xp")).Should().Be("BCA");
        (await OrderAsync("-xp")).Should().Be("ACB");
        (await OrderAsync("nonsense")).Should().HaveLength(3);
    }

    [Fact]
    public async Task Todo_CountsWhatWaits()
    {
        var todo = (await _admin.Client.GetFromJsonAsync<AdminTodoController.Todo>("/api/admin/todo"))!;
        todo.FeaturesOff.Should().BeEmpty("mới cài đặt xong thì không có gì phải nhắc");
        (await _admin.Client.PutAsJsonAsync($"/api/admin/features/{FeatureCodes.Gifts}", new { on = false, reason = "Thử công tắc" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _admin.Client.GetFromJsonAsync<AdminTodoController.Todo>("/api/admin/todo"))!.FeaturesOff.Should().Equal(FeatureCodes.Gifts);
        await _admin.Client.PutAsJsonAsync($"/api/admin/features/{FeatureCodes.Gifts}", new { on = true, reason = "Thử công tắc" });
    }

    [Fact]
    public async Task RunningLeagueWeek_CannotBeSettled()
    {
        var now = DateTime.UtcNow;
        await _factory.WithDbAsync(async db =>
        {
            db.LeagueSeasons.Add(new LeagueSeason { WeekKey = "2099-W01", StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddDays(6) });
            return await db.SaveChangesAsync();
        });
        (await CodeAsync(await _admin.Client.PostAsync("/api/admin/league/settle/2099-W01", null))).Should().Be("SEASON_RUNNING");
        (await CodeAsync(await _admin.Client.PostAsync("/api/admin/league/settle/1999-W01", null))).Should().Be("SEASON_NOT_FOUND");
        var rows = (await _admin.Client.GetFromJsonAsync<List<AdminLeagueController.SeasonRow>>("/api/admin/league/seasons"))!;
        rows.Should().Contain(r => r.WeekKey == "2099-W01" && !r.HasEnded && !r.IsFinalized);
    }
}
