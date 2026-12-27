using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VinaFlash.Application.Payments;

/// <param name="Autofill">App ngân hàng nhận được số tài khoản, số tiền và nội dung điền sẵn.</param>
public sealed record BankApp(string Id, string Name, string Bank, string? Logo, bool Autofill);

/// <summary>Danh sách app ngân hàng của VietQR và liên kết mở app.</summary>
public static class BankApps
{
    public const string ListUrl = "https://api.vietqr.io/v2/android-app-deeplinks";
    public const string AppleListUrl = "https://api.vietqr.io/v2/ios-app-deeplinks";
    private const string PayUrl = "https://dl.vietqr.io/pay";

    /// <summary>Đọc danh sách; dữ liệu hỏng hoặc rỗng thì trả về danh sách rỗng để bên gọi dùng bản có sẵn trong app.</summary>
    public static IReadOnlyList<BankApp> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("apps", out var apps) || apps.ValueKind != JsonValueKind.Array) return [];
            return apps.EnumerateArray()
                .Select(a => new BankApp(Text(a, "appId"), Text(a, "appName"), Text(a, "bankName"),
                    Text(a, "appLogo") is { Length: > 0 } logo && logo.StartsWith("https://", StringComparison.Ordinal) ? logo : null, Text(a, "autofill") == "1"))
                .Where(a => a.Id.Length > 0 && a.Name.Length > 0)
                .DistinctBy(a => a.Id)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Tìm không cần gõ dấu; ngân hàng vừa dùng đứng đầu, rồi tới ngân hàng điền sẵn được.</summary>
    public static IReadOnlyList<BankApp> Search(IEnumerable<BankApp> apps, string? query, IReadOnlyList<string> recent)
    {
        string wanted = Plain(query);
        return apps
            .Where(a => wanted.Length == 0 || Plain($"{a.Name} {a.Bank} {a.Id}").Contains(wanted, StringComparison.Ordinal))
            .Select((app, index) => (app, index, seen: recent.ToList().IndexOf(app.Id)))
            .OrderBy(x => x.seen < 0 ? int.MaxValue : x.seen)
            .ThenBy(x => x.app.Autofill ? 0 : 1)
            .ThenBy(x => x.index)
            .Select(x => x.app)
            .ToList();
    }

    public static string PayLink(string appId, PaymentTransferDto transfer) =>
        $"{PayUrl}?app={E(appId)}&ba={E($"{transfer.AccountNumber}@{transfer.BankCode}")}" +
        $"&am={transfer.AmountVnd.ToString(CultureInfo.InvariantCulture)}&tn={E(transfer.Content)}&bn={E(transfer.AccountName)}&url={E(transfer.ReturnUrl)}";

    private static string E(string value) => Uri.EscapeDataString(value);

    private static string Plain(string? text)
    {
        var plain = new StringBuilder();
        foreach (char c in (text ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char lower = char.ToLowerInvariant(c);
            if (lower == 'đ') plain.Append('d');
            else if (char.IsLetterOrDigit(lower)) plain.Append(lower);
        }

        return plain.ToString();
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString().Trim() : "";
}

public static class Vnd
{
    private static readonly CultureInfo Vietnam = CultureInfo.GetCultureInfo("vi-VN");

    public static string Format(long amount) => $"{amount.ToString("N0", Vietnam)} đ";
}
