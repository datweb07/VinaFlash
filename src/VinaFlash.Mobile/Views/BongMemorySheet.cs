using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Bông nhớ gì về bạn: xem từng điều, quên một điều, quên hết, tắt hẳn.</summary>
internal sealed class BongMemorySheet
{
    private readonly IApiClient _api = IPlatformApplication.Current!.Services.GetRequiredService<IApiClient>();
    private readonly IVfDialogService _dialogs = IPlatformApplication.Current!.Services.GetRequiredService<IVfDialogService>();
    private readonly IVfOverlayService _overlay = IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>();
    private readonly VerticalStackLayout _body = new() { Spacing = DesignTokens.Space8 };

    public async Task ShowAsync()
    {
        var memory = await _api.GetAiMemoryAsync();
        if (memory.Value is not { } now)
        {
            _overlay.Toast(memory.UserMessage(AppStrings.BongKhongMoLen), ToastTone.Error);
            return;
        }

        Fill(now);
        await _overlay.SheetAsync(AppStrings.BongTriNho, AppStrings.BongTriNhoMoTa, new ScrollView { Content = _body, MaximumHeightRequest = 420 });
    }

    private void Fill(AiMemoryDto now)
    {
        _body.Clear();
        _body.Add(BongPage.Switch(VfIcons.BongMemory, AppStrings.BongTriNhoBat, null, now.IsOn, on => Safely.Run(() => TurnAsync(now, on))));
        if (now.Items.Count == 0) _body.Add(Line(now.IsOn ? AppStrings.BongTriNhoTrong : AppStrings.BongTriNhoTat, "VfBody"));
        foreach (var fact in now.Items)
        {
            var row = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space8 };
            var text = Line(fact.Text, "VfBody");
            text.VerticalOptions = LayoutOptions.Center;
            row.Add(text);
            var forget = new VfIconButton { IconSource = VfIcons.Close, Description = $"{AppStrings.BongQuenDieuNay}: {fact.Text}" };
            forget.Clicked += (_, _) => Safely.Run(() => ForgetAsync(now, fact.Id));
            row.Add(forget, 1);
            _body.Add(row);
        }

        if (now.Items.Count > 1) _body.Add(new OutlinedButton { Text = AppStrings.BongQuenHet, Tone = ComponentTone.Error, Command = Safely.Command(() => ForgetAsync(now, null)) });
    }

    private async Task TurnAsync(AiMemoryDto now, bool on)
    {
        if (!on && now.Items.Count > 0 && !await _dialogs.ConfirmAsync(AppStrings.BongTriNhoBat, AppStrings.BongTatNhoHoi, AppStrings.BongTatNhoNut, AppStrings.Cancel, isDanger: true))
        {
            Fill(now);
            return;
        }

        Show(await _api.SetAiMemoryAsync(on), now);
    }

    private async Task ForgetAsync(AiMemoryDto now, Guid? id)
    {
        if (id is null && !await _dialogs.ConfirmAsync(AppStrings.BongQuenHet, AppStrings.BongQuenHetHoi, AppStrings.BongQuenHet, AppStrings.Cancel, isDanger: true)) return;
        var done = await _api.ForgetAiMemoryAsync(id);
        if (done.IsSuccess) Fill(now with { Items = id is null ? [] : [.. now.Items.Where(f => f.Id != id)] });
        else _overlay.Toast(done.UserMessage(AppStrings.BongKhongMoLen), ToastTone.Error);
    }

    private void Show(Result<AiMemoryDto> result, AiMemoryDto before)
    {
        Fill(result.Value ?? before);
        if (!result.IsSuccess) _overlay.Toast(result.UserMessage(AppStrings.BongKhongMoLen), ToastTone.Error);
    }

    private static Label Line(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(VisualElement.StyleProperty, style);
        return label;
    }
}
