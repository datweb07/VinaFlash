using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;

namespace VinaFlash.Tests.Integration;

public sealed class AdminApiIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public AdminApiIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> RegisterUserAsync(string? password = null)
    {
        var client = _factory.CreateClient();
        var email = $"user_{Guid.NewGuid():N}@vinaflash.vn";
        var pwd = password ?? "StrongPass123";
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, pwd, "Test User"));
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateAdminClientAsync()
    {
        var (_, userAuth) = await RegisterUserAsync("AdminPass123");

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByIdAsync(userAuth.User.Id.ToString());
            await userManager.AddToRoleAsync(user!, AppRoles.Admin);
        }

        // Đăng nhập lại để nhận JWT chứa role Admin
        var client = _factory.CreateClient();
        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(userAuth.User.Email, "AdminPass123"));
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var adminAuth = (await loginRes.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        return (client, adminAuth);
    }

    [Fact]
    public async Task AdminEndpoints_ShouldRejectAnonymousWith401_AndRegularUserWith403()
    {
        var anonClient = _factory.CreateClient();
        var (userClient, _) = await RegisterUserAsync();

        string[] routes =
        [
            "/api/admin/users",
            "/api/admin/courses",
            "/api/admin/media",
            "/api/admin/analytics/overview",
            "/api/admin/settings",
            "/api/admin/audit-logs"
        ];

        foreach (var route in routes)
        {
            (await anonClient.GetAsync(route)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, route);
            (await userClient.GetAsync(route)).StatusCode.Should().Be(HttpStatusCode.Forbidden, route);
        }
    }

    [Fact]
    public async Task AdminUsers_LockBlocksLoginAndRefresh_AndProtectsSelfDemote()
    {
        var (adminClient, adminAuth) = await CreateAdminClientAsync();
        var (targetClient, targetAuth) = await RegisterUserAsync("TargetPass123");

        // 1. Admin không thể tự khóa hay tự hạ quyền
        var selfLock = await adminClient.PostAsync($"/api/admin/users/{adminAuth.User.Id}/lock", null);
        selfLock.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var selfDemote = await adminClient.PutAsJsonAsync($"/api/admin/users/{adminAuth.User.Id}/role", new UpdateUserRoleRequest(AppRoles.User));
        selfDemote.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Admin khóa user thường
        var lockRes = await adminClient.PostAsync($"/api/admin/users/{targetAuth.User.Id}/lock", null);
        lockRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // User bị khóa không thể login hoặc refresh token
        var loginBlocked = await targetClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(targetAuth.User.Email, "TargetPass123"));
        loginBlocked.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var refreshBlocked = await targetClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(targetAuth.RefreshToken));
        refreshBlocked.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. Mở khóa và đăng nhập lại thành công
        var unlockRes = await adminClient.PostAsync($"/api/admin/users/{targetAuth.User.Id}/unlock", null);
        unlockRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var loginOk = await targetClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(targetAuth.User.Email, "TargetPass123"));
        loginOk.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Kiểm tra danh sách & chi tiết user + AuditLog
        var detail = await adminClient.GetFromJsonAsync<AdminUserDetailDto>($"/api/admin/users/{targetAuth.User.Id}");
        detail.Should().NotBeNull();
        detail!.Email.Should().Be(targetAuth.User.Email);

        var auditPage = await adminClient.GetFromJsonAsync<PagedResult<AuditLogDto>>("/api/admin/audit-logs?action=USER_LOCK");
        auditPage!.Items.Should().Contain(l => l.EntityId == targetAuth.User.Id.ToString());
    }

    [Fact]
    public async Task AdminContent_CrudPublishDuplicateExportImport_ShouldWorkEndToEnd()
    {
        var (adminClient, _) = await CreateAdminClientAsync();
        var slug = $"course-{Guid.NewGuid():N}"[..24];

        // 1. Tạo Course -> Unit -> Lesson
        var courseRes = await adminClient.PostAsJsonAsync("/api/admin/courses",
            new UpsertCourseRequest(slug, "Khóa học Admin Test", "Mô tả", "A1", 10));
        courseRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var course = (await courseRes.Content.ReadFromJsonAsync<AdminCourseListItemDto>())!;

        var unitRes = await adminClient.PostAsJsonAsync("/api/admin/units",
            new UpsertUnitRequest(course.Id, "Chương 1 Test", null, 1));
        unitRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var unit = (await unitRes.Content.ReadFromJsonAsync<AdminUnitNodeDto>())!;

        var lessonRes = await adminClient.PostAsJsonAsync("/api/admin/lessons",
            new UpsertLessonRequest(unit.Id, "Bài 1 Test", null, 1, 25));
        lessonRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var lesson = (await lessonRes.Content.ReadFromJsonAsync<AdminLessonNodeDto>())!;

        // 2. Publish bài học rỗng phải bị chặn (400)
        var emptyPublish = await adminClient.PostAsync($"/api/admin/content/lesson/{lesson.Id}/publish", null);
        emptyPublish.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. Thêm bài tập hợp lệ rồi Publish Lesson -> Unit -> Course
        var exRes = await adminClient.PostAsJsonAsync("/api/admin/exercises", new UpsertExerciseRequest(
            lesson.Id,
            ExerciseType.MultipleChoice,
            1,
            "Chọn nghĩa của Cat",
            "Cat là con mèo",
            """{"options":["Con mèo","Con chó"],"correctIndex":0}"""));
        exRes.StatusCode.Should().Be(HttpStatusCode.Created);

        (await adminClient.PostAsync($"/api/admin/content/lesson/{lesson.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await adminClient.PostAsync($"/api/admin/content/unit/{unit.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await adminClient.PostAsync($"/api/admin/content/course/{course.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Nhân bản bài học (giữ nguyên bài tập)
        var dupRes = await adminClient.PostAsync($"/api/admin/lessons/{lesson.Id}/duplicate", null);
        dupRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var dupLesson = (await dupRes.Content.ReadFromJsonAsync<AdminLessonNodeDto>())!;
        dupLesson.Exercises.Should().HaveCount(1);

        // 5. Export JSON -> Import lại dưới slug mới
        var exported = await adminClient.GetFromJsonAsync<CourseImportExportDto>($"/api/admin/courses/{course.Id}/export");
        exported.Should().NotBeNull();
        var importedPayload = exported! with { Slug = $"{slug}-copy" };
        var importRes = await adminClient.PostAsJsonAsync("/api/admin/courses/import", importedPayload);
        importRes.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AdminMediaAndSystem_ShouldValidateUploadAndUpdateSettings()
    {
        var (adminClient, _) = await CreateAdminClientAsync();

        // 1. Chặn file thực thi & file quá 5MB
        var badMime = await adminClient.PostAsJsonAsync("/api/admin/media/presign",
            new PresignMediaRequest("virus.exe", "application/x-msdownload", 1024));
        badMime.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var tooLarge = await adminClient.PostAsJsonAsync("/api/admin/media/presign",
            new PresignMediaRequest("huge.png", "image/png", 10 * 1024 * 1024));
        tooLarge.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Presign hợp lệ -> trả về AssetId & UploadUrl
        var presignRes = await adminClient.PostAsJsonAsync("/api/admin/media/presign",
            new PresignMediaRequest("apple.png", "image/png", 2048));
        presignRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var presign = (await presignRes.Content.ReadFromJsonAsync<PresignMediaResponse>())!;
        presign.AssetId.Should().NotBeEmpty();

        // 3. Analytics & Settings
        var overview = await adminClient.GetFromJsonAsync<AnalyticsOverviewDto>("/api/admin/analytics/overview");
        overview.Should().NotBeNull();
        overview!.TotalUsers.Should().BeGreaterThan(0);

        var settingRes = await adminClient.PutAsJsonAsync("/api/admin/settings/heartsEnabled",
            new UpdateAppSettingRequest("true", "Test bật hearts"));
        settingRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var setting = (await settingRes.Content.ReadFromJsonAsync<AppSettingDto>())!;
        setting.ValueJson.Should().Be("true");
    }
}
