using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Personalization;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class PersonalizationIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public PersonalizationIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync()
    {
        var client = _factory.CreateClient();
        string email = $"pers_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Học Viên Cá Nhân"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task PersonalizationFlow_ShouldUpdateGoal_ScoreAdaptivePlacement_AndDetectDecayingLessons()
    {
        var (client, userId) = await CreateUserAsync();

        // 1. Đổi mục tiêu học sang IELTS (target B2, 30 phút/ngày)
        var goalRes = await client.PutAsJsonAsync("/api/personalization/goal",
            new UpdateLearningGoalRequest(LearningGoalType.Ielts, CefrLevel.B2, 30));
        goalRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var goal = await goalRes.Content.ReadFromJsonAsync<UserLearningGoalDto>();
        goal!.GoalType.Should().Be(LearningGoalType.Ielts);
        goal.FocusTopics.Should().Contain(t => t.Contains("học thuật"));

        // 2. Lấy ngân hàng Placement 2.0 thích ứng (12 câu A1-B2)
        var bank = await client.GetFromJsonAsync<List<AdaptivePlacementQuestionDto>>("/api/personalization/placement-bank");
        bank.Should().HaveCount(12);

        // 3. Nộp bài Placement 2.0 với kết quả tốt ở B1/B2 -> lưu ProficiencySnapshot + ước lượng B2
        var submitRes = await client.PostAsJsonAsync("/api/personalization/placement-submit",
            new SubmitAdaptivePlacementRequest(
            [
                new("pt_a2_1", CefrLevel.A2, SkillType.Reading, true),
                new("pt_b1_1", CefrLevel.B1, SkillType.Reading, true),
                new("pt_b2_1", CefrLevel.B2, SkillType.Reading, true),
                new("pt_b2_2", CefrLevel.B2, SkillType.Vocabulary, true),
                new("pt_b2_3", CefrLevel.B2, SkillType.Writing, true)
            ],
            LearningGoalType.Ielts));
        submitRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var placement = await submitRes.Content.ReadFromJsonAsync<AdaptivePlacementResultDto>();
        placement!.Proficiency.EstimatedCefr.Should().Be(CefrLevel.B2);
        placement.Proficiency.DisclaimerVi.Should().Contain("không phải chứng chỉ");

        // 4. Seed 1 bài học đã hoàn thành cách đây 10 ngày -> Dashboard phải nhắc "Ôn lại bài cũ"
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lessonId = await db.Lessons.AsNoTracking().Select(l => l.Id).FirstAsync();
            db.LessonAttempts.Add(new LessonAttempt
            {
                UserId = userId,
                LessonId = lessonId,
                TotalQuestions = 5,
                CorrectCount = 5,
                WrongCount = 0,
                DurationSeconds = 40,
                XpAwarded = 20,
                IsPassed = true,
                CompletedAt = DateTime.UtcNow.AddDays(-10)
            });
            await db.SaveChangesAsync();
        }

        var dashboard = await client.GetFromJsonAsync<PersonalizedDashboardDto>("/api/personalization/dashboard");
        dashboard.Should().NotBeNull();
        dashboard!.History.Should().ContainSingle(h => h.Source == "PlacementTest2");
        dashboard.CurrentRadar.EstimatedCefr.Should().Be(CefrLevel.B2);
        dashboard.DecayReminders.Should().NotBeEmpty();
    }
}
