using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class Admin2IntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public Admin2IntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync(bool isAdmin)
    {
        var client = _factory.CreateClient();
        string email = $"admin2_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", isAdmin ? "Quản Trị Viên" : "Học Viên Test"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();

        if (isAdmin)
        {
            using var scope = _factory.Services.CreateScope();
            var um = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await um.FindByIdAsync(auth!.User.Id.ToString());
            await um.AddToRoleAsync(user!, AppRoles.Admin);

            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123"));
            login.StatusCode.Should().Be(HttpStatusCode.OK);
            auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task ContentWorkflow_ShouldEnforceSeparationOfDuties_AuthorCannotApproveOwnLesson()
    {
        var (adminAuthor, _) = await CreateUserAsync(isAdmin: true);
        var (adminReviewer, _) = await CreateUserAsync(isAdmin: true);

        Guid lessonId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var unit = await db.Units.FirstAsync();
            var draftLesson = new Lesson
            {
                UnitId = unit.Id,
                Title = "Bài nháp kiểm thử workflow",
                Status = ContentStatus.Draft,
                SortOrder = 99
            };
            draftLesson.Exercises.Add(new Exercise { Type = ExerciseType.MultipleChoice, SortOrder = 1, Prompt = "Chọn từ đúng", PayloadJson = """{"options":["a","b"],"correctIndex":0}""" });
            db.Lessons.Add(draftLesson);
            await db.SaveChangesAsync();
            lessonId = draftLesson.Id;
        }

        // Admin 1 gửi duyệt -> InReview
        var submitRes = await adminAuthor.PostAsync($"/api/admin/workflow/lessons/{lessonId}/submit-review", null);
        submitRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Admin 1 tự duyệt bài của mình -> BỊ CHẶN 403 SEPARATION_OF_DUTIES
        var selfApproveRes = await adminAuthor.PostAsync($"/api/admin/workflow/lessons/{lessonId}/approve-publish", null);
        selfApproveRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin 2 (người duyệt khác người soạn) duyệt -> 200 OK Published + AuditLog
        var peerApproveRes = await adminReviewer.PostAsync($"/api/admin/workflow/lessons/{lessonId}/approve-publish", null);
        peerApproveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lesson = await db.Lessons.AsNoTracking().FirstAsync(l => l.Id == lessonId);
            lesson.Status.Should().Be(ContentStatus.Published);
            lesson.ReviewedByUserId.Should().NotBeNull();
            lesson.ReviewedByUserId!.Value.Should().NotBe(lesson.AuthorUserId!.Value);
        }
    }

    /// <summary>Trước đây sửa giá thành số âm thì máy chủ tự lưu 0, tức là cho không món đồ.</summary>
    [Fact]
    public async Task BadAdminInput_IsRefused_AndChangesNothing()
    {
        var (admin, _) = await CreateUserAsync(isAdmin: true);
        string code = $"item_{Guid.NewGuid():N}";
        object Item(string name = "Món thử", int price = 25, int currency = 0, int? maxPerUser = 1) =>
            new { code, name, description = "", category = 4, currency, price, maxPerUser, isActive = true, sortOrder = 1 };

        var created = await admin.PostAsJsonAsync("/api/admin/economy/shop-items", Item());
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        string id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        foreach (object bad in new[] { Item(price: -5), Item(name: " "), Item(name: new string('x', 5000)), Item(currency: 9), Item(maxPerUser: -1) })
        {
            (await admin.PutAsJsonAsync($"/api/admin/economy/shop-items/{id}", bad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ShopItems.AsNoTracking().SingleAsync(i => i.Code == code);
            (saved.Name, saved.Price).Should().Be(("Món thử", 25));
        }

        var nobody = await admin.PostAsJsonAsync("/api/admin/economy/adjust", new { userId = Guid.NewGuid(), currency = 1, deltaAmount = 5, reason = "không có ai" });
        nobody.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var tooLong = await admin.PostAsJsonAsync("/api/admin/campaigns", new { title = "Thử", body = new string('x', 5000), audienceSegment = "All" });
        tooLong.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        object Event(string name = "Sự kiện thử", string zone = "Asia/Ho_Chi_Minh") => new
        {
            code = $"event_{Guid.NewGuid():N}", name, description = "", timeZoneId = zone, priority = 1, status = 0,
            startsAtUtc = DateTime.UtcNow, endsAtUtc = DateTime.UtcNow.AddDays(1), currencyCode = "star", currencyName = "Sao", currencyEmoji = "",
            bannerTitle = "Biển", bannerSubtitle = "", accentHexLight = "#1D4ED8", accentHexDark = "#60A5FA",
            surfaceTintHexLight = "#EFF6FF", surfaceTintHexDark = "#1F2937", mascotHatKey = "none", soundThemeKey = "none"
        };
        (await admin.PostAsJsonAsync("/api/admin/events", Event())).StatusCode.Should().Be(HttpStatusCode.Created);
        foreach (object bad in new[] { Event(name: " "), Event(name: new string('x', 5000)), Event(zone: "Mars/One") })
        {
            (await admin.PostAsJsonAsync("/api/admin/events", bad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task EconomyAdjust_SupportRestoreStreak_Campaign_AndFunnel_ShouldRecordAuditLogs()
    {
        var (adminClient, _) = await CreateUserAsync(isAdmin: true);
        var (_, targetUserId) = await CreateUserAsync(isAdmin: false);

        // 1. Điều chỉnh kinh tế không lý do -> 400
        var badAdj = await adminClient.PostAsJsonAsync("/api/admin/economy/adjust", new
        {
            userId = targetUserId,
            currency = CurrencyType.Coin,
            deltaAmount = 150,
            reason = ""
        });
        badAdj.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Điều chỉnh kinh tế hợp lệ -> 200 + ghi sổ cái & AuditLog
        var okAdj = await adminClient.PostAsJsonAsync("/api/admin/economy/adjust", new
        {
            userId = targetUserId,
            currency = CurrencyType.Coin,
            deltaAmount = 150,
            reason = "Bồi hoàn lỗi đồng bộ sự kiện"
        });
        okAdj.StatusCode.Should().Be(HttpStatusCode.OK);

        var dashRes = await adminClient.GetAsync("/api/admin/economy/dashboard");
        dashRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Khôi phục streak có lý do -> 200 + AuditLog
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.UserProfileStats.AnyAsync(s => s.UserId == targetUserId))
            {
                db.UserProfileStats.Add(new UserProfileStats { UserId = targetUserId, CurrentStreak = 0, LongestStreak = 3 });
                await db.SaveChangesAsync();
            }
        }

        var restoreRes = await adminClient.PostAsJsonAsync($"/api/admin/support/users/{targetUserId}/restore-streak", new
        {
            restoredStreak = 12,
            reason = "Hỗ trợ khôi phục streak do sự cố bảo trì"
        });
        restoreRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Tạo & gửi chiến dịch thông báo
        var createCamp = await adminClient.PostAsJsonAsync("/api/admin/campaigns", new
        {
            title = "Cuối tuần vui học tiếng Anh",
            body = "Hoàn thành 1 bài hôm nay để nhận thêm xu thưởng nhé!",
            audienceSegment = "All",
            scheduledAtUtc = (DateTime?)null
        });
        createCamp.StatusCode.Should().Be(HttpStatusCode.Created);
        var campJson = await createCamp.Content.ReadFromJsonAsync<JsonElement>();
        var campId = campJson.GetProperty("id").GetGuid();

        var sendCamp = await adminClient.PostAsync($"/api/admin/campaigns/{campId}/send", null);
        sendCamp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Phân tích phễu & chi phí AI/Speech
        var funnelRes = await adminClient.GetAsync("/api/admin/analytics/funnel-and-costs");
        funnelRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var actions = await db.AuditLogs.AsNoTracking()
                .Select(a => a.Action)
                .ToListAsync();
            actions.Should().Contain("ECONOMY_MANUAL_ADJUST");
            actions.Should().Contain("SUPPORT_STREAK_RESTORE");
            actions.Should().Contain("CAMPAIGN_SEND");
        }
    }
}
