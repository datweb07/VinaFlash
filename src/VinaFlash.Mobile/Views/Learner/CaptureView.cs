using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Capture;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Kết quả tra của một đoạn chữ: nghĩa, cách đọc, nút lưu. Dùng trong app và trong cửa sổ nhỏ trên Windows.</summary>
public sealed class CaptureView : VerticalStackLayout
{
    private readonly CaptureService _capture = IPlatformApplication.Current!.Services.GetRequiredService<CaptureService>();
    private int _turn;

    public CaptureView() => Spacing = DesignTokens.Space12;

    public async Task LookAsync(string? text)
    {
        int turn = ++_turn;
        Clear();
        if (string.IsNullOrWhiteSpace(text))
        {
            Add(Styled(AppStrings.ChuaChepChuNao, "VfBody"));
            Announcer.Say(AppStrings.ChuaChepChuNao);
            return;
        }

        Add(Styled(AppStrings.DangTra, "VfCaption"));
        var found = await _capture.LookAsync(text);
        if (turn != _turn) return; // đã hỏi chữ khác trong lúc chờ
        Clear();
        if (found.Hits.Count == 0) Add(Styled(AppStrings.KhongThayTu, "VfBody"));
        foreach (var hit in found.Hits) Add(Hit(hit));
        if (found.More) Add(Styled(AppStrings.ConTuKhac, "VfCaption"));
        Announcer.Say(found.Hits.Count == 0 ? AppStrings.KhongThayTu : $"{found.Hits[0].Entry.Word}: {found.Hits[0].Entry.Short}");
    }

    private SurfaceCard Hit(CaptureHit hit)
    {
        var services = IPlatformApplication.Current!.Services;
        var body = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        var head = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        head.Add(Styled($"{hit.Entry.Word} {hit.Entry.Phonetic}", "VfTitle"));
        head.Add(new VfIconButton { IconSource = VfIcons.Speaker, Description = string.Format(AppStrings.NgheCauFormat, hit.Entry.Word), Command = Safely.Command(() => services.GetRequiredService<ITextToSpeechService>().SpeakAsync(hit.Entry.Word)) }, 1);
        body.Add(head);
        foreach (var sense in hit.Entry.Senses.Take(3)) body.Add(Styled(sense.Meaning, "VfBody"));
        if (hit.Sentence.Length > 0) body.Add(Styled(hit.Sentence, "VfCaption"));
        if (hit.Saved) body.Add(Styled(AppStrings.DaCoTrongThe, "VfCaption"));
        else
        {
            OutlinedButton save = null!;
            save = new OutlinedButton
            {
                Text = AppStrings.LuuTu, IsCompact = true, Tone = ComponentTone.Accent, HorizontalOptions = LayoutOptions.Start,
                Command = Safely.Command(async () =>
                {
                    save.IsEnabled = false;
                    save.Text = await _capture.SaveAsync(hit) ? AppStrings.DaLuuTu : AppStrings.DaCoTrongThe;
                    SemanticProperties.SetDescription(save, $"{save.Text}: {hit.Entry.Word}");
                    Announcer.Say(save.Text);
                    services.GetRequiredService<IAutoSyncCoordinator>().ScheduleSync();
                })
            };
            SemanticProperties.SetDescription(save, string.Format(AppStrings.LuuMotTuFormat, hit.Entry.Word));
            body.Add(save);
        }

        return new SurfaceCard { Content = body };
    }

    private static Label Styled(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }
}
