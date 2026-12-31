using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Tests.Integration;

/// <summary>Báo một câu do AI viết: từ app tới hàng chờ của quản trị viên.</summary>
public sealed class AiReportIntegrationTests(VinaFlashApiFactory factory) : IClassFixture<VinaFlashApiFactory>
{
    private const string Url = "/api/ai-tutor/reports", AdminUrl = "/api/admin/moderation/ai-reports";

    private Task<AiTutorMessage[]> TalkAsync(Guid user, string scenario) => factory.WithDbAsync(async db =>
    {
        var session = new AiTutorSession { UserId = user, ScenarioCode = scenario, ScenarioTitle = "Trò chuyện", PersonaName = "Bông", CefrLevel = "A1" };
        db.AiTutorSessions.Add(session);
        var start = DateTime.UtcNow.AddMinutes(-5);
        AiTutorMessage[] said =
        [
            new() { SessionId = session.Id, Role = AiTutorRole.User, Content = "Do you like cats?", CreatedAt = start },
            new() { SessionId = session.Id, Role = AiTutorRole.Assistant, Content = "Something rude.", CreatedAt = start.AddSeconds(2) },
            new() { SessionId = session.Id, Role = AiTutorRole.User, Content = "Câu hỏi sau", CreatedAt = start.AddSeconds(9) }
        ];
        db.AiTutorMessages.AddRange(said);
        await db.SaveChangesAsync();
        return said;
    });

    private static async Task<string?> CodeAsync(HttpResponseMessage res) => (await res.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;

    [Theory]
    [InlineData(BongPersona.Code, AiReportSource.Bong)]
    [InlineData("cafe_ordering", AiReportSource.Roleplay)]
    public async Task ATalkReport_KeepsWhatTheServerKnows_AndReachesTheAdmin(string scenario, AiReportSource source)
    {
        var me = await factory.CreateAccountAsync();
        var said = await TalkAsync(me.Id, scenario);

        // Chữ app gửi kèm không được tin: nội dung lấy từ database
        var ask = new CreateAiReportRequest(AiReportReason.Offensive, said[1].Id, Text: "Chữ bịa");
        var first = await me.Client.PostAsJsonAsync(Url, ask);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var receipt = await first.Content.ReadFromJsonAsync<AiReportReceiptDto>();
        (await (await me.Client.PostAsJsonAsync(Url, ask)).Content.ReadFromJsonAsync<AiReportReceiptDto>())!.Id.Should().Be(receipt!.Id, "bấm hai lần vẫn là một báo cáo");

        var kept = await factory.WithDbAsync(db => db.AiReports.AsNoTracking().SingleAsync(r => r.UserId == me.Id));
        kept.Should().BeEquivalentTo(new { Id = receipt.Id, Source = source, SubjectId = said[1].Id, AiText = "Something rude.", AskedText = "Do you like cats?", Reason = AiReportReason.Offensive, Status = ReportStatus.Open });

        var admin = await factory.CreateAccountAsync(admin: true);
        var before = await admin.Client.GetFromJsonAsync<JsonElement>("/api/admin/todo");
        var row = (await admin.Client.GetFromJsonAsync<JsonElement[]>(AdminUrl))!.Single(r => r.GetProperty("id").GetGuid() == receipt.Id);
        row.GetProperty("source").GetString().Should().Be(source.ToString());
        row.GetProperty("aiText").GetString().Should().Be("Something rude.");

        (await CodeAsync(await admin.Client.PostAsJsonAsync($"{AdminUrl}/{receipt.Id}/resolve", new { actionNote = " " }))).Should().Be("NOTE_REQUIRED");
        (await admin.Client.PostAsJsonAsync($"{AdminUrl}/{receipt.Id}/resolve", new { actionNote = "Đã xem" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var after = await admin.Client.GetFromJsonAsync<JsonElement>("/api/admin/todo");
        after.GetProperty("openReports").GetInt32().Should().Be(before.GetProperty("openReports").GetInt32() - 1);
        (await factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Action == "MODERATION_AI_REPORT_RESOLVE" && a.EntityId == receipt.Id.ToString()))).Should().Be(1);
    }

    [Fact]
    public async Task OnlyOwnAiMessages_CanBeReported()
    {
        var (me, other) = (await factory.CreateAccountAsync(), await factory.CreateAccountAsync());
        var said = await TalkAsync(other.Id, BongPersona.Code);
        foreach (var id in new[] { said[1].Id, Guid.NewGuid() })
        {
            var res = await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong, id));
            res.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await CodeAsync(res)).Should().Be("REPORT_SUBJECT_NOT_FOUND", "app dựa vào mã này để không nhầm với máy chủ cũ");
        }

        (await other.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong, said[0].Id))).StatusCode.Should().Be(HttpStatusCode.NotFound, "câu của chính mình không phải câu AI");
        (await CodeAsync(await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong)))).Should().Be("REPORT_INVALID");
        (await CodeAsync(await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest((AiReportReason)99, said[1].Id)))).Should().Be("REPORT_INVALID");
        (await factory.CreateClient().PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong, said[1].Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ASharedExplanation_CanBeRemoved_AndTooManyReportsAreRefused()
    {
        var me = await factory.CreateAccountAsync();
        var exercise = await factory.WithDbAsync(async db =>
        {
            var id = await db.Exercises.Select(e => e.Id).FirstAsync();
            db.AiExplanations.Add(new AiExplanation { ExerciseId = id, ContentKey = Guid.NewGuid().ToString("N"), TextVi = "Giải thích sai bét.", ProviderName = "test" });
            await db.SaveChangesAsync();
            return id;
        });
        var receipt = await (await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong, ExerciseId: exercise, Text: "Giải thích sai bét.", Asked: "a cat")))
            .Content.ReadFromJsonAsync<AiReportReceiptDto>();

        var admin = await factory.CreateAccountAsync(admin: true);
        (await admin.Client.PostAsJsonAsync($"{AdminUrl}/{receipt!.Id}/resolve", new { actionNote = "Sai thật", removeText = true })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await factory.WithDbAsync(db => db.AiExplanations.IgnoreQueryFilters().AnyAsync(e => e.TextVi == "Giải thích sai bét."))).Should().BeFalse("lời giải sai không được phát lại cho người khác");

        await factory.WithDbAsync(async db =>
        {
            for (int i = 0; i < AiReportService.MostPerDay; i++) db.AiReports.Add(new AiReport { UserId = me.Id, SubjectId = Guid.NewGuid(), AiText = $"{i}", CreatedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        (await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Wrong, ExerciseId: exercise, Text: "Câu khác"))).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task DeletingTheAccount_DeletesItsReports()
    {
        var me = await factory.CreateAccountAsync();
        var said = await TalkAsync(me.Id, BongPersona.Code);
        (await me.Client.PostAsJsonAsync(Url, new CreateAiReportRequest(AiReportReason.Other, said[1].Id))).EnsureSuccessStatusCode();
        (await me.Client.PostAsJsonAsync("/api/privacy/delete-request", new RequestAccountDeletionRequest("test", "XOA TAI KHOAN"))).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserPrivacyCompliances.Where(c => c.UserId == me.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.ScheduledAnonymizationAtUtc, DateTime.UtcNow.AddMinutes(-5)));
            await scope.ServiceProvider.GetRequiredService<IComplianceService>().ProcessDueAccountAnonymizationsAsync();
        }

        (await factory.WithDbAsync(db => db.AiReports.AnyAsync(r => r.UserId == me.Id))).Should().BeFalse();
    }
}
