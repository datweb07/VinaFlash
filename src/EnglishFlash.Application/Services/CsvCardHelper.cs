using System.Text;
using EnglishFlash.Domain.Entities;

namespace EnglishFlash.Application.Services;

/// <summary>
/// Hỗ trợ Export và Import danh sách Card theo chuẩn CSV (RFC 4180),
/// xử lý đúng dấu phẩy, ngoặc kép và ký tự tiếng Việt (UTF-8).
/// </summary>
public static class CsvCardHelper
{
    public const string Header = "FrontText,BackText,Phonetic,ExampleSentence,Notes";

    public static string ExportToCsv(IEnumerable<Card> cards)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Header);

        foreach (var card in cards)
        {
            sb.Append(Escape(card.FrontText)).Append(',');
            sb.Append(Escape(card.BackText)).Append(',');
            sb.Append(Escape(card.Phonetic)).Append(',');
            sb.Append(Escape(card.ExampleSentence)).Append(',');
            sb.AppendLine(Escape(card.Notes));
        }

        return sb.ToString();
    }

    public static (IReadOnlyList<Card> Cards, IReadOnlyList<string> Errors) ParseFromCsv(
        string csvContent,
        Guid deckId,
        DateTime utcNow)
    {
        var cards = new List<Card>();
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(csvContent))
        {
            return (cards, errors);
        }

        var lines = SplitCsvLines(csvContent);
        int rowNumber = 0;

        foreach (var rawLine in lines)
        {
            rowNumber++;
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            var fields = ParseCsvLine(rawLine);

            // Bỏ qua dòng tiêu đề nếu khớp
            if (rowNumber == 1 &&
                fields.Count >= 2 &&
                string.Equals(fields[0].Trim(), "FrontText", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (fields.Count < 2)
            {
                errors.Add($"Dòng {rowNumber}: thiếu cột bắt buộc (cần tối thiểu FrontText, BackText).");
                continue;
            }

            var front = fields[0].Trim();
            var back = fields[1].Trim();

            if (string.IsNullOrWhiteSpace(front) || string.IsNullOrWhiteSpace(back))
            {
                errors.Add($"Dòng {rowNumber}: FrontText và BackText không được để trống.");
                continue;
            }

            if (front.Length > 200 || back.Length > 500)
            {
                errors.Add($"Dòng {rowNumber}: độ dài FrontText (≤200) hoặc BackText (≤500) vượt giới hạn.");
                continue;
            }

            cards.Add(new Card
            {
                DeckId = deckId,
                FrontText = front,
                BackText = back,
                Phonetic = GetOptional(fields, 2, 100),
                ExampleSentence = GetOptional(fields, 3, 500),
                Notes = GetOptional(fields, 4, 1000),
                CreatedAt = utcNow,
                UpdatedAt = utcNow
            });
        }

        return (cards, errors);
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        bool needsQuotes = value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        return needsQuotes ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static string? GetOptional(IReadOnlyList<string> fields, int index, int maxLength)
    {
        if (index >= fields.Count)
        {
            return null;
        }

        var value = fields[index].Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length > maxLength ? value[..maxLength] : value;
    }

    private static List<string> SplitCsvLines(string content)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
                current.Append(c);
            }
            else if ((c == '\r' || c == '\n') && !inQuotes)
            {
                if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                {
                    i++;
                }

                lines.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}
