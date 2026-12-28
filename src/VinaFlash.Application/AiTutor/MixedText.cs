namespace VinaFlash.Application.AiTutor;

/// <summary>Người học gõ chen tiếng Việt vào câu tiếng Anh, ví dụ "Can you giúp me with cái hộp này?".</summary>
public static class MixedText
{
    private const string Marks = "ăâđêôơưàảãáạằẳẵắặầẩẫấậèẻẽéẹềểễếệìỉĩíịòỏõóọồổỗốộờởỡớợùủũúụừửữứựỳỷỹýỵ";
    // Từ mượn có dấu trong chính tiếng Anh
    private static readonly HashSet<string> English = ["café", "cafés", "résumé", "resumé", "fiancé", "fiancée", "cliché", "décor", "à", "exposé"];

    /// <summary>Có ít nhất một tiếng viết bằng chữ có dấu của tiếng Việt. Gõ không dấu thì không nhận ra được.</summary>
    public static bool HasVietnamese(string? text) =>
        (text ?? "").Normalize().ToLowerInvariant().Split([' ', ',', '.', '?', '!', '"', '(', ')', '\n'], StringSplitOptions.RemoveEmptyEntries).Any(w => !English.Contains(w) && w.Any(Marks.Contains));
}
