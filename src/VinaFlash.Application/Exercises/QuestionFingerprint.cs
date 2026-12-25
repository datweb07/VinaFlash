using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VinaFlash.Application.Exercises;

/// <summary>Dấu vân tay nội dung một câu hỏi. Không phụ thuộc dấu cách và thứ tự trường, vì database có thể xếp lại JSON.</summary>
public static class QuestionFingerprint
{
    public static string Of(string prompt, string? explanation, string payloadJson)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        var text = new StringBuilder(prompt).Append('\n').Append(explanation).Append('\n');
        Flatten(doc.RootElement, text);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static void Flatten(JsonElement value, StringBuilder text)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                text.Append('{');
                foreach (var field in value.EnumerateObject().Where(f => f.Value.ValueKind != JsonValueKind.Null).OrderBy(f => f.Name, StringComparer.Ordinal))
                {
                    text.Append(field.Name).Append(':');
                    Flatten(field.Value, text);
                    text.Append(',');
                }

                text.Append('}');
                break;
            case JsonValueKind.Array:
                text.Append('[');
                foreach (var item in value.EnumerateArray())
                {
                    Flatten(item, text);
                    text.Append(',');
                }

                text.Append(']');
                break;
            case JsonValueKind.String:
                text.Append('s').Append(value.GetString());
                break;
            case JsonValueKind.Null:
                text.Append('n');
                break;
            default:
                text.Append(value.GetRawText());
                break;
        }
    }
}
