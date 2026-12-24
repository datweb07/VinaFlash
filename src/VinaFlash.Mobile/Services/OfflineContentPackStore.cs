using System.Text.Json;
using VinaFlash.Application.RichContent;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Lưu trữ cục bộ các gói nội dung ngoại tuyến (bài hội thoại + từ điển) để đọc/nghe không cần mạng và xóa gói giải phóng dung lượng.
/// </summary>
public sealed class OfflineContentPackStore
{
    private readonly string _packDir = Path.Combine(FileSystem.AppDataDirectory, "offline_packs");

    public async Task<long> SavePackAsync(OfflineContentPackPayloadDto payload, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_packDir);
        string filePath = GetPath(payload.Metadata.PackId);
        string json = JsonSerializer.Serialize(payload);
        await File.WriteAllTextAsync(filePath, json, ct);
        return new FileInfo(filePath).Length;
    }

    public async Task<IReadOnlyList<OfflineContentPackPayloadDto>> LoadAllPacksAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(_packDir)) return Array.Empty<OfflineContentPackPayloadDto>();

        var result = new List<OfflineContentPackPayloadDto>();
        foreach (var file in Directory.GetFiles(_packDir, "*.json"))
        {
            try
            {
                string json = await File.ReadAllTextAsync(file, ct);
                var payload = JsonSerializer.Deserialize<OfflineContentPackPayloadDto>(json);
                if (payload is not null) result.Add(payload);
            }
            catch
            {
                // Bỏ qua file hỏng
            }
        }

        return result;
    }

    public long GetDownloadedSizeBytes(string packId)
    {
        string path = GetPath(packId);
        return File.Exists(path) ? new FileInfo(path).Length : 0;
    }

    public bool IsDownloaded(string packId) => File.Exists(GetPath(packId));

    public void DeletePack(string packId)
    {
        string path = GetPath(packId);
        if (File.Exists(path)) File.Delete(path);
    }

    private string GetPath(string packId)
    {
        string safe = string.Concat(packId.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-')).ToLowerInvariant();
        return Path.Combine(_packDir, $"{safe}.json");
    }
}
