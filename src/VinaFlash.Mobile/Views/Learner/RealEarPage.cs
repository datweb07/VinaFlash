using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Ear;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Learner;

namespace VinaFlash.Mobile.Views;

/// <summary>Tai thật: cùng một câu, năm bậc khó dần như ngoài đời. Nghe lấy ý, không bắt chép từng chữ.</summary>
public sealed class RealEarPage : RoundPage
{
    private const string Key = "ear";
    private static readonly string[] Accents = ["en-GB", "en-AU", "en-IN"];

    private readonly ILearnerStore _store = Service<ILearnerStore>();
    private readonly AmbientSound _cafe = new();
    private EarProgress _progress = new();
    private IReadOnlyList<string> _voices = [];

    public RealEarPage() : base(AppStrings.TaiThat) => Safely.Run(OpenAsync);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cafe.Stop();
    }

    private async Task OpenAsync()
    {
        if (ShowClosed(LearnerFeatures.RealEar)) return;
        await _store.CountAsync(LearnerFeatures.RealEar);
        _voices = [.. (await Speech.EnglishVoicesAsync()).Where(v => Accents.Contains(v, StringComparer.OrdinalIgnoreCase))];
        _progress = await _store.GetAsync<EarProgress>(LearnerKinds.Progress, Key) ?? new EarProgress();
        Home();
    }

    private void Home()
    {
        Progress(0, 0);
        var views = new List<View> { Styled(Verdict(), "VfTitle"), Styled(AppStrings.TaiThatMoTa, "VfBody") };
        foreach (var level in Levels)
        {
            var score = _progress.Of(level);
            views.Add(Styled(score.Total == 0 ? NameOf(level) : string.Format(AppStrings.BacNgheFormat, Number(level), Name(level), score.Right, score.Total), "VfBody"));
        }

        if (_voices.Count == 0) views.Add(Styled(AppStrings.KhongCoGiongVung, "VfCaption"));
        views.Add(Styled(AppStrings.DayLaGiongMay, "VfCaption"));
        views.Add(new PrimaryButton { Text = AppStrings.BatDauNghe, IsShiny = true, Command = new Command(() => Ask(RealEar.Pick(_progress, Random.Shared), new EarRound(Levels, _progress.Best ?? EarLevel.Clear), 0)) });
        Show([.. views]);
    }

    /// <summary>Máy không có giọng vùng khác thì không có bậc đó.</summary>
    private IReadOnlyList<EarLevel> Levels => [.. Enum.GetValues<EarLevel>().Where(l => l != EarLevel.Accent || _voices.Count > 0)];

    /// <summary>Máy thiếu giọng nước khác thì bậc đó ẩn đi, các bậc sau đánh số liền nhau.</summary>
    private int Number(EarLevel level) => Levels.Count(l => l <= level);

    private string NameOf(EarLevel level) => $"{Number(level)}. {Name(level)}";

    private static string Name(EarLevel level) => level switch
    {
        EarLevel.Clear => AppStrings.BacChamRo, EarLevel.Normal => AppStrings.BacThuong, EarLevel.Linked => AppStrings.BacNoiLien, EarLevel.Accent => AppStrings.BacGiongKhac, _ => AppStrings.BacOn
    };

    private string Verdict() => (_progress.Best, _progress.Worst) switch
    {
        ({ } best, { } worst) => string.Format(AppStrings.NgheTotToiKemNhatFormat, (int)best, Name(worst).ToLowerInvariant()),
        ({ } best, null) => string.Format(AppStrings.NgheTotToiFormat, (int)best, Name(best).ToLowerInvariant()),
        (null, { } worst) => string.Format(AppStrings.NgheConKhoFormat, Name(worst).ToLowerInvariant()),
        _ => AppStrings.ThuTaiXemSao
    };

    private void Ask(IReadOnlyList<EarLine> lines, EarRound round, int at)
    {
        _cafe.Stop();
        Progress(at, lines.Count);
        if (at == lines.Count)
        {
            Safely.Run(FinishAsync);
            return;
        }

        var line = lines[at];
        var level = round.Level;
        string voice = level == EarLevel.Accent ? _voices[Random.Shared.Next(_voices.Count)] : "en-US";
        var play = Safely.Command(() => PlayAsync(line, level, voice));
        var options = line.Others.Append(line.Meaning).OrderBy(_ => Random.Shared.Next()).ToList();
        Show(Styled(NameOf(level), "VfCaption"), Styled(AppStrings.NguoiTaNoiGi, "VfTitle"),
            new VfIconButton { IconSource = VfIcons.Speaker, Description = AppStrings.NgheLai, HorizontalOptions = LayoutOptions.Center, Command = play },
            Choices(options, options.IndexOf(line.Meaning), async right =>
            {
                _cafe.Stop();
                Speech.Stop();
                _progress = _progress.After(level, line.Id, right);
                round.Answer(right);
                await _store.SaveAsync(LearnerKinds.Progress, Key, _progress);
                await VerdictAsync(right, line.Clear, level >= EarLevel.Linked ? line.Note : string.Empty, () => Ask(lines, round, at + 1));
            }));
        play.Execute(null);
    }

    private async Task PlayAsync(EarLine line, EarLevel level, string voice)
    {
        if (level == EarLevel.Noisy) await _cafe.StartAsync();
        await (level switch
        {
            EarLevel.Clear => Speech.SpeakSlowlyAsync(line.Clear),
            EarLevel.Normal => Speech.SpeakAtAsync(line.Clear, voice, 1),
            EarLevel.Accent => Speech.SpeakAtAsync(line.Clear, voice, 1),
            _ => Speech.SpeakAtAsync(line.Fast, voice, 1.1)
        });
        _cafe.Stop();
    }

    private async Task FinishAsync()
    {
        await _store.CountAsync(LearnerFeatures.RealEar, finished: true);
        SyncSoon();
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        Show(new FlashyView(130, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(Verdict(), "VfTitle"), Centered(AppStrings.TaiThatXongMoTa, "VfBody"),
            new PrimaryButton { Text = AppStrings.Xong, Command = new Command(Home) });
    }
}
