using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VinaFlash.Infrastructure.Local.Services;

/// <summary>
/// Chỗ cất phiên đăng nhập khi máy không cho dùng kho khóa của hệ thống (bản macOS chưa ký, một số cách tự cài trên iPhone).
/// Nội dung mã hóa AES-GCM bằng khóa ngẫu nhiên riêng của từng máy, tệp chỉ chủ máy đọc được.
/// Khóa nằm cạnh tệp nên cách này chặn việc đọc nhầm, chép lẻ tệp, lộ qua nhật ký; nó KHÔNG chặn được
/// phần mềm độc hại chạy cùng tài khoản. Vì vậy chỉ dùng khi kho khóa hệ thống từ chối.
/// </summary>
public sealed class EncryptedFileStore(string folder)
{
    private const int KeySize = 32, NonceSize = 12, TagSize = 16;
    private readonly object _sync = new();

    private string DataPath => Path.Combine(folder, "session.bin");
    private string KeyPath => Path.Combine(folder, "session.key");

    public string? Get(string name)
    {
        lock (_sync) return Load().GetValueOrDefault(name);
    }

    public void Set(string name, string value)
    {
        lock (_sync)
        {
            var all = Load();
            all[name] = value;
            Save(all);
        }
    }

    public void Remove(string name)
    {
        lock (_sync)
        {
            var all = Load();
            if (!all.Remove(name)) return;
            if (all.Count > 0)
            {
                Save(all);
                return;
            }

            File.Delete(DataPath);
            File.Delete(KeyPath);
        }
    }

    /// <summary>Tệp hỏng hoặc mất khóa thì coi như chưa đăng nhập: người dùng đăng nhập lại, app không sập.</summary>
    private Dictionary<string, string> Load()
    {
        try
        {
            if (!File.Exists(DataPath) || !File.Exists(KeyPath)) return [];
            byte[] sealedBytes = File.ReadAllBytes(DataPath);
            if (sealedBytes.Length < NonceSize + TagSize) return [];
            var nonce = sealedBytes.AsSpan(0, NonceSize);
            var tag = sealedBytes.AsSpan(NonceSize, TagSize);
            var hidden = sealedBytes.AsSpan(NonceSize + TagSize);
            byte[] plain = new byte[hidden.Length];
            using var aes = new AesGcm(File.ReadAllBytes(KeyPath), TagSize);
            aes.Decrypt(nonce, hidden, tag, plain);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(plain) ?? [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }
    }

    private void Save(Dictionary<string, string> all)
    {
        Directory.CreateDirectory(folder);
        byte[] plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(all));
        byte[] key = File.Exists(KeyPath) && File.ReadAllBytes(KeyPath) is { Length: KeySize } old ? old : RandomNumberGenerator.GetBytes(KeySize);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] tag = new byte[TagSize], hidden = new byte[plain.Length];
        using (var aes = new AesGcm(key, TagSize)) aes.Encrypt(nonce, plain, hidden, tag);
        Write(KeyPath, key);
        Write(DataPath, [.. nonce, .. tag, .. hidden]);
    }

    /// <summary>Ghi ra tệp tạm rồi mới thay: tắt máy giữa chừng không để lại tệp dở.</summary>
    private static void Write(string path, byte[] bytes)
    {
        string draft = path + ".new";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var file = new FileStream(draft, options)) file.Write(bytes);
        File.Move(draft, path, overwrite: true);
    }
}
