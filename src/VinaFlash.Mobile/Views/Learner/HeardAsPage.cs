using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Heard;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Speaking;

namespace VinaFlash.Mobile.Views;

/// <summary>Máy nghe bạn thành gì: nghe phân biệt trước, rồi đọc và xem đúng nguyên văn máy viết ra. Không chấm phần trăm.</summary>
public sealed class HeardAsPage : RoundPage
{
    private const int ListenTurns = 4, SpeakWords = 3, Tries = 3;

    private readonly ILearnerStore _store = Service<ILearnerStore>();
    private readonly ISpeechRecognizer _ears = Service<ISpeechRecognizer>();

    public HeardAsPage() : base(AppStrings.MayNgheBan) => Safely.Run(OpenAsync);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _ = _ears.CancelAsync();
    }

    private async Task OpenAsync()
    {
        if (ShowClosed(LearnerFeatures.HeardAs)) return;
        await _store.CountAsync(LearnerFeatures.HeardAs);
        await ListAsync();
    }

    private static string KeyOf(HeardSet set) => "heard-" + set.Id;

    private async Task ListAsync()
    {
        Progress(0, 0);
        var done = (await _store.ListAsync<HeardProgress>(LearnerKinds.Progress)).ToDictionary(e => e.Key, e => e.Value);
        var views = new List<View> { Styled(AppStrings.MayNgheBanMoTa, "VfBody") };
        if (!_ears.IsNativeSpeechSupported) views.Add(Styled(AppStrings.MayNayChiNghe, "VfCaption"));
        foreach (var set in HeardAs.Sets)
        {
            var got = done.GetValueOrDefault(KeyOf(set));
            string state = got is null ? AppStrings.ChuaThuNhomNay : got.Words.Count > 0 ? string.Format(AppStrings.MayDaNgheRaFormat, string.Join(", ", got.Words)) : string.Format(AppStrings.PhanBietDungFormat, got.ListenRight, got.ListenTotal);
            var text = new VerticalStackLayout { Padding = new Thickness(0, DesignTokens.Space8), Children = { Styled(set.Name, "VfHeading"), Styled(state, "VfCaption") } };
            views.Add(VfComponent.Touchable(text, $"{set.Name}. {state}", () => Listen(set, 0, 0)));
        }

        Show([.. views]);
    }

    // ----- Nghe phân biệt trước: chưa nghe ra thì khó nói ra -----

    private void Listen(HeardSet set, int turn, int right)
    {
        int total = ListenTurns + (_ears.IsNativeSpeechSupported ? SpeakWords : 0);
        Progress(turn, total);
        if (turn == 0) _ears.Prepare();
        if (turn == ListenTurns)
        {
            Safely.Run(() => ListenedAsync(set, right));
            return;
        }

        var word = set.Words[Random.Shared.Next(set.Words.Count)];
        var options = set.Words.Select(w => $"{w.Word}: {w.Meaning}").ToList();
        Show(Styled(AppStrings.BanNgheTuNao, "VfTitle"), SpeakButton(word.Word, secret: true), Choices(options, set.Words.ToList().IndexOf(word), async ok =>
            await VerdictAsync(ok, word.Word, set.Tip, () => Listen(set, turn + 1, right + (ok ? 1 : 0)))));
        Safely.Run(() => Speech.SpeakAsync(word.Word));
    }

    private async Task ListenedAsync(HeardSet set, int right)
    {
        var before = await _store.GetAsync<HeardProgress>(LearnerKinds.Progress, KeyOf(set)) ?? new HeardProgress();
        await _store.SaveAsync(LearnerKinds.Progress, KeyOf(set), before with { ListenRight = right, ListenTotal = ListenTurns });
        SyncSoon();
        if (!_ears.IsNativeSpeechSupported)
        {
            await FinishAsync(set, []);
            return;
        }

        var words = set.Words.OrderBy(w => before.Words.Contains(w.Word)).ThenBy(_ => Random.Shared.Next()).Take(SpeakWords).ToList();
        Speak(set, words, 0, 1, [], null);
    }

    // ----- Đọc và xem máy viết ra gì -----

    private void Speak(HeardSet set, IReadOnlyList<HeardWord> words, int at, int attempt, List<string> heard, HeardVerdict? last)
    {
        Progress(ListenTurns + at, ListenTurns + SpeakWords);
        if (at == words.Count)
        {
            Safely.Run(() => FinishAsync(set, heard));
            return;
        }

        var word = words[at];
        var views = new List<View> { Styled(AppStrings.DocCauNay, "VfHeading"), new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(HeardAs.Carrier(word.Word), "VfDisplay"), Styled(word.Meaning, "VfBody"), SpeakButton(HeardAs.Carrier(word.Word)) } } } };
        if (last is not null) views.Add(Heard(set, last));
        var level = new VfProgressBar { IsVisible = false, Tone = ComponentTone.Accent };
        var stop = new OutlinedButton { Text = AppStrings.NoiXong, IsVisible = false, Command = Safely.Command(_ears.StopAsync) };
        PrimaryButton talk = null!;
        talk = new PrimaryButton
        {
            Text = last is null ? AppStrings.BatDauDoc : AppStrings.DocLai,
            Command = Safely.Command(async () =>
            {
                Speech.Stop();
                talk.IsEnabled = false;
                talk.Text = HeardWords.TellsWhenOpen ? AppStrings.DangMoMicro : AppStrings.MayDangNghe;
                level.IsVisible = true;
                stop.IsVisible = HeardWords.WordsOnly;
                var result = await _ears.RecognizeOnceAsync("en-US", 8, v => MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (level.IsVisible) talk.Text = AppStrings.MayDangNghe;
                    level.Progress = v;
                }), choices: HeardAs.Choices(set));
                if (HeardWords.WordsOnly && (result.ErrorCode == "CANCELLED" || (HeardWords.IsMicTrouble(result) && result.ErrorCode is not ("MICROPHONE_PERMISSION_DENIED" or "MIC_MISSING"))))
                {
                    // Không phải lỗi đọc: giữ nguyên lượt này để thử lại. Bấm Bỏ qua thì trang đã sang từ khác rồi
                    if (AppShell.Main.CurrentPage != this || talk.Window is null) return;
                    Toast(result.ErrorMessage ?? AppStrings.MayChuaNgheRo, ToastTone.Error);
                    Speak(set, words, at, attempt, heard, last);
                    return;
                }

                if (HeardWords.WordsOnly && result.PermissionDeniedPermanently
                    && await Service<IVfDialogService>().ConfirmAsync(AppStrings.CapQuyenMicroDeLuyenNoi, result.ErrorMessage!, AppStrings.MoCaiDatDeBatQuyen, AppStrings.Later)) HeardWords.OpenMicSettings();
                if (result.ErrorCode is "MICROPHONE_PERMISSION_DENIED" or "SPEECH_SERVICE_UNAVAILABLE" or "MIC_MISSING")
                {
                    Toast(result.ErrorMessage ?? AppStrings.MayChuaNgheRo, ToastTone.Error);
                    await FinishAsync(set, heard);
                    return;
                }

                // Đã nghe xong: để nguyên chữ "Máy đang nghe" dưới bảng kết quả thì người học tưởng micro còn mở
                if (HeardWords.WordsOnly) talk.IsVisible = level.IsVisible = stop.IsVisible = false;
                var verdict = HeardAs.Judge(set, word, result.IsSuccess ? result.Alternatives is { Count: > 0 } many ? many : [result.Transcript] : []);
                if (verdict.Result == HeardResult.Right)
                {
                    heard.Add(word.Word);
                    await VerdictAsync(true, string.Format(AppStrings.MayNgheThanhFormat, verdict.Text), string.Empty, () => Speak(set, words, at + 1, 1, heard, null));
                }
                else if (attempt >= Tries && verdict.Result != HeardResult.Unclear)
                {
                    // Ba lần là đủ, đi tiếp để không nản
                    _ = VerdictAsync(false, string.Format(AppStrings.MayNgheThanhFormat, verdict.Text), set.Tip, () => Speak(set, words, at + 1, 1, heard, null));
                }
                else
                {
                    Haptic.Play(HapticEffect.Select);
                    // Máy không nghe ra khác với đọc sai: không tính vào ba lượt
                    Speak(set, words, at, HeardWords.WordsOnly && verdict.Result == HeardResult.Unclear ? attempt : attempt + 1, heard, verdict);
                }
            })
        };
        views.Add(level);
        views.Add(talk);
        views.Add(stop);
        views.Add(new OutlinedButton { Text = AppStrings.BoQuaTuNay, IsTextOnly = true, Command = new Command(() => { _ = _ears.CancelAsync(); Speak(set, words, at + 1, 1, heard, null); }) });
        Show([.. views]);
    }

    private static View Heard(HeardSet set, HeardVerdict verdict)
    {
        var body = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        if (verdict.Result == HeardResult.Unclear)
        {
            body.Add(Styled(AppStrings.MayChuaNgheRo, "VfHeading"));
            body.Add(Styled(AppStrings.MayChuaNgheRoMoTa, "VfBody"));
        }
        else
        {
            body.Add(Styled(AppStrings.MayNgheThanh, "VfCaption"));
            body.Add(Styled(verdict.Text, "VfTitle"));
            if (verdict.Mistaken is { } word) body.Add(Styled(string.Format(AppStrings.TuDoNghiaLaFormat, word.Word, word.Meaning), "VfBody"));
            if (verdict.Result == HeardResult.Near) body.Add(Styled(AppStrings.MayPhanVan, "VfBody"));
            body.Add(Styled(set.Tip, "VfBody"));
        }

        var row = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        row.Add(new FlashyView(72, verdict.Result == HeardResult.Unclear ? FlashyMood.Think : FlashyMood.Wave) { VerticalOptions = LayoutOptions.Start });
        row.Add(body, 1);
        Announcer.Say(verdict.Result == HeardResult.Unclear ? AppStrings.MayChuaNgheRo : string.Format(AppStrings.MayNgheThanhFormat, verdict.Text));
        return new SurfaceCard { Content = row };
    }

    private async Task FinishAsync(HeardSet set, IReadOnlyList<string> heard)
    {
        var before = await _store.GetAsync<HeardProgress>(LearnerKinds.Progress, KeyOf(set)) ?? new HeardProgress();
        await _store.SaveAsync(LearnerKinds.Progress, KeyOf(set), before with { Heard = [.. before.Words.Union(heard)] });
        await _store.CountAsync(LearnerFeatures.HeardAs, finished: true);
        SyncSoon();
        Sound.Play(SoundEffect.AllDone);
        Progress(1, 1);
        Show(new FlashyView(130, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(AppStrings.XongNhomNay, "VfTitle"),
            Centered(heard.Count > 0 ? string.Format(AppStrings.MayDaNgheRaFormat, string.Join(", ", heard)) : string.Format(AppStrings.PhanBietDungFormat, before.ListenRight, before.ListenTotal), "VfBody"),
            Centered(set.Tip, "VfBody"), new PrimaryButton { Text = AppStrings.NhomKhac, Command = Safely.Command(ListAsync) });
    }
}
