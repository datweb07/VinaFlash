using System.Text.Json;
using System.Text.RegularExpressions;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Exercises;

/// <summary>
/// Soát một câu hỏi như một biên tập viên: viết hoa, dấu câu, lựa chọn trùng, gợi ý lộ đáp án, câu mẫu tự chấm sai…
/// Chạy trong test trên mọi nguồn nội dung và trong trang quản trị khi lưu bài.
/// </summary>
public static partial class ContentChecker
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly AnswerGradingService Grader = new();

    private static readonly HashSet<string> Proper = new(StringComparer.OrdinalIgnoreCase)
    {
        "I", "I'm", "I'll", "I've", "I'd", "Mr", "Mrs", "Ms", "Dr", "Miss",
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday",
        "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December",
        "Vietnam", "Vietnamese", "Viet", "Nam", "English", "England", "French", "France", "Chinese", "China", "Japanese", "Japan", "Korean", "Korea",
        "American", "America", "British", "Britain", "Australia", "Australian", "Singapore", "Thailand", "Thai", "London", "Paris", "Tokyo",
        "Hanoi", "Hue", "Saigon", "Da", "Nang", "Ho", "Chi", "Minh", "City", "Ha", "Noi", "Dalat", "Tet",
        "Lan", "Mai", "Hoa", "Linh", "Tom", "Anna", "John", "Mary", "Nga", "Huong", "Tuan", "Hung"
    };

    [GeneratedRegex(@"\s{2,}|\s[,.!?;:](?!\.)|^\s|\s$|[,;]{2,}|\?\?|!!")]
    private static partial Regex SpacingRegex();

    [GeneratedRegex(@"[\p{L}\p{N}'’]+")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"^(?:Câu đúng|Câu mẫu|Đáp án): (.+)$")]
    private static partial Regex ModelSentenceRegex();

    /// <summary>Danh sách điều cần sửa, viết cho người soạn bài đọc; trống là đạt.</summary>
    public static IReadOnlyList<string> Check(ExerciseType type, string prompt, string? explanation, string payloadJson)
    {
        var (valid, error) = ExercisePayloadValidator.Validate(type, payloadJson);
        if (!valid) return [error ?? "Dữ liệu câu hỏi không hợp lệ."];

        var issues = new List<string>();
        Tidy(prompt, "Lời yêu cầu", issues);
        Tidy(explanation, "Giải thích", issues);
        using (var doc = JsonDocument.Parse(payloadJson)) TidyAll(doc.RootElement, issues);

        T Read<T>() => JsonSerializer.Deserialize<T>(payloadJson, Json)!;
        switch (type)
        {
            case ExerciseType.MultipleChoice:
                var choice = Read<MultipleChoicePayload>();
                Options(choice.Options, issues);
                RevealsInPrompt(prompt, choice.Options, choice.CorrectIndex, issues);
                break;
            case ExerciseType.ListenChoose:
                var listen = Read<ListenChoosePayload>();
                Options(listen.Options, issues);
                break;
            case ExerciseType.FillBlank:
                FillBlank(Read<FillBlankPayload>(), issues);
                break;
            case ExerciseType.WordOrder:
                WordOrder(Read<WordOrderPayload>(), explanation, issues);
                break;
            case ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn:
                var translate = Read<TranslatePayload>();
                Answers(translate.AcceptedAnswers, issues);
                Model(explanation, translate.AcceptedAnswers, issues);
                if (translate.Hint is { Length: > 0 } hint && translate.AcceptedAnswers.Any(a => Same(a, hint))) issues.Add("Gợi ý trùng với đáp án.");
                break;
            case ExerciseType.ListenAndType:
                var type2 = Read<ListenAndTypePayload>();
                if (Grader.GradeTextAnswer(type2.TtsText, type2.AcceptedAnswers).Status != AnswerGradeStatus.Correct) issues.Add("Gõ đúng câu loa đọc mà không được tính đúng.");
                break;
            case ExerciseType.ErrorCorrection:
                var fix = Read<ErrorCorrectionPayload>();
                if (!fix.IncorrectSentence.Contains(fix.WrongSegment, StringComparison.OrdinalIgnoreCase)) issues.Add($"Phần sai \"{fix.WrongSegment}\" không có trong câu.");
                if (Grader.GradeErrorCorrection(fix.IncorrectSentence, fix).IsAccepted) issues.Add("Chép lại câu sai vẫn được tính đúng.");
                break;
            case ExerciseType.GuidedTranslation:
                var guided = Read<GuidedTranslationPayload>();
                string all = " " + string.Join(" | ", guided.AcceptedAnswers.Select(AnswerEquivalence.Canonical)) + " ";
                foreach (string word in guided.HintWordsEn.Where(w => !all.Contains(AnswerEquivalence.Canonical(w)))) issues.Add($"Từ gợi ý \"{word}\" không dùng tới trong đáp án.");
                break;
            case ExerciseType.MatchPairs:
                var pairs = Read<MatchPairsPayload>().Pairs;
                Distinct(pairs.Select(p => p.Left), "Cột trái", issues);
                Distinct(pairs.Select(p => p.Right), "Cột phải", issues);
                break;
        }

        return issues;
    }

    private static void FillBlank(FillBlankPayload p, List<string> issues)
    {
        var sentence = BlankSentence.Parse(p.SentenceWithBlank);
        foreach (string answer in p.AcceptedAnswers)
        {
            if (sentence.BlankCount > 1 && BlankSentence.Split(answer).Length != sentence.BlankCount)
                issues.Add($"Câu có {sentence.BlankCount} chỗ trống nhưng đáp án \"{answer}\" không đủ từ (viết cách nhau bằng dấu phẩy).");
        }

        if (p.Hint is { Length: > 0 } hint && p.AcceptedAnswers.Any(a => Words(hint).Contains(a.ToLowerInvariant()))) issues.Add("Gợi ý chứa luôn đáp án.");
        if (p.Choices is not { Count: > 0 } choices) return;

        Distinct(choices, "Lựa chọn", issues);
        if (sentence.BlankCount == 1)
        {
            int right = choices.Count(c => p.AcceptedAnswers.Any(a => Same(a, c)));
            if (right == 0) issues.Add("Đáp án không nằm trong các lựa chọn.");
            if (right > 1) issues.Add("Có hơn một lựa chọn cùng đúng.");
            foreach (string choice in choices.Where(c => !sentence.StartsSentence(0) && char.IsUpper(c[0]) && !IsProper(c)))
                issues.Add($"\"{choice}\" nằm giữa câu nên không viết hoa.");
            foreach (string choice in choices.Where(IsMissingCapital)) issues.Add($"\"{choice}\" là tên riêng nên phải viết hoa.");
        }
        else
        {
            foreach (string word in p.AcceptedAnswers.SelectMany(BlankSentence.Split).Where(w => !choices.Any(c => Same(c, w))))
                issues.Add($"Đáp án \"{word}\" không nằm trong các lựa chọn.");
        }
    }

    private static void WordOrder(WordOrderPayload p, string? explanation, List<string> issues)
    {
        var tokens = p.CorrectTokens;
        if (!char.IsUpper(tokens[0][0]) && !char.IsDigit(tokens[0][0])) issues.Add("Từ đầu câu phải viết hoa.");
        for (int i = 1; i < tokens.Count; i++)
        {
            bool starts = tokens[i - 1][^1] is '.' or '!' or '?' && !IsProper(tokens[i - 1].TrimEnd('.'));
            if (!starts && char.IsUpper(tokens[i][0]) && !IsProper(tokens[i])) issues.Add($"\"{tokens[i]}\" nằm giữa câu nên không viết hoa.");
            if (IsMissingCapital(tokens[i])) issues.Add($"\"{tokens[i]}\" là tên riêng nên phải viết hoa.");
        }

        foreach (string extra in p.DistractorTokens ?? [])
        {
            if (tokens.Any(t => Same(t, extra))) issues.Add($"Từ nhiễu \"{extra}\" trùng với một từ trong câu.");
            if (char.IsUpper(extra[0]) && !IsProper(extra)) issues.Add($"Từ nhiễu \"{extra}\" không viết hoa.");
        }

        foreach (var other in p.AlternativeOrders ?? [])
            if (!other.Select(t => t.ToLowerInvariant()).Order().SequenceEqual(tokens.Select(t => t.ToLowerInvariant()).Order())) issues.Add("Thứ tự thay thế không dùng đúng các từ của câu.");
        Model(explanation, [string.Join(' ', tokens)], issues);
    }

    private static void Options(IReadOnlyList<string> options, List<string> issues)
    {
        Distinct(options, "Lựa chọn", issues);
        var loose = options.Where(o => !IsProper(Words(o).FirstOrDefault() ?? "") && char.IsLetter(o[0])).ToList();
        if (loose.Any(o => char.IsUpper(o[0])) && loose.Any(o => char.IsLower(o[0]))) issues.Add("Các lựa chọn viết hoa không thống nhất.");
        bool Ends(string o) => o[^1] is '.' or '!' or '?';
        if (options.Any(Ends) && options.Any(o => !Ends(o))) issues.Add("Lựa chọn có câu có dấu chấm, có câu không.");
    }

    private static void RevealsInPrompt(string prompt, IReadOnlyList<string> options, int correct, List<string> issues)
    {
        var words = Words(prompt);
        if (words.Count == 0 || !Words(options[correct]).All(words.Contains)) return;
        // Lời yêu cầu nhắc cả lựa chọn sai thì đó là đề bài, không phải lộ đáp án
        if (!options.Where((_, i) => i != correct).Any(o => Words(o).All(words.Contains))) issues.Add("Lời yêu cầu chứa luôn đáp án.");
    }

    private static void Answers(IReadOnlyList<string> answers, List<string> issues) =>
        Distinct(answers.Select(a => Grader.Normalize(a)), "Đáp án", issues);

    private static void Model(string? explanation, IReadOnlyList<string> answers, List<string> issues)
    {
        if (explanation is null || ModelSentenceRegex().Match(explanation) is not { Success: true } m) return;
        if (Grader.GradeTextAnswer(m.Groups[1].Value, answers).Status != AnswerGradeStatus.Correct) issues.Add("Câu mẫu trong giải thích khác đáp án.");
    }

    private static void Distinct(IEnumerable<string> values, string what, List<string> issues)
    {
        foreach (var twice in values.GroupBy(v => v.Trim().ToLowerInvariant()).Where(g => g.Count() > 1)) issues.Add($"{what} trùng nhau: \"{twice.Key}\".");
    }

    private static void TidyAll(JsonElement value, List<string> issues)
    {
        if (value.ValueKind == JsonValueKind.String) Tidy(value.GetString(), "Nội dung", issues);
        else if (value.ValueKind == JsonValueKind.Array) foreach (var item in value.EnumerateArray()) TidyAll(item, issues);
        else if (value.ValueKind == JsonValueKind.Object) foreach (var item in value.EnumerateObject()) TidyAll(item.Value, issues);
    }

    private static void Tidy(string? text, string where, List<string> issues)
    {
        if (!string.IsNullOrEmpty(text) && SpacingRegex().IsMatch(text)) issues.Add($"{where} thừa dấu cách hoặc dấu câu: \"{text}\".");
    }

    private static bool Same(string a, string b) => Grader.Normalize(a) == Grader.Normalize(b);
    private static List<string> Words(string text) => WordRegex().Matches(text.ToLowerInvariant()).Select(m => m.Value).ToList();
    private static bool IsProper(string text) => Proper.Contains(text.Split(' ')[0].TrimEnd('.', ',', '!', '?')) || text.Length > 1 && text.All(c => !char.IsLower(c));

    // "may", "march" và vài tên trùng từ thường nên không ép viết hoa
    private static bool IsMissingCapital(string text) =>
        char.IsLower(text[0]) && Proper.Contains(text) && text is not ("may" or "march" or "miss" or "city" or "da" or "ha" or "ho" or "chi" or "hue" or "china");
}
