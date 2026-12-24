using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.RichContent;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class RichContentIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public RichContentIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateClientAsync()
    {
        var client = _factory.CreateClient();
        string email = $"rich_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Học Viên Đọc Hiểu"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task RichContent_ShouldExpandCourseToFourUnits_AndServeStoriesDictionarySpotlightAndOfflinePacks()
    {
        // 1. Xác nhận khóa học mẫu đã mở rộng lên ít nhất 4 chương (A1 -> A2)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            int unitCount = await db.Units.CountAsync();
            unitCount.Should().BeGreaterOrEqualTo(4);
        }

        var client = await CreateClientAsync();

        // 2. Lấy danh sách bài hội thoại/đọc hiểu (ít nhất 4 bài A1-A2)
        var stories = await client.GetFromJsonAsync<List<StoryReadingSummaryDto>>("/api/content/stories");
        stories.Should().HaveCountGreaterOrEqualTo(4);

        // 3. Chi tiết bài đầu tiên có sẵn Lines, Questions & InlineDictionary để chạm-để-dịch 0ms
        var detail = await client.GetFromJsonAsync<StoryReadingDetailDto>($"/api/content/stories/{stories![0].Id}");
        detail.Should().NotBeNull();
        detail!.Lines.Should().NotBeEmpty();
        detail.Questions.Should().NotBeEmpty();
        detail.InlineDictionary.Should().NotBeEmpty();

        // 4. Tra từ điển hỗ trợ cả biến thể số nhiều/chia động từ
        var lookup = await client.GetFromJsonAsync<DictionaryLookupDto>("/api/content/dictionary?word=tickets");
        lookup.Should().NotBeNull();
        lookup!.Word.Should().Be("ticket");
        lookup.Ipa.Should().Contain("/");

        // 5. Từ của ngày & Thành ngữ
        var spotlight = await client.GetFromJsonAsync<DailySpotlightDto>("/api/content/daily-spotlight");
        spotlight.Should().NotBeNull();
        spotlight!.WordOfTheDay.IsIdiom.Should().BeFalse();
        spotlight.IdiomOfTheDay.IsIdiom.Should().BeTrue();

        // 6. Gói tải ngoại tuyến (có EstimatedBytes & tải đầy đủ payload)
        var packs = await client.GetFromJsonAsync<List<OfflineContentPackDto>>("/api/content/offline-packs");
        packs.Should().Contain(p => p.PackId == "pack_a1" && p.EstimatedBytes > 0);

        var downloaded = await client.GetFromJsonAsync<OfflineContentPackPayloadDto>("/api/content/offline-packs/pack_a1/download");
        downloaded.Should().NotBeNull();
        downloaded!.Stories.Should().NotBeEmpty();
        downloaded.DictionaryEntries.Should().NotBeEmpty();
    }
}
