using System.Text;
using System.Text.RegularExpressions;
using VinaFlash.Application.Exercises;

namespace VinaFlash.Application.Speaking;

/// <summary>
/// Bộ chấm điểm phát âm dùng chung ở tầng Application (0 dependency nền tảng).
/// Chuẩn hóa văn bản, chuẩn hóa viết tắt tiếng Anh (I'm -> I am), căn hàng từ bằng quy hoạch động (DP)
/// kết hợp khoảng cách Levenshtein từng từ để tô màu Đúng / Gần đúng / Sai / Thiếu chính xác.
/// </summary>
public static partial class PronunciationScorer
{
    private static readonly Dictionary<string, string> EnglishContractions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["i'm"] = "i am",
        ["you're"] = "you are",
        ["he's"] = "he is",
        ["she's"] = "she is",
        ["it's"] = "it is",
        ["we're"] = "we are",
        ["they're"] = "they are",
        ["i've"] = "i have",
        ["you've"] = "you have",
        ["we've"] = "we have",
        ["they've"] = "they have",
        ["i'll"] = "i will",
        ["you'll"] = "you will",
        ["don't"] = "do not",
        ["doesn't"] = "does not",
        ["didn't"] = "did not",
        ["can't"] = "cannot",
        ["won't"] = "will not",
        ["isn't"] = "is not",
        ["aren't"] = "are not",
        ["wasn't"] = "was not",
        ["weren't"] = "were not",
        ["haven't"] = "have not",
        ["hasn't"] = "has not",
        ["let's"] = "let us",
        ["what's"] = "what is",
        ["that's"] = "that is",
        ["there's"] = "there is"
    };

    [GeneratedRegex(@"[^\p{L}\p{N}'\s]", RegexOptions.Compiled)]
    private static partial Regex NonWordPunctuationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex MultiSpaceRegex();

    public static PronunciationAssessmentResult Score(
        string targetSentence,
        string? recognizedTranscript,
        IReadOnlyList<string>? acceptedVariants = null,
        double passThreshold = 70.0,
        string providerName = "LocalLevenshtein")
    {
        var candidates = new List<string> { targetSentence };
        if (acceptedVariants is not null)
        {
            foreach (var v in acceptedVariants)
            {
                if (!string.IsNullOrWhiteSpace(v))
                {
                    candidates.Add(v);
                }
            }
        }

        PronunciationAssessmentResult? best = null;
        foreach (var candidate in candidates)
        {
            var current = ScoreSingleCandidate(candidate, recognizedTranscript ?? string.Empty, passThreshold, providerName);
            if (best is null || current.OverallScorePercent > best.OverallScorePercent)
            {
                best = current;
            }
        }

        return best ?? ScoreSingleCandidate(targetSentence, recognizedTranscript ?? string.Empty, passThreshold, providerName);
    }

    private static PronunciationAssessmentResult ScoreSingleCandidate(
        string targetSentence,
        string recognizedTranscript,
        double passThreshold,
        string providerName)
    {
        var displayTargetWords = ExtractDisplayWords(targetSentence);
        var normalizedTargetWords = NormalizeAndExpandWords(targetSentence);
        var normalizedSpokenWords = NormalizeAndExpandWords(recognizedTranscript);

        if (normalizedTargetWords.Count == 0)
        {
            return new PronunciationAssessmentResult(
                0, false, recognizedTranscript, targetSentence,
                Array.Empty<WordPronunciationScore>(),
                "Câu mẫu không hợp lệ.", providerName);
        }

        if (normalizedSpokenWords.Count == 0)
        {
            var missingWords = displayTargetWords
                .Select(w => new WordPronunciationScore(w, null, WordMatchStatus.Missing, 0))
                .ToList();

            return new PronunciationAssessmentResult(
                0, false, string.Empty, targetSentence, missingWords,
                "Chưa nghe rõ giọng nói của bạn. Hãy thử nói to và rõ hơn nhé!", providerName);
        }

        // Căn hàng từ bằng quy hoạch động (Needleman-Wunsch đơn giản hóa) để không bị lệch toàn bộ câu khi thiếu/thừa 1 từ
        var alignment = AlignWords(normalizedTargetWords, normalizedSpokenWords);

        // Ánh xạ ngược về danh sách từ hiển thị (nếu có contraction mở rộng thì dùng normalizedTargetWords)
        bool useDisplayWords = displayTargetWords.Count == normalizedTargetWords.Count;
        var wordScores = new List<WordPronunciationScore>(normalizedTargetWords.Count);
        double weightedSum = 0;

        for (int i = 0; i < normalizedTargetWords.Count; i++)
        {
            string targetWord = normalizedTargetWords[i];
            string displayWord = useDisplayWords ? displayTargetWords[i] : targetWord;
            string? spokenWord = alignment[i];

            if (string.IsNullOrEmpty(spokenWord))
            {
                wordScores.Add(new WordPronunciationScore(displayWord, null, WordMatchStatus.Missing, 0));
                continue;
            }

            double similarity = ComputeWordSimilarity(targetWord, spokenWord);
            int editDist = ComputeLevenshtein(targetWord, spokenWord);

            WordMatchStatus status;
            if (similarity >= 0.90 || string.Equals(targetWord, spokenWord, StringComparison.Ordinal))
            {
                status = WordMatchStatus.Correct;
                weightedSum += 1.0;
            }
            else if (similarity >= 0.60 || (targetWord.Length >= 4 && editDist <= 1))
            {
                status = WordMatchStatus.AlmostCorrect;
                weightedSum += 0.65;
            }
            else
            {
                status = WordMatchStatus.Incorrect;
            }

            wordScores.Add(new WordPronunciationScore(
                displayWord,
                spokenWord,
                status,
                Math.Round(similarity * 100.0, 1)));
        }

        double overall = Math.Round((weightedSum / normalizedTargetWords.Count) * 100.0, 1);
        bool isPassed = overall >= passThreshold;

        string feedback = overall switch
        {
            >= 92 => "Phát âm rất tự nhiên và rõ ràng!",
            >= 75 => "Tốt lắm! Chỉ còn một vài từ nhỏ cần chú ý thêm.",
            >= 50 => "Khá ổn! Hãy nghe lại giọng mẫu và thử đọc chậm, rõ từng từ.",
            _ => "Chưa khớp nhiều với câu mẫu. Hãy nghe lại giọng mẫu rồi thử lại nhé!"
        };

        return new PronunciationAssessmentResult(
            OverallScorePercent: overall,
            IsPassed: isPassed,
            RecognizedText: recognizedTranscript.Trim(),
            TargetSentence: targetSentence,
            Words: wordScores,
            FeedbackMessage: feedback,
            ProviderName: providerName);
    }

    public static IReadOnlyList<string> NormalizeAndExpandWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        string cleaned = NonWordPunctuationRegex()
            .Replace(text.Normalize(NormalizationForm.FormC).Replace('’', '\'').ToLowerInvariant(), " ");
        cleaned = MultiSpaceRegex().Replace(cleaned, " ").Trim();

        if (string.IsNullOrEmpty(cleaned))
        {
            return Array.Empty<string>();
        }

        var tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var expanded = new List<string>(tokens.Length + 2);

        foreach (var rawToken in tokens)
        {
            string token = rawToken.Trim('\'');
            if (string.IsNullOrEmpty(token)) continue;

            if (EnglishContractions.TryGetValue(token, out var expandedPhrase))
            {
                expanded.AddRange(expandedPhrase.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            else
            {
                expanded.Add(token.Replace("'", string.Empty));
            }
        }

        return expanded;
    }

    private static List<string> ExtractDisplayWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<string>();
        }

        return MultiSpaceRegex()
            .Replace(text.Trim(), " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim(',', '.', '!', '?', ';', ':', '"', '“', '”', '(', ')'))
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .ToList();
    }

    /// <summary>
    /// Căn hàng danh sách từ spoken vào target sao cho tổng độ tương đồng lớn nhất.
    /// Trả về mảng độ dài target.Count: phần tử thứ i là từ spoken khớp nhất (hoặc null nếu bị đọc thiếu).
    /// </summary>
    private static string?[] AlignWords(IReadOnlyList<string> target, IReadOnlyList<string> spoken)
    {
        int n = target.Count;
        int m = spoken.Count;
        const double gapPenalty = -0.25;

        var dp = new double[n + 1, m + 1];
        var back = new byte[n + 1, m + 1]; // 1 = diag (match), 2 = up (target missing), 3 = left (spoken extra)

        for (int i = 1; i <= n; i++)
        {
            dp[i, 0] = i * gapPenalty;
            back[i, 0] = 2;
        }

        for (int j = 1; j <= m; j++)
        {
            dp[0, j] = j * gapPenalty;
            back[0, j] = 3;
        }

        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= m; j++)
            {
                double sim = ComputeWordSimilarity(target[i - 1], spoken[j - 1]);
                double matchScore = dp[i - 1, j - 1] + (sim >= 0.4 ? sim : -0.4);
                double skipTarget = dp[i - 1, j] + gapPenalty;
                double skipSpoken = dp[i, j - 1] + gapPenalty;

                if (matchScore >= skipTarget && matchScore >= skipSpoken)
                {
                    dp[i, j] = matchScore;
                    back[i, j] = 1;
                }
                else if (skipTarget >= skipSpoken)
                {
                    dp[i, j] = skipTarget;
                    back[i, j] = 2;
                }
                else
                {
                    dp[i, j] = skipSpoken;
                    back[i, j] = 3;
                }
            }
        }

        var result = new string?[n];
        int ti = n, sj = m;
        while (ti > 0 || sj > 0)
        {
            byte move = back[ti, sj];
            if (move == 1 && ti > 0 && sj > 0)
            {
                result[ti - 1] = spoken[sj - 1];
                ti--;
                sj--;
            }
            else if (move == 2 && ti > 0)
            {
                result[ti - 1] = null;
                ti--;
            }
            else if (sj > 0)
            {
                sj--;
            }
            else
            {
                break;
            }
        }

        return result;
    }

    public static double ComputeWordSimilarity(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.Ordinal)) return 1.0;
        int maxLen = Math.Max(a.Length, b.Length);
        if (maxLen == 0) return 1.0;
        int dist = ComputeLevenshtein(a, b);
        return Math.Max(0.0, 1.0 - ((double)dist / maxLen));
    }

    private static int ComputeLevenshtein(string source, string target)
    {
        int n = source.Length;
        int m = target.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = source[i - 1] == target[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
}

/// <summary>
/// Bộ chấm phát âm cục bộ mặc định (Phương án a: miễn phí, chạy offline, không gửi ghi âm ra ngoài).
/// </summary>
public sealed class LocalPronunciationAssessor : IPronunciationAssessor
{
    public string ProviderName => "LocalLevenshtein";

    public Task<PronunciationAssessmentResult> AssessAsync(
        string targetSentence,
        string recognizedTranscript,
        IReadOnlyList<string>? acceptedVariants = null,
        double passThreshold = 70.0,
        ReadOnlyMemory<byte> audioBytes = default,
        CancellationToken ct = default)
    {
        var result = PronunciationScorer.Score(
            targetSentence,
            recognizedTranscript,
            acceptedVariants,
            passThreshold,
            ProviderName);
        return Task.FromResult(result);
    }
}
