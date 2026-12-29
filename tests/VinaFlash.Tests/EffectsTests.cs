using VinaFlash.Application.Effects;

namespace VinaFlash.Tests;

public sealed class EffectsTests
{
    private sealed record Loot(int Coins);

    private sealed class Stage : IChestStage<Loot>
    {
        public List<string> Log { get; } = [];
        public TaskCompletionSource? Hold { get; set; }

        public Task AnticipateAsync(CancellationToken skip) => Step("anticipate", skip);
        public void KeepShaking() => Log.Add("shake");
        public Task OpenAsync(CancellationToken skip) => Step("open", skip);
        public Task RevealAsync(Loot reward, CancellationToken skip) => Step($"reveal {reward.Coins}", skip);
        public void Finish(Loot reward) => Log.Add("finish");
        public Task RefuseAsync(string? error) => Step($"refuse {error}", default);

        private async Task Step(string name, CancellationToken skip)
        {
            Log.Add(skip.IsCancellationRequested ? name + " (bỏ qua)" : name);
            if (Hold is not null && !skip.IsCancellationRequested) await Hold.Task.WaitAsync(skip).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [Fact]
    public async Task Chest_StaysShut_UntilServerConfirms()
    {
        var server = new TaskCompletionSource<ChestClaim<Loot>>();
        var stage = new Stage();
        var chest = new ChestOpeningSequence<Loot>(stage, () => server.Task);

        var run = chest.TapAsync();
        Assert.Equal(ChestPhase.Shaking, chest.Phase);
        Assert.Equal(["anticipate", "shake"], stage.Log);

        server.SetResult(new ChestClaim<Loot>(new Loot(20)));
        await run;
        Assert.Equal(ChestPhase.Done, chest.Phase);
        Assert.Equal(["anticipate", "shake", "open", "reveal 20", "finish"], stage.Log);
    }

    [Fact]
    public async Task Chest_Refused_NeverShowsReward_AndCanRetry()
    {
        var answers = new Queue<ChestClaim<Loot>>([new(null, "Mất mạng"), new(new Loot(5))]);
        var stage = new Stage();
        var chest = new ChestOpeningSequence<Loot>(stage, () => Task.FromResult(answers.Dequeue()));

        await chest.TapAsync();
        Assert.Equal(ChestPhase.Refused, chest.Phase);
        Assert.Equal(["anticipate", "refuse Mất mạng"], stage.Log);

        await chest.TapAsync();
        Assert.Equal(ChestPhase.Done, chest.Phase);
    }

    [Fact]
    public async Task Chest_ServerThrows_IsRefused()
    {
        var chest = new ChestOpeningSequence<Loot>(new Stage(), () => throw new InvalidOperationException());
        await chest.TapAsync();
        Assert.Equal(ChestPhase.Refused, chest.Phase);
    }

    [Fact]
    public async Task Chest_RapidTaps_ClaimOnce()
    {
        int calls = 0;
        var server = new TaskCompletionSource<ChestClaim<Loot>>();
        var chest = new ChestOpeningSequence<Loot>(new Stage(), () => { calls++; return server.Task; });

        var run = chest.TapAsync();
        for (int i = 0; i < 10; i++) await chest.TapAsync();
        server.SetResult(new ChestClaim<Loot>(new Loot(1)));
        await run;
        await chest.TapAsync();
        Assert.Equal(1, calls);
        Assert.Equal(ChestPhase.Done, chest.Phase);
    }

    [Fact]
    public async Task Chest_TapWhilePlaying_JumpsToLastFrame()
    {
        var stage = new Stage { Hold = new TaskCompletionSource() };
        var chest = new ChestOpeningSequence<Loot>(stage, () => Task.FromResult(new ChestClaim<Loot>(new Loot(3))));

        var run = chest.TapAsync();
        await chest.TapAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(["anticipate", "open (bỏ qua)", "reveal 3 (bỏ qua)", "finish"], stage.Log);
    }

    [Fact]
    public void Mixer_AtMostThreeVoices_WeakestGivesWay()
    {
        var mixer = new SoundMixer();
        int first = mixer.Admit(SoundEffect.TapSoft, 0)!.Voice;
        mixer.Admit(SoundEffect.Correct, 0);
        mixer.Admit(SoundEffect.Coin, 0);

        var mix = mixer.Admit(SoundEffect.ChestOpen, 10)!;
        Assert.Equal(first, mix.StopVoice);
        Assert.Equal(3, mix.Volumes.Count);
    }

    [Fact]
    public void Mixer_ImportantSound_DucksOthers_AndIsNeverCutByLesser()
    {
        var mixer = new SoundMixer();
        int shake = mixer.Admit(SoundEffect.ChestShake, 0)!.Voice;
        var open = mixer.Admit(SoundEffect.ChestOpen, 100)!;
        Assert.Equal(SoundMixer.DuckedVolume, open.Volumes[shake]);
        Assert.Equal(1, open.Volumes[open.Voice]);

        mixer.Admit(SoundEffect.Badge, 100);
        mixer.Admit(SoundEffect.LeagueUp, 100);
        Assert.Null(mixer.Admit(SoundEffect.TapSoft, 200));
        // Hết tiếng cũ thì chỗ trống lại dùng được
        Assert.NotNull(mixer.Admit(SoundEffect.TapSoft, 5000));
    }

    [Fact]
    public void Gate_IsSilent_WhileSpeakingRecordingOrInBackground()
    {
        var gate = new SoundGate();
        int stops = 0;
        gate.Muted += () => stops++;

        var speaking = gate.Hold();
        var recording = gate.Hold();
        speaking.Dispose();
        speaking.Dispose();
        Assert.True(gate.IsMuted);
        recording.Dispose();
        Assert.False(gate.IsMuted);

        gate.SetAppActive(false);
        Assert.True(gate.IsMuted);
        gate.SetAppActive(true);
        Assert.False(gate.IsMuted);
        Assert.Equal(3, stops);
    }

    [Theory]
    [InlineData(100, 20, 6, 120)]
    [InlineData(0, 3, 3, 3)]
    [InlineData(7, 0, 0, 7)]
    public void CoinFlight_LastPiece_LandsOnExactTotal(int from, int amount, int pieces, int total)
    {
        var steps = CoinFlight.Steps(from, amount);
        Assert.Equal(pieces, steps.Count);
        Assert.Equal(total, steps.Count == 0 ? from : steps[^1]);
        Assert.Equal(steps.Order(), steps);
    }

    [Fact]
    public void EverySound_HasItsFile()
    {
        var folder = Path.Combine(RepoRoot(), "src", "VinaFlash.Mobile", "Resources", "Raw", "sfx");
        var files = Directory.GetFiles(folder, "*.ogg").Select(f => Path.GetFileNameWithoutExtension(f)!).Order();
        Assert.Equal(Enum.GetValues<SoundEffect>().SelectMany(e => SoundCatalog.Get(e).Files).Order(), files);
        Assert.True(Directory.GetFiles(folder).Sum(f => new FileInfo(f).Length) < 600 * 1024);
    }

    /// <summary>iPhone và Mac không đọc được .ogg. Sửa .ogg thì chạy lại: python tools/audio/build.py --apple</summary>
    [Fact]
    public void EverySound_HasAnAppleCopy()
    {
        var resources = Path.Combine(RepoRoot(), "src", "VinaFlash.Mobile", "Resources");
        var ogg = Directory.GetFiles(Path.Combine(resources, "Raw", "sfx")).Select(f => Path.GetFileNameWithoutExtension(f)!).Order();
        var caf = Directory.GetFiles(Path.Combine(resources, "RawApple", "sfx"));
        Assert.Equal(ogg, caf.Select(f => Path.GetFileNameWithoutExtension(f)!).Order());
        Assert.All(caf, f => Assert.Equal("caff"u8.ToArray(), File.ReadAllBytes(f)[..4]));
        Assert.True(caf.Sum(f => new FileInfo(f).Length) < 2048 * 1024);
    }

    /// <summary>Windows trộn thẳng sóng âm thô nên tệp phải đúng 44,1 kHz, một kênh, 16 bit. Sửa .ogg thì chạy lại: python tools/audio/build.py --windows</summary>
    [Fact]
    public void EverySound_HasAWindowsCopy()
    {
        var resources = Path.Combine(RepoRoot(), "src", "VinaFlash.Mobile", "Resources");
        var ogg = Directory.GetFiles(Path.Combine(resources, "Raw", "sfx")).Select(f => Path.GetFileNameWithoutExtension(f)!).Order();
        var wav = Directory.GetFiles(Path.Combine(resources, "RawWindows", "sfx"));
        Assert.Equal(ogg, wav.Select(f => Path.GetFileNameWithoutExtension(f)!).Order());
        Assert.All(wav, f =>
        {
            byte[] head = File.ReadAllBytes(f)[..36];
            Assert.Equal((1, 1, 44100, 16), (BitConverter.ToInt16(head, 20), BitConverter.ToInt16(head, 22), BitConverter.ToInt32(head, 24), BitConverter.ToInt16(head, 34)));
        });
        Assert.True(wav.Sum(f => new FileInfo(f).Length) < 4096 * 1024);
    }

    [Fact]
    public void Shuffle_NeverRepeatsTheVariantJustHeard()
    {
        var shuffle = new SoundShuffle(new Random(7));
        foreach (var effect in new[] { SoundEffect.TapSoft, SoundEffect.WordSnap, SoundEffect.Coin, SoundEffect.Correct, SoundEffect.CountTick })
        {
            var heard = Enumerable.Range(0, 60).Select(_ => shuffle.Next(effect)).ToList();
            Assert.All(heard.Zip(heard.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
            Assert.Equal(SoundCatalog.Get(effect).Variants, heard.Distinct().Count());
        }
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "VinaFlash.Mobile"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
