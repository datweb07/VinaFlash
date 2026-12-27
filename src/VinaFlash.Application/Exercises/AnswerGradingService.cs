using System.Text;
using System.Text.RegularExpressions;

namespace VinaFlash.Application.Exercises;

public enum AnswerGradeStatus
{
    Incorrect = 0,
    AlmostCorrect = 1,
    Correct = 2
}

public sealed record AnswerGradeResult(
    AnswerGradeStatus Status,
    string CanonicalAnswer,
    string FeedbackMessage,
    int EditDistance = 0)
{
    /// <summary>
    /// Cả Correct và AlmostCorrect đều được tính là đạt câu hỏi (AlmostCorrect sẽ kèm cảnh báo lỗi gõ nhẹ).
    /// </summary>
    public bool IsAccepted => Status is AnswerGradeStatus.Correct or AnswerGradeStatus.AlmostCorrect;
}

public interface IAnswerGradingService
{
    AnswerGradeResult GradeTextAnswer(string? userAnswer, IReadOnlyList<string> acceptedAnswers);
    AnswerGradeResult GradeErrorCorrection(string? userAnswer, ErrorCorrectionPayload payload);
    AnswerGradeResult GradeMultipleChoice(int selectedIndex, int correctIndex, IReadOnlyList<string> options);
    AnswerGradeResult GradeWordOrder(IReadOnlyList<string> userTokens, IReadOnlyList<string> correctTokens, IReadOnlyList<IReadOnlyList<string>>? alternatives = null);
    AnswerGradeResult GradeMatchPairs(IReadOnlyDictionary<string, string> userPairs, IReadOnlyList<MatchPairItem> expectedPairs);
    string Normalize(string? input);
    int ComputeLevenshteinDistance(string source, string target);
}

/// <summary>
/// Bộ chấm đáp án thông minh dùng chung giữa Mobile (offline) và Backend API.
/// Chuẩn hóa Unicode NFC (tiếng Việt), bỏ dấu câu thừa, hỗ trợ nhiều đáp án chấp nhận được
/// và dung sai lỗi gõ nhẹ (Levenshtein) cho chuỗi dài với trạng thái "AlmostCorrect".
/// </summary>
public sealed partial class AnswerGradingService : IAnswerGradingService
{
    [GeneratedRegex(@"[^\p{L}\p{N}\s]", RegexOptions.Compiled)]
    private static partial Regex PunctuationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex MultiSpaceRegex();

    public AnswerGradeResult GradeTextAnswer(string? userAnswer, IReadOnlyList<string> acceptedAnswers)
    {
        if (acceptedAnswers is null || acceptedAnswers.Count == 0)
        {
            throw new ArgumentException("Danh sách đáp án chấp nhận được không được rỗng.", nameof(acceptedAnswers));
        }

        var canonical = acceptedAnswers[0];
        var normalizedUser = Normalize(userAnswer);

        if (string.IsNullOrEmpty(normalizedUser))
        {
            return new AnswerGradeResult(
                AnswerGradeStatus.Incorrect,
                canonical,
                $"Bạn chưa nhập câu trả lời. Đáp án đúng: {canonical}");
        }

        int bestDistance = int.MaxValue;
        string bestMatch = canonical;

        foreach (var candidate in acceptedAnswers)
        {
            var normalizedCandidate = Normalize(candidate);
            if (normalizedUser == normalizedCandidate)
            {
                return new AnswerGradeResult(
                    AnswerGradeStatus.Correct,
                    candidate,
                    "Chính xác!");
            }

            int distance = ComputeLevenshteinDistance(normalizedUser, normalizedCandidate);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestMatch = candidate;
            }
        }

        // Không trùng từng chữ nhưng cùng một câu: "I'm" và "I am", "ten" và "10"
        string meaning = AnswerEquivalence.Canonical(userAnswer);
        if (acceptedAnswers.FirstOrDefault(a => AnswerEquivalence.Canonical(a) == meaning) is { } same)
        {
            return new AnswerGradeResult(AnswerGradeStatus.Correct, same, "Chính xác!");
        }

        var normalizedBest = Normalize(bestMatch);
        int maxTypoTolerance = normalizedBest.Length switch
        {
            >= 10 => 2,
            >= 5 => 1,
            _ => 0
        };

        if (maxTypoTolerance > 0 && bestDistance <= maxTypoTolerance)
        {
            return new AnswerGradeResult(
                AnswerGradeStatus.AlmostCorrect,
                bestMatch,
                $"Gần đúng! Chú ý lỗi chính tả nhỏ. Đáp án chuẩn: {bestMatch}",
                bestDistance);
        }

        // Sai gần thì cho xem cách nói gần nhất với câu đã gõ; sai hẳn thì cho xem đáp án chính
        if (bestDistance * 2 > normalizedBest.Length) bestMatch = canonical;
        return new AnswerGradeResult(
            AnswerGradeStatus.Incorrect,
            bestMatch,
            $"Chưa chính xác. Đáp án đúng: {bestMatch}",
            bestDistance);
    }

    /// <summary>
    /// Chấm câu sửa lỗi. Dung sai lỗi gõ chỉ áp cho phần còn lại của câu: "in Monday" cách "on Monday" đúng một chữ cái
    /// nhưng chính là lỗi cần sửa, nên từ được sửa phải đúng hoàn toàn.
    /// </summary>
    public AnswerGradeResult GradeErrorCorrection(string? userAnswer, ErrorCorrectionPayload payload)
    {
        var grade = GradeTextAnswer(userAnswer, payload.AcceptedCorrections);
        if (grade.Status == AnswerGradeStatus.AlmostCorrect)
        {
            var typed = Words(userAnswer);
            var before = Words(payload.IncorrectSentence);
            var after = Words(grade.CanonicalAnswer);
            bool stillWrong = typed.SequenceEqual(before)
                || after.Except(before).Except(typed).Any()
                || before.Except(after).Intersect(typed).Any();
            if (stillWrong) grade = grade with { Status = AnswerGradeStatus.Incorrect };
        }

        // Đáp án hiện ra luôn là cả câu, không phải mỗi từ được chấp nhận viết tắt
        return grade.Status == AnswerGradeStatus.Incorrect
            ? grade with { CanonicalAnswer = payload.AcceptedCorrections[0], FeedbackMessage = $"Chưa chính xác. Đáp án đúng: {payload.AcceptedCorrections[0]}" }
            : grade;

        string[] Words(string? text) => Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    public AnswerGradeResult GradeMultipleChoice(int selectedIndex, int correctIndex, IReadOnlyList<string> options)
    {
        var canonical = (correctIndex >= 0 && correctIndex < options.Count)
            ? options[correctIndex]
            : string.Empty;

        if (selectedIndex == correctIndex)
        {
            return new AnswerGradeResult(AnswerGradeStatus.Correct, canonical, "Chính xác!");
        }

        return new AnswerGradeResult(
            AnswerGradeStatus.Incorrect,
            canonical,
            $"Chưa chính xác. Đáp án đúng: {canonical}");
    }

    public AnswerGradeResult GradeWordOrder(IReadOnlyList<string> userTokens, IReadOnlyList<string> correctTokens, IReadOnlyList<IReadOnlyList<string>>? alternatives = null)
    {
        var canonical = string.Join(" ", correctTokens);
        var userSentence = string.Join(" ", userTokens ?? Array.Empty<string>());

        string typed = Normalize(userSentence);
        if (typed == Normalize(canonical) || alternatives?.Any(a => typed == Normalize(string.Join(' ', a))) == true)
        {
            return new AnswerGradeResult(AnswerGradeStatus.Correct, canonical, "Chính xác!");
        }

        return new AnswerGradeResult(
            AnswerGradeStatus.Incorrect,
            canonical,
            $"Thứ tự từ chưa đúng. Câu chuẩn: {canonical}");
    }

    public AnswerGradeResult GradeMatchPairs(
        IReadOnlyDictionary<string, string> userPairs,
        IReadOnlyList<MatchPairItem> expectedPairs)
    {
        var canonical = string.Join(" • ", expectedPairs.Select(p => $"{p.Left} = {p.Right}"));
        if (userPairs is null || userPairs.Count != expectedPairs.Count)
        {
            return new AnswerGradeResult(
                AnswerGradeStatus.Incorrect,
                canonical,
                "Bạn chưa ghép đủ hoặc ghép sai cặp từ.");
        }

        foreach (var pair in expectedPairs)
        {
            if (!userPairs.TryGetValue(pair.Left, out var matchedRight) ||
                Normalize(matchedRight) != Normalize(pair.Right))
            {
                return new AnswerGradeResult(
                    AnswerGradeStatus.Incorrect,
                    canonical,
                    $"Một số cặp từ chưa khớp. Đáp án: {canonical}");
            }
        }

        return new AnswerGradeResult(AnswerGradeStatus.Correct, canonical, "Tuyệt vời! Bạn đã ghép đúng tất cả các cặp.");
    }

    public string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        // Chuẩn hóa Unicode NFC để đồng bộ dấu tiếng Việt (tránh lệch giữa NFC và NFD)
        var nfc = input.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var withoutPunctuation = PunctuationRegex().Replace(nfc, " ");
        return MultiSpaceRegex().Replace(withoutPunctuation, " ").Trim();
    }

    public int ComputeLevenshteinDistance(string source, string target)
    {
        if (string.IsNullOrEmpty(source)) return target?.Length ?? 0;
        if (string.IsNullOrEmpty(target)) return source.Length;

        int n = source.Length;
        int m = target.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (int j = 0; j <= m; j++)
        {
            prev[j] = j;
        }

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = source[i - 1] == target[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
}
