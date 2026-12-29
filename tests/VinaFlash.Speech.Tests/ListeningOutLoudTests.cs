using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using VinaFlash.Application.Learner.Heard;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Platforms.Windows.Speech;
using Windows.Media.SpeechSynthesis;
using Xunit.Abstractions;

namespace VinaFlash.Mobile.Platforms.Windows.Speech
{
    /// <summary>Bộ nghe chỉ cần biết tần số của micro; phần còn lại của micro không thử ở đây.</summary>
    internal static class Microphone
    {
        public const int Rate = 16000;
    }
}

namespace VinaFlash.Speech.Tests
{
    /// <summary>
    /// Câu bốc ngẫu nhiên từ khóa học, đọc bằng giọng máy, đi qua đúng bộ nghe, luật tự dừng và cách chấm của app.
    /// Không qua micro: micro thật xem docs/windows-170/BAO_CAO.md.
    /// </summary>
    public class ListeningOutLoudTests(ITestOutputHelper output)
    {
        private const int Frame = 480;
        private static readonly string[] Course = Regex
            .Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "course.json")), "\"targetSentence\":\\s*(\"(?:[^\"\\\\]|\\\\.)*\")")
            .Select(m => JsonSerializer.Deserialize<string>(m.Groups[1].Value)!).Distinct().ToArray();
        // Giữ thẳng đối tượng giọng: tra lại theo tên từ nhiều luồng thì có lúc Windows không trả về giọng đó
        private static readonly VoiceInformation[] English = [.. SpeechSynthesizer.AllVoices.Where(v => v.Language.StartsWith("en"))];

        private sealed record Case(string Target, string Heard, double Sure, ListenEnd End, PronunciationAssessmentResult Score);

        [Fact]
        public Task RightSentence_Passes() => Expect(20, 0.9, passes: true, async (s, r) => (s, await Say(s, r)));

        [Fact]
        public Task AnotherSentence_Fails() => Expect(20, 0.95, passes: false, async (s, r) => (s, await Say(Pick(r, not: s), r)));

        [Fact]
        public Task Silence_Fails() => Expect(3, 1, passes: false, (s, _) => Task.FromResult((s, new short[16000])));

        [Fact]
        public Task LoudNoise_Fails() => Expect(5, 1, passes: false, (s, r) => Task.FromResult((s, Noise(new short[16000 * 5], 4000, r))));

        [Fact]
        public Task QuietVoice_Passes() => Expect(12, 0.9, passes: true, async (s, r) => (s, Louder(await Say(s, r), 0.05)));

        [Fact]
        public Task FastVoice_MostlyPasses() => Expect(12, 0.8, passes: true, async (s, r) => (s, await Say(s, r, rate: 1.5)));

        [Fact]
        public Task VoiceInANoisyRoom_MostlyPasses() => Expect(24, 0.75, passes: true, async (s, r) => (s, Noise(Louder(await Say(s, r), 0.5), 900, r)));

        /// <summary>Đọc nửa câu thì phải chỉ ra từ còn thiếu. Câu ngắn thiếu một từ vẫn có thể qua, vì ngưỡng đạt chung là 70%.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public Task HalfASentence_ReportsMissingWords(bool first) =>
            Expect(12, 1, passes: false, async (s, r) => (s, Half(await Say(s, r), first)), a => a.Words.All(w => w.Status == WordMatchStatus.Correct));

        /// <summary>
        /// Lỗi ngữ pháp người Việt hay mắc: máy phải viết ra đúng chữ đã nói chứ không tự sửa.
        /// Thiếu âm cuối trong câu quá quen thì máy vẫn tự đoán ("nai to me you" thành "nice to meet you"): ghi trong docs/windows-170/BAO_CAO.md.
        /// </summary>
        [Theory]
        [InlineData("I went to school yesterday.", "I go to school yesterday.", "went")]
        [InlineData("She likes coffee.", "She like coffee.", "likes")]
        public async Task VietnameseMistake_IsPointedOut(string target, string said, string wrong)
        {
            var heard = await Listen(target, await Say(said, new Random(1)));
            output.WriteLine($"[{target}] đọc thành [{said}] -> [{heard.Heard}] {heard.Score.OverallScorePercent}%");
            heard.Heard.Split(' ').Should().NotContain(wrong.ToLowerInvariant());
            heard.Score.OverallScorePercent.Should().BeLessThan(100);
        }

        /// <summary>Hai từ khác nhau đúng một âm: nói từ nào phải ra từ đó.</summary>
        [Fact]
        public async Task HeardAs_TellsTheWordsApart()
        {
            int right = 0, total = 0, praisedWrong = 0;
            foreach (var set in HeardAs.Sets)
                foreach (var word in set.Words)
                {
                    var heard = await Listen("x", await Say(HeardAs.Carrier(word.Word), new Random(1), voice: English[0]), HeardAs.Choices(set));
                    total++;
                    if (HeardAs.Judge(set, word, [heard.Heard]).Result == HeardResult.Right) right++;
                    else output.WriteLine($"{set.Id}: {word.Word} -> {heard.Heard}");
                    if (set.Words.Any(w => w != word && !w.Is(word.Word) && HeardAs.Judge(set, w, [heard.Heard]).Result == HeardResult.Right && HeardAs.Judge(set, word, [heard.Heard]).Result == HeardResult.Right)) praisedWrong++;
                }

            output.WriteLine($"đúng {right}/{total}");
            praisedWrong.Should().Be(0);
            ((double)right / total).Should().BeGreaterThan(0.75);
        }

        private async Task Expect(int count, double atLeast, bool passes, Func<string, Random, Task<(string Target, short[] Sound)>> make, Func<PronunciationAssessmentResult, bool>? passed = null)
        {
            passed ??= a => a.IsPassed;
            int seed = Environment.TickCount;
            var got = new ConcurrentBag<Case>();
            var picked = Course.OrderBy(_ => Random.Shared.Next()).Take(count).ToArray();
            await Parallel.ForEachAsync(picked, new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (sentence, _) =>
            {
                var (target, sound) = await make(sentence, new Random(seed ^ sentence.GetHashCode()));
                got.Add(await Listen(target, sound));
            });
            foreach (var c in got.Where(c => passed(c.Score) != passes)) output.WriteLine($"[{c.Target}] -> [{c.Heard}] {c.Score.OverallScorePercent}% chắc {c.Sure:0.00} {c.End}");
            double good = got.Count(c => passed(c.Score) == passes) / (double)got.Count;
            output.WriteLine($"{good:P0} trên {got.Count} câu, {English.Length} giọng");
            good.Should().BeGreaterThanOrEqualTo(atLeast);
        }

        private static async Task<Case> Listen(string target, short[] sound, IReadOnlyList<string>? choices = null)
        {
            VoskEars.Installed.Should().BeTrue("phải dựng app Windows một lần để có mô hình trong src/VinaFlash.Mobile/obj/speech");
            using var turn = await VoskEars.ListenAsync(choices);
            var ends = new SpeechEndpointer(TimeSpan.FromSeconds(12));
            var end = ListenEnd.None;
            var room = new Random(3);
            for (int at = -16000 / 2; end == ListenEnd.None; at += Frame)
            {
                var frame = new short[Frame];
                for (int i = 0; i < Frame; i++) frame[i] = (short)((at + i >= 0 && at + i < sound.Length ? sound[at + i] : 0) / 2 + room.Next(-20, 21));
                turn.Hear(frame);
                end = ends.Push(frame, TimeSpan.FromMilliseconds(30), turn.WordsSoFar);
            }

            var heard = turn.Finish();
            return new Case(target, heard.Text, heard.Sure, end, PronunciationScorer.Score(target, heard.Text));
        }

        private static string Pick(Random r, string not)
        {
            string other;
            do other = Course[r.Next(Course.Length)]; while (other == not);
            return other;
        }

        private static short[] Louder(short[] sound, double by) => sound.Select(s => (short)(s * by)).ToArray();

        private static short[] Noise(short[] sound, double size, Random r) => sound.Select(s => (short)Math.Clamp(s + (r.NextDouble() * 2 - 1) * size, short.MinValue, short.MaxValue)).ToArray();

        /// <summary>Giọng máy có đoạn im ở hai đầu, phải bỏ đi rồi mới cắt đôi.</summary>
        private static short[] Half(short[] sound, bool first)
        {
            int from = Array.FindIndex(sound, s => Math.Abs((int)s) > 500), to = Array.FindLastIndex(sound, s => Math.Abs((int)s) > 500) + 1, middle = (from + to) / 2;
            return first ? sound[from..middle] : sound[middle..to];
        }

        private static async Task<short[]> Say(string text, Random r, double rate = 1, VoiceInformation? voice = null)
        {
            using var speaker = new SpeechSynthesizer { Voice = voice ?? English[r.Next(English.Length)] };
            speaker.Options.SpeakingRate = rate;
            using var stream = await speaker.SynthesizeTextToStreamAsync(text);
            using var copy = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(copy);
            byte[] wav = copy.ToArray();
            int source = BitConverter.ToInt32(wav, 24), data = wav.AsSpan().IndexOf("data"u8) + 8;
            BitConverter.ToInt16(wav, 22).Should().Be(1, "giọng Windows luôn đọc một kênh");
            double step = source / 16000.0;
            int samples = (wav.Length - data) / 2;
            var sound = new short[(int)((samples - 1) / step)];
            for (int i = 0; i < sound.Length; i++)
            {
                int at = (int)(i * step);
                double between = i * step - at;
                sound[i] = (short)(BitConverter.ToInt16(wav, data + at * 2) * (1 - between) + BitConverter.ToInt16(wav, data + at * 2 + 2) * between);
            }

            return sound;
        }
    }
}
