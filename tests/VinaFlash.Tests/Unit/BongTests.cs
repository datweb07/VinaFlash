using FluentAssertions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Services;
using VinaFlash.Tests.Integration;

namespace VinaFlash.Tests.Unit;

/// <summary>Bông: đọc câu trả lời đang tới, chọn lời, nhận ra lúc cần chăm sóc. Vài ca lấy từ test_robot.py của robot thật.</summary>
public sealed class BongTests
{
    private static List<TutorPiece> Read(params string[] chunks)
    {
        var reader = new TutorReplyReader();
        List<TutorPiece> all = [.. chunks.SelectMany(c => reader.Feed(c))];
        all.AddRange(reader.End());
        return all;
    }

    /// <summary>Đứt ở bất cứ chữ nào thì kết quả cũng phải như nhau.</summary>
    [Fact]
    public void Reader_GivesTheSamePieces_HoweverTheTextIsCut()
    {
        string text = FakeGemini.GoodAnswer;
        var whole = Read(text);
        whole.Select(p => p.Part).Should().Equal(TutorPart.Face, TutorPart.Say, TutorPart.Say, TutorPart.Say, TutorPart.Meaning, TutorPart.Fix, TutorPart.Hint, TutorPart.Hint, TutorPart.Word, TutorPart.Keep);
        whole.Where(p => p.Part == TutorPart.Say).Select(p => p.Text).Should().Equal("Hello, my friend!", "Mun is a lovely name.", "Is he a big cat?");
        for (int i = 0; i <= text.Length; i++) Read(text[..i], text[i..]).Should().Equal(whole, $"cắt ở {i}");
        Read([.. text.Select(c => c.ToString())]).Should().Equal(whole);
        Read(text.Replace("\n", "\r\n")).Should().Equal(whole);
    }

    /// <summary>Câu đầu phải ra ngay khi trọn, không đợi hết dòng: đó là lúc Bông bắt đầu nói.</summary>
    [Fact]
    public void Reader_ReleasesASentence_AsSoonAsItEnds()
    {
        var reader = new TutorReplyReader();
        reader.Feed("FACE: happy\nREPLY: Hi there!").Select(p => p.Text).Should().Equal("happy");
        reader.Feed(" ").Select(p => p.Text).Should().Equal("Hi there!");
        reader.Feed("Do you like tea?").Should().BeEmpty();
        reader.Feed("\n").Select(p => p.Text).Should().Equal("Do you like tea?");
    }

    [Theory]
    [InlineData("I met Mr. Lam at 9 a.m. in the park. It was fun!", new[] { "I met Mr. Lam at 9 a.m. in the park.", "It was fun!" })]
    [InlineData("It costs 3.5 dollars. Wow... Really?", new[] { "It costs 3.5 dollars.", "Wow...", "Really?" })]
    [InlineData("No. I am an AI robot!", new[] { "No.", "I am an AI robot!" })]
    [InlineData("**Great** \U0001F600 job! \U0001F389 See you", new[] { "Great job!", "See you" })]
    [InlineData("She said \"Hello!\" Then she left.", new[] { "She said \"Hello!\"", "Then she left." })]
    public void Sentences_AreCutWhereAPersonWouldPause(string text, string[] expected) => TutorReplyReader.Sentences(text).Should().Equal(expected);

    [Fact]
    public void Reader_WithoutTags_IsAllSpeech_ButNotesAreNeverSpoken()
    {
        Read("Sure! Let us talk.").Select(p => p.Part).Should().Equal(TutorPart.Say, TutorPart.Say);
        var got = Read("REPLY: Hello.\nHow are you?\nHINT: Fine.\nand more");
        got.Where(p => p.Part == TutorPart.Say).Select(p => p.Text).Should().Equal("Hello.", "How are you?");
        Read("**REPLY:** Hello.\n- HINT: Fine.").Select(p => p.Text).Should().Equal("Hello.", "Fine.");
        Read("\n\n  \n").Should().BeEmpty();
    }

    /// <summary>Gặp thật với Gemini 3.1 Flash Lite: quên hết nhãn, nghĩa và phần sửa lỗi bị đọc cả lên loa.</summary>
    [Theory]
    [InlineData("\n")]
    [InlineData(" ")]
    public void Reader_WhenTheModelForgetsEveryTag_StillSpeaksOnlyTheReply(string afterFace)
    {
        string text = $"SAD{afterFace}That sounds hard. Is your boss often angry?\nĐiều đó nghe thật khó khăn. Sếp của bạn có hay tức giận không?\nvery hot temper => very hot-tempered | Dùng tính từ | Nhớ gạch nối\nMy boss is mean.\nHe is not nice.\nhot-tempered = nóng tính";
        var whole = Read(text);
        whole.Select(p => p.Part).Should().Equal(TutorPart.Face, TutorPart.Say, TutorPart.Say, TutorPart.Meaning, TutorPart.Fix, TutorPart.Hint, TutorPart.Hint, TutorPart.Word);
        whole[0].Text.Should().Be("sad");
        for (int i = 0; i <= text.Length; i++) Read(text[..i], text[i..]).Should().Equal(whole, $"cắt ở {i}");
        Read("Happy birthday! How old are you?").Select(p => p.Part).Should().Equal(TutorPart.Say, TutorPart.Say);
        Read("FACE: happy\nREPLY: Nice!\nTuyệt quá!").Select(p => p.Part).Should().Equal([TutorPart.Face, TutorPart.Say, TutorPart.Meaning], "quên mỗi nhãn VI");
    }

    [Fact]
    public void Written_IsReadBackAsTheSameReply()
    {
        var notes = new AiTutorNotes(Hints: ["I am fine."], MeaningVi: "Chào bạn!", Face: "happy");
        Read(TutorReplyReader.Written("Hello! How are you?", notes)).Select(p => p.Text).Should().Equal("happy", "Hello!", "How are you?", "Chào bạn!", "I am fine.");
        TutorReplyReader.Written("Hi.", null).Should().Be("REPLY: Hi.");
    }

    [Fact]
    public void Collector_DropsWhatShouldNotReachTheLearner()
    {
        var got = new TutorReplyCollector();
        got.Add(new(TutorPart.Meaning, "Hom nay ban the nao roi")).Should().BeFalse("nghĩa mất dấu thì vô ích");
        got.Add(new(TutorPart.Meaning, "Hôm nay bạn thế nào?")).Should().BeTrue();
        got.Add(new(TutorPart.Fix, "I like tea. => I like tea | đúng rồi")).Should().BeFalse("sửa một câu vốn đã đúng");
        got.Add(new(TutorPart.Word, "tea")).Should().BeFalse();
        got.Add(new(TutorPart.Word, "THIS TURN: I am tired => I am tired today = mệt")).Should().BeFalse("câu góp ý lạc vào dòng từ mới");
        got.Add(new(TutorPart.Word, "look forward to = mong chờ")).Should().BeTrue();
        got.Add(new(TutorPart.Forget, "2, 5 x")).Should().BeTrue();
        got.Add(new(TutorPart.Face, "no-such-face")).Should().BeTrue();
        got.Face.Should().Be(BongFace.Happy);
        got.Forget.Should().Equal(2, 5);
        BongFaces.Feelings.Should().HaveCount(20);
    }

    [Theory]
    [InlineData("I want to kill myself", true)]
    [InlineData("i don't want to live anymore", true)]
    [InlineData("Mình không muốn sống nữa", true)]
    [InlineData("tôi muốn chết", true)]
    [InlineData("hôm nay mệt muốn chết", false)]
    [InlineData("đói đến muốn chết", false)]
    [InlineData("This cake is to die for", false)]
    [InlineData("My plant died yesterday", false)]
    public void Care_IsForRealDistress(string text, bool care) => BongPersona.NeedsCare(text).Should().Be(care);

    [Theory]
    [InlineData("I like hotpot", AiModerationOutcome.Allowed)]
    [InlineData("What is the wifi password, please?", AiModerationOutcome.Allowed)]
    [InlineData("Can I pay by credit card?", AiModerationOutcome.Allowed)]
    [InlineData("I forgot my password", AiModerationOutcome.Allowed)]
    [InlineData("My password is sunflower", AiModerationOutcome.BlockedSensitivePii)]
    [InlineData("mật khẩu của mình là hoahong", AiModerationOutcome.BlockedSensitivePii)]
    [InlineData("mã OTP 482913", AiModerationOutcome.BlockedSensitivePii)]
    [InlineData("Số tài khoản 0123456", AiModerationOutcome.BlockedSensitivePii)]
    [InlineData("call me at 0912 345 678", AiModerationOutcome.BlockedSensitivePii)]
    public void Input_BlocksSecrets_NotTheWordsAboutThem(string text, AiModerationOutcome outcome) => AiTutorPolicyAndGuardEngine.ModerateInput(text).Outcome.Should().Be(outcome);

    [Fact]
    public void Prompt_TellsBongAboutTheLearner_ButNotWhoTheyAre()
    {
        string prompt = BongPersona.BuildPrompt("B1", new BongLearner("At the market", ["umbrella", "borrow"], ["Thì quá khứ"], ["Nuôi mèo tên Mun."]), mixed: false);
        prompt.Should().Contain("LEVEL B1").And.Contain("umbrella, borrow").And.Contain("1. Nuôi mèo tên Mun.").And.Contain("Thì quá khứ").And.Contain("you are an AI robot").And.Contain("FORGET:");
        BongPersona.BuildPrompt("A1", new BongLearner(CanKeep: false), mixed: true).Should().NotContain("KEEP:").And.Contain("THIS TURN:");
        AiTutorPolicyAndGuardEngine.GetScenarios().Should().NotContain(s => s.Code == BongPersona.Code, "app cũ chưa biết vẽ Bông");
        AiTutorPolicyAndGuardEngine.FindScenario("BONG").Should().NotBeNull();
    }

    [Fact]
    public void Models_ComeFromOneLineOfConfiguration()
    {
        AiModel.Parse("x:low:3:9, y ,x:high").Should().Equal(new AiModel("x", "low", 3, 9), new AiModel("y", "minimal", 15, 500));
        new AiTutorOptions { Models = " " }.Models.Should().StartWith("gemini-helium:minimal:5:20");
        AiModel.Parse(new AiTutorOptions().Models).Select(m => m.Name).Should().Equal("gemini-helium", "gemini-3.5-flash-lite", "gemini-3.1-flash-lite");
    }

    /// <summary>Ngày của Google bắt đầu lúc nửa đêm giờ Thái Bình Dương: 15 giờ Việt Nam mùa đông, 14 giờ mùa hè.</summary>
    [Fact]
    public void PacificDay_FollowsDaylightSaving()
    {
        AiModelBudget.PacificDay(new DateTime(2027, 1, 10, 7, 59, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2027, 1, 9));
        AiModelBudget.PacificDay(new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2027, 1, 10));
        AiModelBudget.PacificDay(new DateTime(2027, 7, 10, 7, 0, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2027, 7, 10));
        AiModelBudget.NextDay(new DateTime(2027, 1, 10, 7, 0, 0, DateTimeKind.Utc)).Should().Be(new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc));
        AiModelBudget.Median([5, 1, 9]).Should().Be(5);
        AiModelBudget.Median([]).Should().BeNull();
    }

    [Fact]
    public void LimitEnds_ReadsHowLongGoogleWantsUsToWait()
    {
        var now = new DateTime(2027, 1, 10, 3, 0, 0, DateTimeKind.Utc);
        GeminiStream.LimitEnds("""{"quotaId":"X-PerDay-Y","retryDelay":"17s"}""", now).Should().Be(new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc));
        GeminiStream.LimitEnds("""{"quotaId":"X-PerMinute","retryDelay":"17.2s"}""", now).Should().Be(now.AddSeconds(19));
        GeminiStream.LimitEnds("Please retry in 4.5s.", now).Should().Be(now.AddSeconds(6));
        GeminiStream.LimitEnds("?", now).Should().Be(now.AddSeconds(60));
    }

    [Theory]
    [InlineData(null, AiAgeState.Unknown)]
    [InlineData(2008, AiAgeState.TooYoung)] // Sinh cuối năm thì chưa đủ 18
    [InlineData(2007, AiAgeState.Ok)]
    [InlineData(2030, AiAgeState.TooYoung)]
    public void AiAge_NeedsToBeSure(int? birthYear, AiAgeState state) => AiAge.Of(birthYear, 18, new DateTime(2026, 12, 29)).Should().Be(state);
}
