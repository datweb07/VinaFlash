using System.Globalization;

namespace VinaFlash.Application.Services;

/// <summary>Một quy tắc cho mọi nút: chỉ viết hoa chữ đầu. Chuỗi gõ toàn chữ hoa cũng được hạ xuống, trừ tên riêng và viết tắt.</summary>
public static class ButtonCase
{
    private static readonly HashSet<string> Kept = ["XP", "AI", "QR", "ID", "IELTS", "TOEIC"];

    public static string Apply(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? string.Empty;
        var letters = text.Where(char.IsLetter).ToList();
        if (letters.Count == 0) return text;

        string result = text;
        if (letters.Count > 3 && letters.All(char.IsUpper))
        {
            result = string.Join(' ', text.Split(' ').Select(word => Kept.Contains(word) ? word : word.ToLower(CultureInfo.CurrentCulture)));
        }

        // "+20 XP" hay "50 xu" bắt đầu bằng số thì chữ đứng sau giữ nguyên
        int first = result.TakeWhile(c => !char.IsLetterOrDigit(c)).Count();
        return first < result.Length && char.IsLower(result[first])
            ? result[..first] + char.ToUpper(result[first], CultureInfo.CurrentCulture) + result[(first + 1)..]
            : result;
    }
}
