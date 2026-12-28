namespace VinaFlash.Application.Learner;

public sealed record LearnerEntry<T>(string Key, T Value, DateTime UpdatedAt);

/// <summary>Kho dữ liệu riêng của người học trên máy. Ghi xong là dùng được ngay, có mạng và có tài khoản thì tự đồng bộ.</summary>
public interface ILearnerStore
{
    Task<T?> GetAsync<T>(string kind, string key, CancellationToken ct = default) where T : class;
    Task<IReadOnlyList<LearnerEntry<T>>> ListAsync<T>(string kind, CancellationToken ct = default) where T : class;
    Task SaveAsync<T>(string kind, string key, T value, CancellationToken ct = default) where T : class;
    Task SaveManyAsync<T>(string kind, IEnumerable<KeyValuePair<string, T>> values, CancellationToken ct = default) where T : class;
    Task RemoveAsync(string kind, string key, CancellationToken ct = default);

    /// <summary>Đếm một lần mở hoặc một lần làm xong. Không ghi nội dung.</summary>
    Task CountAsync(string feature, bool finished = false, CancellationToken ct = default);

    /// <summary>Gửi phần chưa gửi và kéo phần mới về.</summary>
    /// <param name="owner">Tài khoản đang đăng nhập. Đổi tài khoản thì dữ liệu của người trước được cất riêng, không gửi sang tài khoản này.</param>
    /// <param name="fromStart">Vừa đăng nhập: gửi hết và kéo hết.</param>
    Task SyncAsync(string owner, Func<LearnerSyncRequest, CancellationToken, Task<LearnerSyncResponse?>> send, bool fromStart, CancellationToken ct = default);
}
