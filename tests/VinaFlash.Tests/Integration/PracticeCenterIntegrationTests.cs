using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Practice;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class PracticeCenterIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public PracticeCenterIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"prac_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Luyện Tập"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task PracticeOverviewAndGrammarSession_ShouldReuseTaggedExercisesAndReturnGrammarTip()
    {
        var client = await CreateAuthenticatedClientAsync();

        var overview = await client.GetFromJsonAsync<PracticeOverviewDto>("/api/practice/overview");
        overview.Should().NotBeNull();
        overview!.AvailableTopics.Should().NotBeEmpty();
        overview.SkillStrengths.Should().HaveCount(6);

        var sessionRes = await client.PostAsJsonAsync("/api/practice/session",
            new PracticeSessionRequest(PracticeMode.BySkillAndTopic, Skill: SkillType.Grammar, DurationMinutes: 5));
        sessionRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var session = await sessionRes.Content.ReadFromJsonAsync<PracticeSessionDto>();
        session.Should().NotBeNull();
        session!.Exercises.Should().HaveCount(5);
        session.Exercises.Should().OnlyContain(e => e.Skill == SkillType.Grammar);
        session.IntroGrammarTip.Should().NotBeNull();
        session.IntroGrammarTip!.ExampleEn.Should().NotBeNullOrWhiteSpace();
        session.IntroGrammarTip.ExampleVi.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task MistakeNotebookLifecycle_WrongThenThreeConsecutiveCorrect_ShouldResolveAndAwardCappedRewards()
    {
        var client = await CreateAuthenticatedClientAsync();

        // 1. Tạo phiên thông minh 5 phút
        var sessionRes = await client.PostAsJsonAsync("/api/practice/session",
            new PracticeSessionRequest(PracticeMode.SmartDaily, DurationMinutes: 5));
        var session = await sessionRes.Content.ReadFromJsonAsync<PracticeSessionDto>();
        session!.Exercises.Should().HaveCount(5);

        var targetEx = session.Exercises[0];

        // 2. Nộp phiên 1: làm sai câu đầu, đúng 4 câu còn lại -> câu đầu vào Sổ lỗi sai
        var submit1Res = await client.PostAsJsonAsync("/api/practice/submit", new SubmitPracticeResultRequest(
            SessionId: session.SessionId,
            Mode: PracticeMode.SmartDaily,
            Skill: null,
            Topic: null,
            DurationMinutes: 5,
            Answers: session.Exercises.Select((e, idx) =>
                new PracticeAnswerItemDto(e.ExerciseId, e.Skill, e.Topic, IsCorrect: idx != 0)).ToList()));

        submit1Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var submit1 = await submit1Res.Content.ReadFromJsonAsync<SubmitPracticeResultDto>();
        submit1!.RemainingMistakesCount.Should().Be(1);
        submit1.XpAwarded.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(8);
        submit1.CoinsAwarded.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(4);

        // Kiểm tra idempotency: gửi lại đúng SessionId -> không cộng thêm
        var dupRes = await client.PostAsJsonAsync("/api/practice/submit", new SubmitPracticeResultRequest(
            SessionId: session.SessionId,
            Mode: PracticeMode.SmartDaily,
            Skill: null,
            Topic: null,
            DurationMinutes: 5,
            Answers: [new PracticeAnswerItemDto(targetEx.ExerciseId, targetEx.Skill, targetEx.Topic, false)]));
        var dup = await dupRes.Content.ReadFromJsonAsync<SubmitPracticeResultDto>();
        dup!.IsDuplicate.Should().BeTrue();

        // Kiểm tra Sổ lỗi sai có đúng câu vừa sai
        var mistakes = await client.GetFromJsonAsync<List<MistakeItemDto>>("/api/practice/mistakes");
        mistakes.Should().HaveCount(1);
        mistakes![0].ExerciseId.Should().Be(targetEx.ExerciseId);
        mistakes[0].ConsecutiveCorrectCount.Should().Be(0);

        // 3. Luyện đúng liên tiếp 3 lần câu lỗi sai -> tự động đánh dấu đã khắc phục
        SubmitPracticeResultDto? finalSubmit = null;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            var res = await client.PostAsJsonAsync("/api/practice/submit", new SubmitPracticeResultRequest(
                SessionId: Guid.NewGuid(),
                Mode: PracticeMode.MistakeNotebook,
                Skill: targetEx.Skill,
                Topic: targetEx.Topic,
                DurationMinutes: 5,
                Answers: [new PracticeAnswerItemDto(targetEx.ExerciseId, targetEx.Skill, targetEx.Topic, IsCorrect: true)]));
            res.StatusCode.Should().Be(HttpStatusCode.OK);
            finalSubmit = await res.Content.ReadFromJsonAsync<SubmitPracticeResultDto>();
        }

        finalSubmit!.NewlyResolvedMistakesCount.Should().Be(1);
        finalSubmit.RemainingMistakesCount.Should().Be(0);

        var mistakesAfter = await client.GetFromJsonAsync<List<MistakeItemDto>>("/api/practice/mistakes");
        mistakesAfter.Should().BeEmpty();

        // Xác nhận Xu thưởng luyện tập đã ghi vào ví chính thức
        var wallet = await client.GetFromJsonAsync<WalletDto>("/api/wallet");
        wallet!.Coins.Should().BeGreaterThan(0);
    }
}
