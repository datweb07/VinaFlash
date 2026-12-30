using VinaFlash.Application.Characters;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Speaking;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Gọi thoại với một bạn đồng hành: máy nghe, AI nghĩ, máy đọc bằng giọng của bạn đó, có phụ đề hai bên.
/// Chạm vào bạn ấy lúc đang nói là ngắt lời. Im lặng ba lần liền thì tự gác máy để không mở micro mãi.
/// </summary>
public sealed class CallView : Grid
{
    private const int QuietTurns = 3;

    private readonly AiTutorViewModel _talk;
    private readonly ITextToSpeechService _voice;
    private readonly ISpeechRecognizer _ears;
    private readonly CastView _friend = new() { WidthRequest = 200, HeightRequest = 240, HorizontalOptions = LayoutOptions.Center };
    private readonly Label _name = Line("VfTitle"), _state = Line("VfLabel"), _mine = Line("VfCaption");
    private readonly SpokenLabel _caption = new() { HorizontalTextAlignment = TextAlignment.Center };
    private readonly PrimaryButton _action = new();
    private readonly VfProgressBar _level = new() { IsVisible = false, Tone = ComponentTone.Accent, MaximumWidthRequest = 240 };
    private CancellationTokenSource? _call;
    private CancellationTokenSource? _line;
    private bool _hearing;

    public CallView(AiTutorViewModel talk, ITextToSpeechService voice, ISpeechRecognizer ears)
    {
        (_talk, _voice, _ears) = (talk, voice, ears);
        IsVisible = false;
        SafeAreaEdges = SafeAreaEdges.All;
        Padding = DesignTokens.Space24;
        RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)];
        _caption.SetDynamicResource(StyleProperty, "VfHeading");

        var friend = VfComponent.Touchable(_friend, AppStrings.NgatLoi, Interrupt);
        friend.HorizontalOptions = LayoutOptions.Center;
        this.Add(new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { _name, _state } });
        this.Add(new ScrollView
        {
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space16, VerticalOptions = LayoutOptions.Center, Children = { friend, _level, _caption, _mine } }
        }, 0, 1);
        _action.Command = Safely.Command(async () =>
        {
            await Task.CompletedTask;
            Interrupt();
        });
        this.Add(new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children = { _action, new PrimaryButton { Text = AppStrings.GacMay, Tone = ComponentTone.Error, Command = Safely.Command(HangUpAsync) } }
        }, 0, 2);
        this.OnDesignThemeChanged(Paint, painted: true);
        Paint();
    }

    public bool InCall => _call is not null;

    public async Task StartAsync(CastMember member, string opening)
    {
        if (InCall) return;
        _friend.Member = member;
        _name.Text = member.Name;
        _mine.Text = string.Empty;
        IsVisible = true;
        _ears.Prepare();
        var call = _call = new CancellationTokenSource();
        string? why = null;
        try
        {
            await SayAsync(member, opening, call.Token);
            why = await TalkAsync(member, call.Token);
        }
        catch (OperationCanceledException)
        {
            // Đã gác máy
        }
        finally
        {
            if (_call == call) _call = null;
            _voice.Stop();
            _friend.Rest(CastMood.Idle);
            IsVisible = false;
        }

        if (why is { Length: > 0 }) _talk.StatusMessage = why;
    }

    /// <summary>Gác máy: ngừng nghe, ngừng đọc, cuộc trò chuyện vẫn còn để đọc lại.</summary>
    public async Task HangUpAsync()
    {
        _call?.Cancel();
        _line?.Cancel();
        _voice.Stop();
        await _ears.CancelAsync();
    }

    private async Task<string?> TalkAsync(CastMember member, CancellationToken ct)
    {
        for (int quiet = 0; ;)
        {
            ct.ThrowIfCancellationRequested();
            _hearing = HeardWords.WordsOnly;
            Show(_hearing ? AppStrings.DangMoMicro : AppStrings.DangNgheBan, CastMood.Listen, _hearing ? AppStrings.NoiXong : AppStrings.DangNghe, _hearing);
            var heard = await _ears.RecognizeOnceAsync("en-US", 12, _hearing ? level => MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!_hearing) return;
                _state.Text = AppStrings.DangNgheBan;
                _level.IsVisible = true;
                _level.Progress = level;
            }) : null, ct);
            _hearing = _level.IsVisible = false;
            ct.ThrowIfCancellationRequested();
            if (HeardWords.WordsOnly && (heard.ErrorCode == "CANCELLED" || HeardWords.IsMicTrouble(heard))) return heard.ErrorMessage;
            if (!heard.IsSuccess || string.IsNullOrWhiteSpace(heard.Transcript))
            {
                if (heard.PermissionDeniedPermanently) return heard.ErrorMessage;
                if (++quiet >= QuietTurns) return AppStrings.GacMayVimLang;
                _mine.Text = AppStrings.ChuaNgheRoBanCoThe;
                await Task.Delay(400, ct);
                continue;
            }

            quiet = 0;
            _mine.Text = $"{AppStrings.Ban}: {heard.Transcript.Trim()}";
            Show(AppStrings.DangNghi, CastMood.Think, AppStrings.DangNghi, false);
            if (await _talk.SayAsync(heard.Transcript, spoken: true) is not { } reply) return null;
            await SayAsync(member, reply.Content, ct);
        }
    }

    private async Task SayAsync(CastMember member, string text, CancellationToken ct)
    {
        _friend.Line = _caption.Sentence = text;
        Show(AppStrings.DangNoi, CastMood.Idle, AppStrings.NgatLoi, true);
        using var line = _line = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await _voice.SpeakAsAsync(text, member, line.Token);
        _line = null;
        ct.ThrowIfCancellationRequested();
    }

    private void Interrupt()
    {
        if (_hearing)
        {
            Safely.Run(_ears.StopAsync);
            return;
        }

        _line?.Cancel();
        _voice.Stop();
    }

    private void Show(string state, CastMood mood, string action, bool canInterrupt)
    {
        _state.Text = state;
        _friend.Rest(mood);
        _action.Text = action;
        _action.IsEnabled = canInterrupt;
    }

    private void Paint() => BackgroundColor = ThemeTokenHelper.Themed("Canvas");

    private static Label Line(string style)
    {
        var label = new Label { HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }
}
