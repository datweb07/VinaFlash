using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

public class MediaAsset : BaseEntity
{
    public string StorageKey { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public Guid UploadedByUserId { get; set; }
}
