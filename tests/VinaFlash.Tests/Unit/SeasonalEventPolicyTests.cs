using FluentAssertions;
using VinaFlash.Application.Events;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class SeasonalEventPolicyTests
{
    [Fact]
    public void IsEventActiveAt_ShouldEnforceExactTimeBoundariesAndEmergencyKillSwitch()
    {
        // Giáng sinh theo giờ Việt Nam: 2026-12-20 00:00 (+07:00) -> 2026-12-27 00:00 (+07:00)
        var startUtc = SeasonalEventPolicy.ConvertLocalWallClockToUtc(new DateTime(2026, 12, 20, 0, 0, 0), "Asia/Ho_Chi_Minh");
        var endUtc = SeasonalEventPolicy.ConvertLocalWallClockToUtc(new DateTime(2026, 12, 27, 0, 0, 0), "Asia/Ho_Chi_Minh");

        startUtc.Should().Be(new DateTime(2026, 12, 19, 17, 0, 0, DateTimeKind.Utc));
        endUtc.Should().Be(new DateTime(2026, 12, 26, 17, 0, 0, DateTimeKind.Utc));

        // 1ms trước giờ mở -> chưa mở
        SeasonalEventPolicy.IsEventActiveAt(startUtc, endUtc, SeasonalEventStatus.Active, false, startUtc.AddMilliseconds(-1))
            .Should().BeFalse();

        // Đúng giờ mở -> đang mở
        SeasonalEventPolicy.IsEventActiveAt(startUtc, endUtc, SeasonalEventStatus.Active, false, startUtc)
            .Should().BeTrue();

        // 1ms trước giờ đóng -> vẫn đang mở
        SeasonalEventPolicy.IsEventActiveAt(startUtc, endUtc, SeasonalEventStatus.Active, false, endUtc.AddMilliseconds(-1))
            .Should().BeTrue();

        // Đúng giờ đóng -> đã hết hạn (không cho nhận thưởng sau khi hết hạn)
        SeasonalEventPolicy.IsEventActiveAt(startUtc, endUtc, SeasonalEventStatus.Active, false, endUtc)
            .Should().BeFalse();

        // Công tắc tắt khẩn cấp -> ẩn ngay lập tức dù đang trong thời gian chạy
        SeasonalEventPolicy.IsEventActiveAt(startUtc, endUtc, SeasonalEventStatus.Active, isEmergencyDisabled: true, startUtc.AddHours(2))
            .Should().BeFalse();
    }

    [Fact]
    public void SelectPrimaryThemeEvent_WhenOverlapping_ShouldPickHighestPriorityDeterministically()
    {
        var now = DateTime.UtcNow;
        var valentine = new SeasonalEventSummaryDto(
            Guid.NewGuid(), "valentine_2027", "Valentine", "", now.AddDays(-1), now.AddDays(3), "Asia/Ho_Chi_Minh",
            Priority: 10, SeasonalEventStatus.Active, false, "rose", "Hoa Hồng", "🌹", 0, 0, SeasonalThemeConfigDto.OfflineFallback);

        var tet = new SeasonalEventSummaryDto(
            Guid.NewGuid(), "tet_2027", "Tết Nguyên đán", "", now.AddDays(-2), now.AddDays(5), "Asia/Ho_Chi_Minh",
            Priority: 50, SeasonalEventStatus.Active, false, "banh_chung", "Bánh Chưng", "🧧", 0, 0, SeasonalThemeConfigDto.OfflineFallback);

        var primary = SeasonalEventPolicy.SelectPrimaryThemeEvent([valentine, tet]);
        primary!.Code.Should().Be("tet_2027");
    }

    [Fact]
    public void ValidateThemeWcagAA_ShouldRejectLowContrastAndPassAll11VietnameseHolidayTemplates()
    {
        // Màu vàng nhạt trên chữ trắng -> độ tương phản rất thấp -> phải từ chối
        var bad = SeasonalEventPolicy.ValidateThemeWcagAA("#FFF59D", "#58CC02", "#EAF8F0", "#1B2E24");
        bad.IsValid.Should().BeFalse();

        // Bản dự phòng offline phải đạt AA
        var fallback = SeasonalThemeConfigDto.OfflineFallback;
        SeasonalEventPolicy.ValidateThemeWcagAA(
            fallback.AccentHexLight, fallback.AccentHexDark, fallback.SurfaceTintHexLight, fallback.SurfaceTintHexDark)
            .IsValid.Should().BeTrue();

        // Toàn bộ 11 mẫu lễ hội Việt Nam đều phải đạt WCAG AA
        var templates = SeasonalEventPolicy.GetVietnameseHolidayTemplates();
        templates.Should().HaveCount(11);
        foreach (var t in templates)
        {
            var check = SeasonalEventPolicy.ValidateThemeWcagAA(
                t.Theme.AccentHexLight, t.Theme.AccentHexDark, t.Theme.SurfaceTintHexLight, t.Theme.SurfaceTintHexDark);
            check.IsValid.Should().BeTrue($"Template {t.SuggestedCode} must satisfy WCAG AA: {check.ErrorMessage}");
        }
    }
}
