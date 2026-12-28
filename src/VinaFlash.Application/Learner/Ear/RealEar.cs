using VinaFlash.Application.Learner.Teach;

namespace VinaFlash.Application.Learner.Ear;

/// <param name="Fast">Cùng câu đó nhưng viết theo cách nói nối, để máy đọc ra giống ngoài đời.</param>
/// <param name="Note">Chỗ bị nuốt âm.</param>
public sealed record EarLine(string Id, string Clear, string Fast, string Meaning, IReadOnlyList<string> Others, string Note);

public enum EarLevel { Clear = 1, Normal, Linked, Accent, Noisy }

public sealed record EarScore(int Right = 0, int Total = 0);

/// <summary>Kết quả cộng dồn theo từng bậc, và những câu đã gặp.</summary>
public sealed record EarProgress(Dictionary<int, EarScore>? Levels = null, List<string>? Seen = null)
{
    private const int Enough = 3;

    public EarScore Of(EarLevel level) => Levels?.GetValueOrDefault((int)level) ?? new EarScore();

    public EarProgress After(EarLevel level, string line, bool right)
    {
        var old = Of(level);
        return new(new Dictionary<int, EarScore>(Levels ?? []) { [(int)level] = new(old.Right + (right ? 1 : 0), old.Total + 1) }, [.. (Seen ?? []).Where(s => s != line).TakeLast(39), line]);
    }

    /// <summary>Bậc cao nhất nghe đúng từ 7 phần 10 trở lên, sau ít nhất ba câu.</summary>
    public EarLevel? Best => Known.Where(l => Rate(l) >= 0.7).Select(l => (EarLevel?)l).LastOrDefault();

    /// <summary>Bậc nghe kém nhất, chỉ nói ra khi thật sự có bậc dưới 7 phần 10.</summary>
    public EarLevel? Worst => Known.Where(l => Rate(l) < 0.7).OrderBy(Rate).Select(l => (EarLevel?)l).FirstOrDefault();

    private IEnumerable<EarLevel> Known => Enum.GetValues<EarLevel>().Where(l => Of(l).Total >= Enough);
    private double Rate(EarLevel level) => (double)Of(level).Right / Of(level).Total;
}

/// <summary>Một lượt mười câu: đúng hai câu liền thì lên bậc, sai thì xuống một bậc.</summary>
public sealed class EarRound(IReadOnlyList<EarLevel> levels, EarLevel start)
{
    public const int Lines = 10, UpAfter = 2;
    private int _at = Math.Max(0, levels.ToList().FindLastIndex(l => l <= start)), _streak;

    public EarLevel Level => levels[_at];

    public void Answer(bool right)
    {
        _streak = right ? _streak + 1 : 0;
        if (!right) _at = Math.Max(0, _at - 1);
        else if (_streak >= UpAfter && _at < levels.Count - 1)
        {
            _at++;
            _streak = 0;
        }
    }
}

public static class RealEar
{
    public static readonly IReadOnlyList<EarLine> All = TeachContent.Rows("real-ear.txt", 6).Select(p => new EarLine(TeachContent.IdOf(p[0]), p[0], p[1], p[2], [p[3], p[4]], p[5])).ToList();

    /// <summary>Câu chưa gặp trước, rồi câu gặp lâu nhất.</summary>
    public static IReadOnlyList<EarLine> Pick(EarProgress progress, Random random) =>
        All.OrderBy(l => progress.Seen?.IndexOf(l.Id) ?? -1).ThenBy(_ => random.Next()).Take(EarRound.Lines).ToList();

    /// <summary>Tiếng quán cà phê tự tạo: tiếng rì rầm của nhiều người, tiếng ồn nền và vài tiếng cốc chạm. Tệp WAV 16 bit một kênh.</summary>
    public static byte[] CafeNoise(int seconds, int seed)
    {
        const int rate = 22050, voices = 7;
        var random = new Random(seed);
        var samples = new double[rate * seconds];
        double brown = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            brown = brown * 0.985 + (random.NextDouble() * 2 - 1) * 0.06;
            samples[i] = brown * 0.5;
        }

        for (int v = 0; v < voices; v++)
        {
            // Mỗi "người" là tiếng ồn qua hai bộ lọc cộng hưởng như khoang miệng, to nhỏ theo nhịp nói
            double pace = 2.5 + random.NextDouble() * 2.5, phase = random.NextDouble() * 6.28, pitch = 95 + random.NextDouble() * 130;
            var low = Resonator(400 + random.Next(350), 0.985);
            var high = Resonator(1100 + random.Next(900), 0.975);
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / rate, beat = Math.Max(0, Math.Sin(t * pace * 6.28 + phase) + 0.6 * Math.Sin(t * 0.7 + phase * 2));
                double source = (t * pitch % 1 - 0.5) + (random.NextDouble() - 0.5) * 0.4;
                samples[i] += (low(source) + 0.5 * high(source)) * beat * 0.012;
            }
        }

        for (int c = 0; c < seconds / 3; c++)
        {
            int at = random.Next(samples.Length - rate / 2);
            double tone = 2300 + random.Next(1800);
            for (int i = 0; i < rate / 3; i++) samples[at + i] += Math.Sin(i * tone * 6.28 / rate) * Math.Exp(-i / 700.0) * 0.12;
        }

        double peak = samples.Max(Math.Abs);
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (double s in samples) writer.Write((short)(s / peak * 26000));
        writer.Flush();
        return file.ToArray();

        static Func<double, double> Resonator(double hertz, double keep)
        {
            double a = 2 * keep * Math.Cos(6.2832 * hertz / rate), b = -keep * keep, y1 = 0, y2 = 0;
            return x =>
            {
                double y = x + a * y1 + b * y2;
                (y2, y1) = (y1, y);
                return y;
            };
        }
    }
}
