using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class AiTutorIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public AiTutorIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync(bool isAdmin = false, bool consent = true)
    {
        var client = _factory.CreateClient();
        string email = $"aitutor_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", isAdmin ? "Admin AI" : "Học Viên AI"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();

        if (isAdmin)
        {
            using var scope = _factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByIdAsync(auth!.User.Id.ToString());
            await userManager.AddToRoleAsync(user!, AppRoles.Admin);

            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123"));
            login.StatusCode.Should().Be(HttpStatusCode.OK);
            auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        if (consent)
        {
            var agreed = await client.PutAsJsonAsync("/api/privacy/consents", new UpdateConsentsRequest(1995, false, false, true, false, PrivacyAndModerationPolicy.AiConsentVersion));
            agreed.IsSuccessStatusCode.Should().BeTrue();
        }

        return (client, auth.User.Id);
    }

    private async Task UpsertSettingAsync(string key, string valueJson)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
        if (existing is null)
        {
            db.AppSettings.Add(new AppSetting { Key = key, ValueJson = valueJson, Description = "Test setting" });
        }
        else
        {
            existing.ValueJson = valueJson;
            existing.MarkUpdated();
        }
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task AiTutor_FullFlow_DefaultOff_Moderation_Idempotency_DailyQuota_AndAdminKillSwitch()
    {
        var (userClient, _) = await CreateUserAsync(isAdmin: false);
        var (adminClient, _) = await CreateUserAsync(isAdmin: true);

        // 1. Mặc định feature flag TẮT -> không cho tạo phiên (503)
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "false");
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "false");

        var statusOff = await userClient.GetFromJsonAsync<AiTutorQuotaDto>("/api/ai-tutor/status");
        statusOff!.IsFeatureEnabled.Should().BeFalse();

        var startBlocked = await userClient.PostAsJsonAsync("/api/ai-tutor/sessions",
            new StartAiTutorSessionRequest("cafe_ordering", "A1"));
        startBlocked.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        // 2. Bật feature flag + đặt hạn mức 2 lượt/ngày
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "true");
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.DailyTurnLimitKey, "2");

        var startRes = await userClient.PostAsJsonAsync("/api/ai-tutor/sessions",
            new StartAiTutorSessionRequest("cafe_ordering", "A1"));
        startRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var session = await startRes.Content.ReadFromJsonAsync<AiTutorSessionDto>();
        session!.PersonaName.Should().Be("Minh");
        session.Messages.Should().HaveCount(1);

        // 3. Gửi nội dung chứa PII (email) -> bị chặn 400 và KHÔNG trừ lượt
        var piiRes = await userClient.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages",
            new SendAiTutorMessageRequest("My email is secret@gmail.com", false, "idem-pii"));
        piiRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 4. Lượt 1 có lỗi ngữ pháp ("I want buy a coffee") -> nhận sửa lỗi nhẹ nhàng + bài tập tự sinh
        var turn1Res = await userClient.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages",
            new SendAiTutorMessageRequest("I want buy a coffee please", false, "idem-turn-1"));
        turn1Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var turn1 = await turn1Res.Content.ReadFromJsonAsync<AiTutorTurnResponse>();
        turn1!.Correction.Should().NotBeNull();
        turn1.GeneratedPracticeDrill.Should().NotBeNull();
        turn1.Quota.TurnsUsedToday.Should().Be(1);
        turn1.Session.Messages.Should().HaveCount(3, "câu chào, câu của tôi, câu trả lời; không tin nào lặp");
        turn1.Session.Messages.Select(m => m.Id).Should().OnlyHaveUniqueItems();

        // 5. Gửi lại cùng ClientIdempotencyKey -> idempotent, KHÔNG trừ lượt lần 2
        var turn1DupRes = await userClient.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages",
            new SendAiTutorMessageRequest("I want buy a coffee please", false, "idem-turn-1"));
        turn1DupRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var turn1Dup = await turn1DupRes.Content.ReadFromJsonAsync<AiTutorTurnResponse>();
        turn1Dup!.Quota.TurnsUsedToday.Should().Be(1);

        // 6. Lượt 2 -> dùng hết hạn mức 2/2
        var turn2Res = await userClient.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages",
            new SendAiTutorMessageRequest("Iced medium, please.", true, "idem-turn-2"));
        turn2Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var turn2 = await turn2Res.Content.ReadFromJsonAsync<AiTutorTurnResponse>();
        turn2!.Quota.TurnsRemainingToday.Should().Be(0);

        // 7. Lượt 3 -> bị chặn 429 TooManyRequests
        var turn3Res = await userClient.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages",
            new SendAiTutorMessageRequest("Thank you!", false, "idem-turn-3"));
        turn3Res.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // 8. Tự tạo bài luyện từ lỗi sai của phiên
        var drillRes = await userClient.PostAsync($"/api/ai-tutor/sessions/{session.Id}/practice-drill", null);
        drillRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var drill = await drillRes.Content.ReadFromJsonAsync<AiTutorPracticeDrillDto>();
        drill!.Options.Should().Contain(drill.CorrectAnswer);

        // 9. Admin xem thống kê chi phí & bật công tắc tắt khẩn cấp -> ghi AuditLog và chặn ngay
        var costSummary = await adminClient.GetFromJsonAsync<AiTutorAdminCostSummaryDto>("/api/admin/ai-tutor/cost-summary");
        costSummary!.TotalTurnsToday.Should().BeGreaterThanOrEqualTo(2);

        var killRes = await adminClient.PostAsJsonAsync("/api/admin/ai-tutor/emergency-kill-switch",
            new { emergencyDisabled = true, reason = "Kiểm tra dập cầu dao khẩn cấp" });
        killRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var startAfterKill = await userClient.PostAsJsonAsync("/api/ai-tutor/sessions",
            new StartAiTutorSessionRequest("asking_directions", "A2"));
        startAfterKill.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Action == "AI_TUTOR_EMERGENCY_TOGGLE");
        audit.Should().NotBeNull();

        // Dọn cờ về mặc định TẮT
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "false");
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "false");
    }

    /// <summary>Bán Max rồi thì người chưa mua chỉ được thử một cuộc mỗi tuần; chưa bán thì AI mở cho mọi người.</summary>
    [Fact]
    public async Task AiRights_FollowTheMaxPlan_AndExplanationsAreShared()
    {
        var (free, _) = await CreateUserAsync();
        var (max, maxId) = await CreateUserAsync();
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "true");
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "false");
        await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.DailyTurnLimitKey, "15");
        Guid exercise;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            exercise = await db.Exercises.Where(e => e.Lesson!.Status == VinaFlash.Domain.Enums.ContentStatus.Published).Select(e => e.Id).FirstAsync();
            db.PlanPeriods.Add(new PlanPeriod
            {
                UserId = maxId, Tier = VinaFlash.Domain.Enums.PlanTier.Max, Source = VinaFlash.Domain.Enums.PlanSource.AdminGrant,
                IdempotencyKey = $"test:{maxId:N}", StartsAtUtc = DateTime.UtcNow.AddDays(-1), EndsAtUtc = DateTime.UtcNow.AddDays(30)
            });
            await db.SaveChangesAsync();
        }

        try
        {
            var ask = new AiExplainRequest(exercise, "a wrong answer");
            (await free.PostAsJsonAsync("/api/ai-tutor/explain", ask)).StatusCode.Should().Be(HttpStatusCode.OK, "chưa bán Max thì ai cũng hỏi được");

            var (silent, _) = await CreateUserAsync(consent: false);
            (await silent.PostAsJsonAsync("/api/ai-tutor/explain", ask)).StatusCode.Should().Be(HttpStatusCode.Forbidden, "chưa đồng ý thì không gửi gì cho AI");

            await UpsertSettingAsync("planRules", """{"sellMax":true,"freeAiSessionsPerWeek":1}""");
            (await free.PostAsJsonAsync("/api/ai-tutor/explain", ask)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            var again = await (await max.PostAsJsonAsync("/api/ai-tutor/explain", ask)).Content.ReadFromJsonAsync<AiExplanationDto>();
            again!.Quota.TurnsUsedToday.Should().Be(0, "lời giải đã có sẵn thì không trừ lượt");
            again.Quota.DailyTurnLimit.Should().Be(20);
            var more = await (await max.PostAsJsonAsync("/api/ai-tutor/explain", ask with { Question = "Cho mình thêm ví dụ" })).Content.ReadFromJsonAsync<AiExplanationDto>();
            more!.Quota.TurnsUsedToday.Should().Be(1);

            var start = new StartAiTutorSessionRequest("free_talk", null, "com");
            var trial = await (await free.PostAsJsonAsync("/api/ai-tutor/sessions", start)).Content.ReadFromJsonAsync<AiTutorSessionDto>();
            trial!.PersonaName.Should().Be("Cốm");
            trial.Messages[0].Content.Should().Contain("I'm Cốm");
            for (int i = 0; i < 2; i++)
            {
                (await free.PostAsJsonAsync($"/api/ai-tutor/sessions/{trial.Id}/messages", new SendAiTutorMessageRequest("I am fine, thanks"))).StatusCode
                    .Should().Be(HttpStatusCode.OK, "cuộc thử đã mở thì được nói tiếp");
            }

            (await free.PostAsJsonAsync("/api/ai-tutor/sessions", start)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await max.PostAsJsonAsync("/api/ai-tutor/sessions", start)).StatusCode.Should().Be(HttpStatusCode.Created);
        }
        finally
        {
            await UpsertSettingAsync("planRules", "{}");
            await UpsertSettingAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "false");
        }
    }
}

