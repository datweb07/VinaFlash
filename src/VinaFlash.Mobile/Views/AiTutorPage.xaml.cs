using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class AiTutorPage : ContentPage
{
    private readonly AiTutorViewModel _viewModel;
    private readonly CallView _call;

    public AiTutorPage(AiTutorViewModel viewModel, ITextToSpeechService voice, ISpeechRecognizer ears)
    {
        InitializeComponent();
        if (AiTutorViewModel.MixesVietnamese)
        {
            KeyboardLanguage.SetEnglish(Draft, false);
            Draft.Placeholder = AppStrings.BiThiChenTiengViet;
        }

#if VF_APPLE
        Platforms.Apple.EdgeBack.Guard(this);
#endif
        _viewModel = viewModel;
        BindingContext = _viewModel;
        _viewModel.Updated += ShowLatest;
        _viewModel.CallRequested += Call;
        _viewModel.Finished += session => Safely.Run(() => SummarizeAsync(session));
        _call = new CallView(viewModel, voice, ears);
        Root.Add(_call);
        Grid.SetRowSpan(_call, 2);
    }

    private void Call()
    {
        if (_viewModel.ActiveSession?.Messages.LastOrDefault(m => m.Role == AiTutorRole.Assistant) is { } last)
        {
            Safely.Run(() => _call.StartAsync(_viewModel.Partner, last.Content));
        }
    }

    /// <summary>Hết chuyện thì nhìn lại: nói được mấy câu, câu nào nói khác đi sẽ hay hơn, từ nào nên cất vào thẻ.</summary>
    private async Task SummarizeAsync(AiTutorSessionDto session)
    {
        var fixes = session.Messages.Select(m => m.Correction).OfType<AiTutorCorrectionDto>().DistinctBy(c => c.SuggestedPhrase).ToList();
        var words = session.Messages.SelectMany(m => m.Words ?? []).DistinctBy(w => w.Word.ToLowerInvariant()).ToList();
        var friend = new CastView(_viewModel.Partner, 120) { HorizontalOptions = LayoutOptions.Center };
        friend.Loaded += (_, _) => _ = friend.ReactAsync(CastMood.Happy, 2000);
        var stack = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children = { friend, Line(string.Format(AppStrings.DaNoiCauFormat, session.TurnCount), "VfHeading") }
        };
        foreach (var fix in fixes)
        {
            stack.Add(new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { Line(fix.SuggestedPhrase, "VfLabel"), Line(fix.ExplanationVi, "VfCaption") } } });
        }

        if (fixes.Count == 0) stack.Add(Line(AppStrings.KhongCoLoiNao, "VfBody"));
        if (words.Count > 0)
        {
            stack.Add(Line(string.Join(" · ", words.Select(w => $"{w.Word}: {w.MeaningVi}")), "VfBody"));
            var save = new PrimaryButton { Text = string.Format(AppStrings.LuuTuFormat, words.Count) };
            save.Command = Safely.Command(async () =>
            {
                save.IsEnabled = false;
                await _viewModel.SaveWordsAsync(words);
                Overlays.Toast(AppStrings.DaLuuVaoBoThe);
            });
            stack.Add(save);
        }

        await Overlays.SheetAsync(AppStrings.TongKetTroChuyen, null, stack);

        static Label Line(string text, string style)
        {
            var label = new Label { Text = text };
            label.SetDynamicResource(StyleProperty, style);
            return label;
        }
    }

    private static IVfOverlayService Overlays => IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>();

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (_call.InCall) Safely.Run(_call.HangUpAsync);
        _viewModel.StopListening();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!_call.InCall) return base.OnBackButtonPressed();
        Safely.Run(_call.HangUpAsync);
        return true;
    }

    /// <summary>Tin mới nằm dưới cùng; đợi bố cục xong mới biết cuộn tới đâu.</summary>
    private void ShowLatest() => Safely.Run(() => ShowLatestAsync());

    private async Task ShowLatestAsync()
    {
        await Task.Delay(120);
        if (Chat.Content is null || Chat.ContentSize.Height <= Chat.Height) return;
        await Chat.ScrollToAsync(0, Chat.ContentSize.Height - Chat.Height, !Motion.Reduced);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
