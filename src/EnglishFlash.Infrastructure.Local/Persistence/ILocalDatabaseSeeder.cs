namespace EnglishFlash.Infrastructure.Local.Persistence;

public interface ILocalDatabaseSeeder
{
    /// <summary>
    /// Nạp sẵn 3 bộ thẻ (30 từ vựng mẫu) nếu cơ sở dữ liệu local đang trống.
    /// An toàn khi gọi nhiều lần (idempotent).
    /// </summary>
    Task SeedAsync(CancellationToken ct = default);
}
