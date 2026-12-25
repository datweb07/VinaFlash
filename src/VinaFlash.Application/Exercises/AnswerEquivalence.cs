using System.Text.RegularExpressions;

namespace VinaFlash.Application.Exercises;

/// <summary>
/// Đưa các cách viết cùng nghĩa về một dạng trước khi so: "I'm" và "I am", "ten" và "10", "mình" và "tôi".
/// Chỉ dùng để so sánh, không bao giờ hiện ra màn hình.
/// </summary>
public static partial class AnswerEquivalence
{
    private static readonly Dictionary<string, string> Irregular = new()
    {
        ["can't"] = "can not", ["cannot"] = "can not", ["won't"] = "will not", ["shan't"] = "shall not", ["let's"] = "let us",
        ["o'clock"] = "oclock", ["i'm"] = "i am"
    };

    // Chỉ những từ này đi với 's nghĩa là "is"; còn lại ("Nam's book") là sở hữu
    private static readonly HashSet<string> IsHosts =
        ["it", "he", "she", "that", "this", "there", "here", "what", "where", "who", "how", "when", "name"];

    private static readonly Dictionary<string, string> Words = new()
    {
        ["zero"] = "0", ["one"] = "1", ["two"] = "2", ["three"] = "3", ["four"] = "4", ["five"] = "5", ["six"] = "6", ["seven"] = "7",
        ["eight"] = "8", ["nine"] = "9", ["ten"] = "10", ["eleven"] = "11", ["twelve"] = "12", ["thirteen"] = "13", ["fourteen"] = "14",
        ["fifteen"] = "15", ["sixteen"] = "16", ["seventeen"] = "17", ["eighteen"] = "18", ["nineteen"] = "19", ["twenty"] = "20",
        ["thirty"] = "30", ["forty"] = "40", ["fifty"] = "50", ["sixty"] = "60", ["seventy"] = "70", ["eighty"] = "80", ["ninety"] = "90",
        ["một"] = "1", ["hai"] = "2", ["ba"] = "3", ["bốn"] = "4", ["năm"] = "5", ["sáu"] = "6", ["bảy"] = "7", ["tám"] = "8", ["chín"] = "9",
        ["mình"] = "tôi", ["tớ"] = "tôi"
    };

    [GeneratedRegex(@"[\p{L}\p{N}]+(?:'[\p{L}]+)?")]
    private static partial Regex WordRegex();

    public static string Canonical(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var words = WordRegex().Matches(text.Normalize().ToLowerInvariant().Replace('’', '\'').Replace('‘', '\''))
            .SelectMany(m => Expand(m.Value)).Select(w => Words.GetValueOrDefault(w, w)).ToList();
        for (int i = 0; i < words.Count; i++)
        {
            // "mười", "mười hai", "hai mươi lăm"
            if (words[i] is not ("mười" or "mươi")) continue;
            int tens = words[i] == "mươi" && i > 0 && Digit(words[i - 1]) is { } before ? before : words[i] == "mười" ? 1 : 0;
            if (tens == 0) continue;
            int ones = 0;
            if (i + 1 < words.Count && Ones(words[i + 1]) is { } unit)
            {
                ones = unit;
                words.RemoveAt(i + 1);
            }

            bool afterDigit = words[i] == "mươi";
            words[i] = (tens * 10 + ones).ToString();
            if (afterDigit) words.RemoveAt(--i);
        }

        for (int i = 0; i + 1 < words.Count; i++)
        {
            // "twenty five", "twenty-five"
            if (words[i] is not { Length: 2 } || words[i][1] != '0' || words[i] == "10" || Digit(words[i + 1]) is not { } ones) continue;
            words[i] = $"{words[i][0]}{ones}";
            words.RemoveAt(i + 1);
        }

        // "bố của tôi" và "bố tôi" như nhau; "là của tôi" thì chữ "của" mang nghĩa nên giữ lại
        for (int i = words.Count - 1; i > 0; i--)
        {
            if (words[i] == "của" && words[i - 1] != "là") words.RemoveAt(i);
        }

        return string.Join(' ', words);
    }

    private static int? Digit(string word) => word is { Length: 1 } && word[0] is >= '1' and <= '9' ? word[0] - '0' : null;
    private static int? Ones(string word) => word switch { "lăm" => 5, "mốt" => 1, "tư" => 4, _ => Digit(word) };

    private static IEnumerable<string> Expand(string word)
    {
        if (Irregular.TryGetValue(word, out var whole)) return whole.Split(' ');
        int at = word.IndexOf('\'');
        if (at < 0) return [word];
        string stem = word[..at], tail = word[(at + 1)..];
        if (tail == "t" && stem.EndsWith('n')) return [stem[..^1], "not"];
        return tail switch
        {
            "s" when IsHosts.Contains(stem) => [stem, "is"],
            "re" => [stem, "are"],
            "ll" => [stem, "will"],
            "ve" => [stem, "have"],
            // Dấu nháy còn lại là một phần của từ: giữ nguyên để không nhầm sở hữu cách với số nhiều
            _ => [stem, tail]
        };
    }
}
