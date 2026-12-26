using System.Globalization;

namespace VinaFlash.Application.Practice;

public enum SoundFamily { Vowel, Diphthong, Consonant }

/// <summary>Một âm tiếng Anh giọng Mỹ, đúng giọng mà máy đọc.</summary>
/// <param name="Symbol">Ký hiệu trong từ điển.</param>
/// <param name="Family">Nhóm âm.</param>
/// <param name="Word">Từ mẫu có âm này.</param>
/// <param name="Rival">Từ người Việt hay nghe lẫn với từ mẫu.</param>
/// <param name="Tip">Cách đặt miệng, viết cho người Việt.</param>
public sealed record SpeechSound(string Symbol, SoundFamily Family, string Word, string Rival, string Tip);

public static class SpeechSounds
{
    public static readonly IReadOnlyList<SpeechSound> All =
    [
        new("iː", SoundFamily.Vowel, "sheep", "ship", "Kéo dài, hai khóe môi căng ra như đang cười."),
        new("ɪ", SoundFamily.Vowel, "sit", "seat", "Ngắn và lỏng, miệng hé nhẹ, gần giữa i và ê."),
        new("e", SoundFamily.Vowel, "pen", "pan", "Giống e của tiếng Việt, miệng mở vừa, đọc gọn."),
        new("æ", SoundFamily.Vowel, "cat", "cut", "Miệng mở rộng sang ngang, giữa a và e."),
        new("ʌ", SoundFamily.Vowel, "cup", "cap", "Giống ă, ngắn và dứt khoát."),
        new("ə", SoundFamily.Vowel, "about", "abbot", "Giống ơ nhưng rất nhẹ và lướt nhanh, không bao giờ nhấn."),
        new("ɜː", SoundFamily.Vowel, "bird", "bed", "Đọc ơ kéo dài rồi cong lưỡi lên."),
        new("ɑː", SoundFamily.Vowel, "heart", "hat", "Mở miệng to, đọc a dài từ sâu trong họng."),
        new("ɔː", SoundFamily.Vowel, "short", "shot", "Tròn môi, đọc o kéo dài."),
        new("ʊ", SoundFamily.Vowel, "full", "fool", "Giống u nhưng ngắn, môi hơi tròn và thả lỏng."),
        new("uː", SoundFamily.Vowel, "pool", "pull", "Chu môi, đọc u kéo dài."),

        new("eɪ", SoundFamily.Diphthong, "late", "let", "Trượt từ ê sang i, đừng dừng ở ê."),
        new("aɪ", SoundFamily.Diphthong, "mine", "man", "Giống ai, âm a dài hơn âm i."),
        new("ɔɪ", SoundFamily.Diphthong, "boil", "ball", "Giống oi, bắt đầu với môi tròn."),
        new("aʊ", SoundFamily.Diphthong, "town", "tone", "Giống ao, cuối âm môi chu lại."),
        new("oʊ", SoundFamily.Diphthong, "boat", "bought", "Trượt từ ô sang u, môi tròn dần."),

        new("p", SoundFamily.Consonant, "pin", "bin", "Mím môi rồi bật mạnh hơi ra, đặt tay trước miệng sẽ thấy gió."),
        new("b", SoundFamily.Consonant, "bear", "pear", "Mím môi rồi bật, cổ họng rung."),
        new("t", SoundFamily.Consonant, "two", "do", "Đầu lưỡi chạm lợi trên rồi bật hơi, gần với th của tiếng Việt."),
        new("d", SoundFamily.Consonant, "day", "they", "Giống đ, đầu lưỡi chạm lợi trên."),
        new("k", SoundFamily.Consonant, "coat", "goat", "Giống kh nhưng chặn hẳn hơi rồi mới bật ra."),
        new("g", SoundFamily.Consonant, "bag", "back", "Giống g của gà, chặn hẳn hơi và rung cổ họng."),
        new("tʃ", SoundFamily.Consonant, "chair", "share", "Giống ch nhưng tròn môi và bật hơi mạnh."),
        new("dʒ", SoundFamily.Consonant, "jeep", "cheap", "Tròn môi, bật như ch nhưng cổ họng rung."),
        new("f", SoundFamily.Consonant, "fan", "van", "Răng trên chạm môi dưới, thổi hơi ra."),
        new("v", SoundFamily.Consonant, "vest", "west", "Răng trên chạm môi dưới, cổ họng rung."),
        new("θ", SoundFamily.Consonant, "think", "sink", "Đặt đầu lưỡi giữa hai hàm răng rồi thổi nhẹ."),
        new("ð", SoundFamily.Consonant, "they", "day", "Đặt đầu lưỡi giữa hai hàm răng, cổ họng rung."),
        new("s", SoundFamily.Consonant, "sea", "she", "Giống x, răng khép, hơi xì qua kẽ."),
        new("z", SoundFamily.Consonant, "zoo", "sue", "Như đọc x nhưng cổ họng rung, nghe như tiếng ong."),
        new("ʃ", SoundFamily.Consonant, "shoe", "sue", "Tròn môi, đẩy hơi ra như khi bảo ai đó im lặng."),
        new("ʒ", SoundFamily.Consonant, "measure", "major", "Tròn môi như khi bảo im lặng nhưng cổ họng rung."),
        new("m", SoundFamily.Consonant, "some", "sun", "Mím môi, cho hơi ra mũi. Ở cuối từ vẫn phải mím."),
        new("n", SoundFamily.Consonant, "thin", "thing", "Đầu lưỡi chạm lợi trên, hơi ra mũi."),
        new("ŋ", SoundFamily.Consonant, "sing", "sin", "Giống ng, cuống lưỡi nâng lên, không thêm g ở cuối."),
        new("l", SoundFamily.Consonant, "light", "right", "Đầu lưỡi chạm lợi trên, hơi thoát hai bên."),
        new("r", SoundFamily.Consonant, "road", "load", "Cong lưỡi nhưng không chạm đâu cả, môi hơi tròn."),
        new("h", SoundFamily.Consonant, "hat", "at", "Thở nhẹ ra như đang hà hơi."),
        new("w", SoundFamily.Consonant, "wine", "vine", "Chu tròn môi rồi mở nhanh ra, răng không chạm môi."),
        new("j", SoundFamily.Consonant, "year", "ear", "Bắt đầu như i rồi trượt nhanh sang âm sau.")
    ];
}

/// <summary>Một câu luyện tai: máy đọc một trong hai từ, người học chọn từ vừa nghe.</summary>
public sealed record SoundQuestion(SpeechSound Sound, IReadOnlyList<string> Options, int Answer)
{
    public string Spoken => Options[Answer];
}

/// <summary>Mỗi âm có từ 0 tới 3 vạch. Nghe đúng thì thêm một vạch, sai thì lùi một vạch.</summary>
public sealed class SoundProgress
{
    public const int Full = 3;

    private readonly Dictionary<string, int> _marks = [];

    public int Of(SpeechSound sound) => _marks.GetValueOrDefault(sound.Symbol);

    public int Mastered => SpeechSounds.All.Count(s => Of(s) == Full);

    public void Record(SpeechSound sound, bool correct) => _marks[sound.Symbol] = Math.Clamp(Of(sound) + (correct ? 1 : -1), 0, Full);

    public static SoundProgress Parse(string? saved)
    {
        var progress = new SoundProgress();
        var known = SpeechSounds.All.Select(s => s.Symbol).ToHashSet();
        foreach (string item in (saved ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = item.Split('=');
            // Dữ liệu cũ có thể mang âm đã bỏ hoặc bị hỏng: bỏ riêng mục đó, không mất cả bảng
            if (pair.Length == 2 && known.Contains(pair[0]) && int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out int marks))
            {
                progress._marks[pair[0]] = Math.Min(marks, Full);
            }
        }

        return progress;
    }

    public override string ToString() => string.Join(';', _marks.Where(m => m.Value > 0).Select(m => $"{m.Key}={m.Value}"));
}

public static class SoundQuiz
{
    public const int Length = 8;

    /// <summary>Âm còn ít vạch được hỏi trước; cùng số vạch thì xáo ngẫu nhiên.</summary>
    public static IReadOnlyList<SoundQuestion> Build(SoundProgress progress, Random random, int count = Length)
    {
        var pool = SpeechSounds.All.ToArray();
        random.Shuffle(pool);
        return [.. pool.OrderBy(progress.Of).Take(count).Select(sound =>
        {
            string[] options = random.Next(2) == 0 ? [sound.Word, sound.Rival] : [sound.Rival, sound.Word];
            return new SoundQuestion(sound, options, random.Next(2));
        })];
    }
}
