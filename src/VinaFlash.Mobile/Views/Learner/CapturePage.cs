using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Capture;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Tra và lưu chữ ngay trong app, và chỉ cách bắt chữ từ app khác trên máy này.</summary>
public sealed class CapturePage : RoundPage
{
    private bool _counted;

    public CapturePage() : base(AppStrings.BatChu) => Build();

    private void Build()
    {
        if (ShowClosed(LearnerFeatures.Capture)) return;
        var result = new CaptureView();
        var entry = new Entry { Placeholder = AppStrings.GoHoacDanChu, ReturnType = ReturnType.Search, MaxLength = CaptureText.MaxLength, FontSize = DesignTokens.FontBody, MinimumHeightRequest = 48 };
        SemanticProperties.SetDescription(entry, AppStrings.GoHoacDanChu);
        var find = Safely.Command(async () =>
        {
            if (string.IsNullOrWhiteSpace(entry.Text)) return;
            if (!_counted) await Service<CaptureService>().OpenedAsync();
            _counted = true;
            await result.LookAsync(entry.Text);
        });
        entry.ReturnCommand = find;

        var views = new List<View>();
#if ANDROID
        views.Add(new SurfaceCard { Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(AppStrings.BatChuTuAppKhac, "VfHeading"), Styled(AppStrings.BatChuAndroid, "VfBody") } } });
#elif WINDOWS
        views.Add(HotkeyCard());
#endif
        views.AddRange([new SectionHeader { Title = AppStrings.TraNgayODay }, entry.Framed(), new PrimaryButton { Text = AppStrings.TraTu, Command = find }, result, Styled(AppStrings.BatChuRiengTu, "VfCaption")]);
        Show([.. views]);
    }

#if WINDOWS
    private View HotkeyCard()
    {
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(AppStrings.BatChuTuAppKhac, "VfHeading") } };
        string key = Platforms.Windows.CaptureHotkey.Key;
        stack.Add(Styled(key.Length == 0 ? AppStrings.PhimTatDangTat : string.Format(AppStrings.BatChuWindowsFormat, key), "VfBody"));
        if (key.Length > 0 && !Platforms.Windows.CaptureHotkey.Works) stack.Add(Styled(AppStrings.PhimTatBiTrung, "VfBody"));
        stack.Add(Styled(AppStrings.PhimTatKhiMo, "VfCaption"));
        stack.Add(new OutlinedButton { Text = AppStrings.DoiPhimTat, Tone = ComponentTone.Accent, Command = Safely.Command(PickKeyAsync) });
        return new SurfaceCard { Content = stack };
    }

    private async Task PickKeyAsync()
    {
        var overlay = Service<IVfOverlayService>();
        var list = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        foreach (string key in Platforms.Windows.CaptureHotkey.Choices)
        {
            list.Add(new AnswerOption
            {
                Text = key.Length == 0 ? AppStrings.TatPhimTat : string.Format(AppStrings.PhimTatFormat, key),
                State = key == Platforms.Windows.CaptureHotkey.Key ? AnswerOptionState.Selected : AnswerOptionState.Default,
                Command = Safely.Command(async () =>
                {
                    Platforms.Windows.CaptureHotkey.Change(key);
                    await overlay.CloseSheetAsync();
                })
            });
        }

        await overlay.SheetAsync(AppStrings.DoiPhimTat, null, list);
        Build();
    }
#endif
}
