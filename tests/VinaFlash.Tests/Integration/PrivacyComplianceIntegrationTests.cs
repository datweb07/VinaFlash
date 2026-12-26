using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class PrivacyComplianceIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public PrivacyComplianceIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync()
    {
        var client = _factory.CreateClient();
        string email = $"privacy_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Riêng Tư"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task Policy_Under16AgeGate_Export_DeleteAndAnonymize_ShouldWorkEndToEnd()
    {
        // 1. Trang chính sách công khai
        var anon = _factory.CreateClient();
        var policy = await anon.GetFromJsonAsync<PrivacyPolicyDocumentDto>("/api/privacy/policy");
        policy!.Version.Should().Be(PrivacyAndModerationPolicy.CurrentPolicyVersion);
        policy.MonetizationNote.Should().Contain("không tự gia hạn").And.Contain("Không quảng cáo");

        var (client, userId) = await CreateUserAsync();

        // Tạo sẵn profile công khai để kiểm tra dưới 16 tuổi sẽ bị ép về Riêng tư
        var profileRes = await client.GetAsync("/api/profile/me");
        profileRes.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cust = await db.UserProfileCustomizations.FirstAsync(c => c.UserId == userId);
            cust.Visibility = ProfileVisibility.Public;
            cust.ShowActivityOnFeed = true;
            await db.SaveChangesAsync();
        }

        // 2. Cập nhật năm sinh 2014 (dưới 16 tuổi) dù gửi AI=true -> phải bị ép tắt AI & ép hồ sơ Riêng tư
        var consentRes = await client.PutAsJsonAsync("/api/privacy/consents",
            new UpdateConsentsRequest(
                BirthYear: 2014,
                AcceptCurrentPolicy: true,
                MicrophoneConsentGranted: true,
                AiTutorConsentGranted: true,
                AnalyticsConsentGranted: true));
        consentRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var status = await consentRes.Content.ReadFromJsonAsync<PrivacyComplianceStatusDto>();
        status!.IsUnder16.Should().BeTrue();
        status.AiTutorConsentGranted.Should().BeFalse();
        status.AnalyticsConsentGranted.Should().BeFalse();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cust = await db.UserProfileCustomizations.AsNoTracking().FirstAsync(c => c.UserId == userId);
            cust.Visibility.Should().Be(ProfileVisibility.Private);
            cust.ShowActivityOnFeed.Should().BeFalse();
        }

        // 3. Kiểm duyệt tên chống giả mạo Admin khi đổi hồ sơ
        var badRename = await client.PutAsJsonAsync("/api/profile/me",
            new UpdateProfileCustomizationRequest(
                DisplayName: "Admin VinaFlash",
                Username: "vinaflash_admin",
                SelectedTitleCode: null,
                ShowcasedAchievementIds: []));
        badRename.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 4. Xuất dữ liệu cá nhân (JSON)
        var exportRes = await client.GetAsync("/api/privacy/export");
        exportRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var export = await exportRes.Content.ReadFromJsonAsync<UserDataExportDto>();
        export!.PolicyVersion.Should().Be(PrivacyAndModerationPolicy.CurrentPolicyVersion);

        // 5. Yêu cầu xóa tài khoản sai cụm từ -> 400; đúng "XOA TAI KHOAN" -> 200 (hẹn 14 ngày)
        var badDel = await client.PostAsJsonAsync("/api/privacy/delete-request",
            new RequestAccountDeletionRequest("Không dùng nữa", "SAI CUM TU"));
        badDel.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var okDel = await client.PostAsJsonAsync("/api/privacy/delete-request",
            new RequestAccountDeletionRequest("Không dùng nữa", "XOA TAI KHOAN"));
        okDel.StatusCode.Should().Be(HttpStatusCode.OK);
        var delStatus = await okDel.Content.ReadFromJsonAsync<PrivacyComplianceStatusDto>();
        delStatus!.ScheduledAnonymizationAtUtc.Should().NotBeNull();

        // 6. Hủy yêu cầu xóa -> thành công
        var cancelDel = await client.PostAsync("/api/privacy/delete-cancel", null);
        cancelDel.StatusCode.Should().Be(HttpStatusCode.OK);

        // 7. Yêu cầu lại & mô phỏng đã đến hạn -> chạy ẩn danh hóa
        await client.PostAsJsonAsync("/api/privacy/delete-request",
            new RequestAccountDeletionRequest("Xác nhận xóa", "XOA TAI KHOAN"));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var rec = await db.UserPrivacyCompliances.FirstAsync(c => c.UserId == userId);
            rec.ScheduledAnonymizationAtUtc = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();

            var svc = scope.ServiceProvider.GetRequiredService<IComplianceService>();
            int count = await svc.ProcessDueAccountAnonymizationsAsync();
            count.Should().BeGreaterThanOrEqualTo(1);

            var anonUser = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            anonUser.DisplayName.Should().Be("Tài khoản đã xóa");
            anonUser.Email.Should().EndWith("@anon.vinaflash.local");
            anonUser.IsLocked.Should().BeTrue();
        }
    }
}
