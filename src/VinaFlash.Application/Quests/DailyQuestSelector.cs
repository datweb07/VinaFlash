using System.Security.Cryptography;
using System.Text;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Quests;

/// <summary>
/// Chọn nhiệm vụ ngày từ kho mẫu. Tất định theo (người dùng, ngày): tải lại không đổi, sang ngày mới thì khác.
/// Ba nhiệm vụ luôn đo ba việc khác nhau, không bắt "20 XP" và "30 XP" cùng ngày.
/// </summary>
public static class DailyQuestSelector
{
    public const int DailyCount = 3;

    public static IReadOnlyList<QuestDefinition> Pick(Guid userId, DateOnly date, IEnumerable<QuestDefinition> pool)
    {
        string seed = $"{userId:N}:{date:yyyy-MM-dd}";
        return pool
            .Where(q => q.Period == QuestPeriod.Daily)
            .GroupBy(q => q.RuleType)
            .OrderBy(g => Hash($"{seed}:{(int)g.Key}"))
            .Take(DailyCount)
            .Select(g => g.OrderBy(q => Hash($"{seed}:{q.Code}")).First())
            .OrderBy(q => q.SortOrder)
            .ToList();
    }

    private static ulong Hash(string value) =>
        BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(value)), 0);
}
