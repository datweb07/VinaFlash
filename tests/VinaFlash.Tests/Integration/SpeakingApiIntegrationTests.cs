using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class SpeakingApiIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public SpeakingApiIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"speak_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Speaking"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task SpeakingSettings_ShouldDisableCloudAndAudioRetentionByDefault()
    {
        var client = await CreateAuthenticatedClientAsync();

        var settings = await client.GetFromJsonAsync<SpeakingFeatureSettings>("/api/speaking/settings");
        settings.Should().NotBeNull();
        settings!.CloudPronunciationEnabled.Should().BeFalse();
        settings.AudioRetentionDays.Should().Be(0);
    }

    [Fact]
    public async Task AssessSpeaking_LocalMode_ShouldReturnWordLevelScores()
    {
        var client = await CreateAuthenticatedClientAsync();

        var res = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
            TargetSentence: "Nice to meet you",
            RecognizedTranscript: "Nice meet you",
            UseCloudProvider: false));

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await res.Content.ReadFromJsonAsync<PronunciationAssessmentResult>();
        dto.Should().NotBeNull();
        dto!.OverallScorePercent.Should().Be(75.0);
        dto.IsPassed.Should().BeTrue();
        dto.Words.Should().HaveCount(4);
        dto.Words[1].Status.Should().Be(WordMatchStatus.Missing);
    }

    [Fact]
    public async Task AssessSpeaking_CloudMode_ShouldRespectFeatureFlagConsentAndDailyQuota()
    {
        var client = await CreateAuthenticatedClientAsync();

        // 1. Khi feature flag đang TẮT (mặc định) -> 503 Service Unavailable
        var disabledRes = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
            TargetSentence: "Good morning",
            RecognizedTranscript: "Good morning",
            UseCloudProvider: true,
            HasAudioConsent: true));
        disabledRes.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        // 2. Bật feature flag với hạn mức 2 lượt/user/ngày
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == SpeakingFeatureSettings.AppSettingKey);
            const string enabledJson = """{"cloudPronunciationEnabled":true,"cloudDailyLimitPerUser":2,"maxSkipSpeakingPerLesson":2,"audioRetentionDays":0}""";
            if (existing is null)
            {
                db.AppSettings.Add(new AppSetting
                {
                    Key = SpeakingFeatureSettings.AppSettingKey,
                    ValueJson = enabledJson
                });
            }
            else
            {
                existing.ValueJson = enabledJson;
            }
            await db.SaveChangesAsync();
        }

        try
        {
            // 3. Chưa có đồng ý gửi audio -> 400 Bad Request
            var noConsentRes = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
                TargetSentence: "Good morning",
                RecognizedTranscript: "Good morning",
                UseCloudProvider: true,
                HasAudioConsent: false));
            noConsentRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 4. Có đồng ý -> 2 lượt đầu 200 OK, lượt 3 vượt hạn mức -> 429 Too Many Requests
            var ok1 = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
                "Good morning", "Good morning", UseCloudProvider: true, HasAudioConsent: true));
            var ok2 = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
                "Good morning", "Good morning", UseCloudProvider: true, HasAudioConsent: true));
            var limited = await client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest(
                "Good morning", "Good morning", UseCloudProvider: true, HasAudioConsent: true));

            ok1.StatusCode.Should().Be(HttpStatusCode.OK);
            ok2.StatusCode.Should().Be(HttpStatusCode.OK);
            limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            // Tắt lại feature flag để không ảnh hưởng các test khác dùng chung factory
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var setting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == SpeakingFeatureSettings.AppSettingKey);
            if (setting is not null)
            {
                setting.ValueJson = """{"cloudPronunciationEnabled":false,"cloudDailyLimitPerUser":20,"maxSkipSpeakingPerLesson":2,"audioRetentionDays":0}""";
                await db.SaveChangesAsync();
            }
        }
    }
}
