using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <param name="Thinking">Mức suy nghĩ gửi cho Google.</param>
public sealed record AiModel(string Name, string Thinking, int PerMinute, int PerDay)
{
    /// <summary>Một mục viết là "tên:mức nghĩ:lượt mỗi phút:lượt mỗi ngày". Thiếu phần nào thì dùng mức của Flash Lite.</summary>
    public static IReadOnlyList<AiModel> Parse(string? list) =>
        (list ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(item =>
        {
            string[] p = item.Split(':', StringSplitOptions.TrimEntries);
            return new AiModel(p[0], p.ElementAtOrDefault(1) is { Length: > 0 } t ? t : "minimal", Number(p.ElementAtOrDefault(2), 15), Number(p.ElementAtOrDefault(3), 500));
        }).Where(m => m.Name.Length > 0).DistinctBy(m => m.Name).ToList();

    private static int Number(string? text, int otherwise) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0 ? n : otherwise;
}

/// <param name="IsLast">Không còn mô hình nào khác để lùi, nên đáng chờ lâu hơn.</param>
public sealed record AiModelTurn(AiModel Model, bool IsLast);

/// <summary>
/// Kho lượt gọi Google chung của cả app. Mỗi mô hình có hạn mức riêng theo phút và theo ngày giờ Thái Bình Dương;
/// chạm hạn mức thì bỏ qua mô hình đó luôn, không đợi bị từ chối.
/// </summary>
public sealed class AiModelBudget(IServiceScopeFactory scopes, IOptions<AiTutorOptions> options, IDateTimeProvider clock)
{
    private static readonly TimeZoneInfo Pacific = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    public IReadOnlyList<AiModel> Models { get; } = AiModel.Parse(options.Value.Models);

    public static DateOnly PacificDay(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Pacific));

    /// <summary>Lúc Google cấp lượt mới.</summary>
    public static DateTime NextDay(DateTime utc) => TimeZoneInfo.ConvertTimeToUtc(PacificDay(utc).AddDays(1).ToDateTime(TimeOnly.MinValue), Pacific);

    private static DateTime Minute(DateTime utc) => new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);

    /// <summary>Giữ một lượt của mô hình đầu tiên còn dùng được, theo thứ tự trong cấu hình.</summary>
    public async Task<AiModelTurn?> TakeAsync(IReadOnlySet<string> tried, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.UtcNow;
        var (day, minute) = (PacificDay(now), Minute(now));
        var rows = await db.AiModelDays.AsNoTracking().Where(d => d.Day == day).ToListAsync(ct);

        for (int i = 0; i < Models.Count; i++)
        {
            var model = Models[i];
            if (tried.Contains(model.Name)) continue;
            if (rows.All(r => r.Model != model.Name)) await AddDayAsync(db, model.Name, day, ct);

            // Hai người cùng tới ở lượt cuối thì chỉ một câu lệnh thắng
            int won = await db.AiModelDays.Where(d => d.Model == model.Name && d.Day == day && d.Used < model.PerDay
                    && (d.RestUntilUtc == null || d.RestUntilUtc <= now) && (d.MinuteUtc != minute || d.MinuteUsed < model.PerMinute))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Used, d => d.Used + 1)
                    .SetProperty(d => d.MinuteUsed, d => d.MinuteUtc == minute ? d.MinuteUsed + 1 : 1)
                    .SetProperty(d => d.MinuteUtc, minute), ct);
            if (won == 1) return new AiModelTurn(model, !Models.Skip(i + 1).Any(m => !tried.Contains(m.Name) && IsFree(rows.FirstOrDefault(r => r.Model == m.Name), m, now)));

            await db.AiModelDays.Where(d => d.Model == model.Name && d.Day == day).ExecuteUpdateAsync(s => s.SetProperty(d => d.Fallbacks, d => d.Fallbacks + 1), ct);
        }

        return tried.Count == 0 ? await LastResortAsync(db, rows, day, minute, ct) : null;
    }

    /// <summary>
    /// Mọi mô hình cùng đang nghỉ. Nghỉ vì hỏng thì vẫn đáng hỏi lại một lần và chờ lâu hơn, còn hơn báo lỗi ngay cho người học;
    /// nghỉ vì hết hạn mức thì thôi.
    /// </summary>
    private async Task<AiModelTurn?> LastResortAsync(AppDbContext db, List<AiModelDay> rows, DateOnly day, DateTime minute, CancellationToken ct)
    {
        foreach (var row in rows.OrderBy(r => r.RestUntilUtc))
        {
            if (Models.FirstOrDefault(m => m.Name == row.Model) is not { } model) continue;
            string? last = await db.AiModelCalls.AsNoTracking().Where(c => c.Model == model.Name).OrderByDescending(c => c.AtUtc).Select(c => c.Outcome).FirstOrDefaultAsync(ct);
            if (!Failed(last)) continue;
            int won = await db.AiModelDays.Where(d => d.Model == model.Name && d.Day == day && d.Used < model.PerDay && (d.MinuteUtc != minute || d.MinuteUsed < model.PerMinute))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Used, d => d.Used + 1)
                    .SetProperty(d => d.MinuteUsed, d => d.MinuteUtc == minute ? d.MinuteUsed + 1 : 1)
                    .SetProperty(d => d.MinuteUtc, minute), ct);
            if (won == 1) return new AiModelTurn(model, true);
        }

        return null;
    }

    private static bool Failed(string? outcome) => outcome is "error" or "slow" or "cut" or Gone;

    private static bool IsFree(AiModelDay? row, AiModel model, DateTime now) =>
        model.PerDay > 0 && model.PerMinute > 0
        && (row is null || row.Used < model.PerDay && !(row.RestUntilUtc > now) && (row.MinuteUtc != Minute(now) || row.MinuteUsed < model.PerMinute));

    private static async Task AddDayAsync(AppDbContext db, string model, DateOnly day, CancellationToken ct)
    {
        var row = new AiModelDay { Model = model, Day = day, MinuteUtc = DateTime.UnixEpoch };
        db.AiModelDays.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Lượt khác vừa mở ngày mới cho mô hình này
        }
        db.Entry(row).State = EntityState.Detached;
    }

    /// <summary>Ghi kết quả một lần gọi. Hỏng thì cho mô hình nghỉ tới <paramref name="restUntil"/>.</summary>
    public async Task RecordAsync(AiModel model, string outcome, int? firstTextMs, int totalMs, DateTime? restUntil = null)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.UtcNow;
        db.AiModelCalls.Add(new AiModelCall { Model = model.Name, AtUtc = now, Outcome = outcome, FirstTextMs = firstTextMs, TotalMs = totalMs });
        await db.SaveChangesAsync();
        if (restUntil is not { } until)
        {
            // Mô hình đang nghỉ mà trả lời được thì thôi nghỉ
            if (outcome == "ok") await db.AiModelDays.Where(d => d.Model == model.Name && d.RestUntilUtc > now).ExecuteUpdateAsync(s => s.SetProperty(d => d.RestUntilUtc, (DateTime?)null));
            return;
        }

        if (Failed(outcome))
        {
            var since = now.AddHours(-2);
            var recent = await db.AiModelCalls.AsNoTracking().Where(c => c.Model == model.Name && c.AtUtc >= since && c.Outcome != "left")
                .OrderByDescending(c => c.AtUtc).Select(c => c.Outcome).Take(LongestRests.Length + 1).ToListAsync();
            until = now + Rest(recent.TakeWhile(Failed).Count(), until - now);
        }

        var day = PacificDay(now);
        await db.AiModelDays.Where(d => d.Model == model.Name && d.Day == day)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.RestUntilUtc, until).SetProperty(d => d.Fallbacks, d => d.Fallbacks + 1));
    }

    private static readonly TimeSpan[] LongestRests = [TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(30)];

    /// <summary>Hỏng liên tiếp thì nghỉ lâu dần: mỗi lần thử lại một mô hình đang hỏng là một người học phải chờ thêm mấy giây.</summary>
    public static TimeSpan Rest(int failuresInARow, TimeSpan first) => failuresInARow <= 1 ? first : LongestRests[Math.Min(failuresInARow - 2, LongestRests.Length - 1)];

    /// <summary>Kết quả của một lần gọi mà Google nói mô hình không còn hoặc khóa không dùng được.</summary>
    public const string Gone = "gone";

    /// <summary>Lần gọi gần nhất của mọi mô hình đều là <see cref="Gone"/>.</summary>
    public async Task<bool> IsGoneAsync(CancellationToken ct = default)
    {
        if (Models.Count == 0) return false;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var model in Models.Where(m => m.PerDay > 0 && m.PerMinute > 0))
        {
            if (await db.AiModelCalls.AsNoTracking().Where(c => c.Model == model.Name).OrderByDescending(c => c.AtUtc).Select(c => c.Outcome).FirstOrDefaultAsync(ct) != Gone) return false;
        }

        return true;
    }

    /// <summary>Mọi mô hình đều đã hết lượt của hôm nay.</summary>
    public async Task<bool> IsSpentAsync(CancellationToken ct = default)
    {
        if (Models.Count == 0) return false;
        await using var scope = scopes.CreateAsyncScope();
        var now = clock.UtcNow;
        var (day, next) = (PacificDay(now), NextDay(now));
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AiModelDays.AsNoTracking().Where(d => d.Day == day).ToListAsync(ct);
        return Models.All(m => m.PerDay == 0 || rows.FirstOrDefault(r => r.Model == m.Name) is { } row && (row.Used >= m.PerDay || row.RestUntilUtc >= next));
    }

    public async Task<IReadOnlyList<AiModelUsageDto>> SummaryAsync(CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.UtcNow;
        var (day, since) = (PacificDay(now), now.AddDays(-1));
        var rows = await db.AiModelDays.AsNoTracking().Where(d => d.Day == day).ToListAsync(ct);
        var calls = await db.AiModelCalls.AsNoTracking().Where(c => c.AtUtc >= since && c.Outcome == "ok").Select(c => new { c.Model, c.FirstTextMs, c.TotalMs }).ToListAsync(ct);
        return Models.Select(m =>
        {
            var row = rows.FirstOrDefault(r => r.Model == m.Name);
            var mine = calls.Where(c => c.Model == m.Name).ToList();
            return new AiModelUsageDto(m.Name, row?.Used ?? 0, m.PerDay, m.PerMinute, row?.Fallbacks ?? 0, mine.Count,
                Median(mine.Where(c => c.FirstTextMs is not null).Select(c => c.FirstTextMs!.Value)), Median(mine.Select(c => c.TotalMs)),
                row?.RestUntilUtc > now ? row.RestUntilUtc : null);
        }).ToList();
    }

    public static int? Median(IEnumerable<int> values)
    {
        int[] sorted = [.. values.Order()];
        return sorted.Length == 0 ? null : sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2;
    }
}
