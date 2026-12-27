using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Features;

/// <summary>Đổi số mỗi lần bảng cài đặt bị ghi, để bản đã nhớ trong bộ nhớ không bị dùng tiếp.</summary>
public static class SettingsStamp
{
    private static long _value;

    public static long Current => Interlocked.Read(ref _value);
    public static void Bump() => Interlocked.Increment(ref _value);
}

/// <summary>
/// Đọc bảng cài đặt, nhớ tối đa 30 giây. Công tắc được hỏi ở hầu hết yêu cầu nên không thể đọc database mỗi lần.
/// Máy chủ này lưu là thấy ngay; nếu có máy chủ thứ hai thì nó thấy sau 30 giây.
/// </summary>
public sealed class SettingsSnapshot
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(30);

    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    public SettingsSnapshot(AppDbContext db, IMemoryCache cache) => (_db, _cache) = (db, cache);

    public async Task<IReadOnlyDictionary<string, string>> LoadAsync(CancellationToken ct)
    {
        string key = $"app-settings:{SettingsStamp.Current}";
        if (_cache.TryGetValue(key, out IReadOnlyDictionary<string, string>? known) && known is not null) return known;
        IReadOnlyDictionary<string, string> fresh = await _db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.ValueJson, StringComparer.Ordinal, ct);
        return _cache.Set(key, fresh, KeepFor);
    }

    public async Task<string?> GetAsync(string key, CancellationToken ct) => (await LoadAsync(ct)).GetValueOrDefault(key);

    /// <summary>true, false, hoặc null khi giá trị không phải bật hay tắt.</summary>
    public static bool? ReadBool(string? json) => json?.Trim().Trim('"').ToLowerInvariant() switch
    {
        "true" => true,
        "false" => false,
        _ => null
    };

    public static JsonElement? ReadJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
