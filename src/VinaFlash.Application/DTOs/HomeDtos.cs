using VinaFlash.Application.Events;

namespace VinaFlash.Application.DTOs;

/// <summary>Mọi số liệu app cần khi mở, trong một lần gọi (mục 9.1).</summary>
public sealed record HomeDto(
    int Streak,
    bool StudiedToday,
    int Coins,
    int Gems,
    int StreakFreezes,
    int TodayXp,
    int DailyGoalXp,
    int QuestsCompleted,
    int QuestsTotal,
    IReadOnlyList<SeasonalEventSummaryDto> ActiveEvents,
    int FriendRequests,
    int PendingGifts,
    int UnreadNotifications,
    bool AiTutorEnabled,
    bool HeartsEnabled,
    DateTime GeneratedAtUtc,
    IReadOnlyList<Guid>? OpenedChestUnitIds = null);

/// <summary>Kết quả mở rương cuối chương.</summary>
public sealed record UnitChestDto(bool AlreadyOpened, int Coins, int Gems);

public sealed record StreakCalendarDto(
    int Year,
    int Month,
    IReadOnlyList<DateOnly> StudyDays,
    IReadOnlyList<DateOnly> FreezeDays,
    int CurrentStreak,
    int LongestStreak,
    int StreakFreezes,
    bool StudiedToday);
