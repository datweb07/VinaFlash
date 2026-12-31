using System.Diagnostics;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Sổ ghi trang, bảng, hộp, tiếng và hình đã thật sự hiện ra trong lúc thử, để tools/kiem-ke soi mục nào chưa ai mở.
/// Chỉ có trong bản phòng thử; bản phát hành bỏ hẳn các lời gọi này.
/// </summary>
internal static class LabSeen
{
    [Conditional("VF_LAB")]
    public static void Note(string kind, string text)
    {
#if VF_LAB
        if (Environment.GetEnvironmentVariable("VF_SEEN") is not { Length: > 0 } path) return;
        string from = string.Empty;
        if (kind is "Toast" or "Dialog" or "Sheet" or "Celebrate")
        {
            // Nơi gọi, để phân biệt hai chỗ cùng dùng một câu
            from = string.Join('<', new StackTrace(false).GetFrames()
                .Select(f => f.GetMethod()?.DeclaringType)
                .Where(t => t?.Namespace?.StartsWith("VinaFlash", StringComparison.Ordinal) == true)
                .Select(t => t!.FullName!.Split('.')[^1].Split('+')[0])
                .Where(n => n is not (nameof(LabSeen) or nameof(VfOverlayService) or nameof(VfDialogService) or "Safely"))
                .Distinct().Take(3));
        }

        Views.DevTools.LabMemory.Write(path, $"{DateTime.Now:HH:mm:ss}\t{kind}\t{text.ReplaceLineEndings(" ")}\t{from}\n");
#endif
    }
}
