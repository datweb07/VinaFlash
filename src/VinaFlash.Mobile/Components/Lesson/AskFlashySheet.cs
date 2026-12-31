using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Components;

/// <summary>Vì sao mình sai câu này: Flashy giải thích, hỏi thêm được. Lỗi mạng hay hết lượt thì chỉ báo một dòng, bài học không bị ảnh hưởng.</summary>
public static class AskFlashySheet
{
    public static Task ShowAsync(ExerciseDto exercise, string answer)
    {
        var services = IPlatformApplication.Current!.Services;
        var api = services.GetRequiredService<IApiClient>();
        var flashy = new FlashyView(96) { HorizontalOptions = LayoutOptions.Center };
        var talk = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        var bones = new SkeletonBox { BoxHeight = 72 };
        var left = Line(string.Empty, "VfCaption");
        var entry = new Entry { Placeholder = AppStrings.HoiThemVeCau, MaxLength = 200, ReturnType = ReturnType.Send };
        entry.SetDynamicResource(VisualElement.StyleProperty, "FormEntryStyle");
        var field = new Border { Content = entry };
        field.SetDynamicResource(VisualElement.StyleProperty, "InputWrapperStyle");
        var send = new PrimaryButton { Text = AppStrings.Gui };
        var ask = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], IsVisible = false };
        ask.Add(field);
        ask.Add(send, 1);

        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { flashy, talk, bones, ask, left } };
        bool busy = false;
        send.Command = Safely.Command(() => AskAsync(entry.Text));
        entry.Completed += (_, _) => Safely.Run(() => AskAsync(entry.Text));
        stack.Loaded += (_, _) => Safely.Run(() => AskAsync(null));
        return services.GetRequiredService<IVfOverlayService>().SheetAsync(AppStrings.ViSaoSai, null, stack);

        async Task AskAsync(string? question)
        {
            question = question?.Trim();
            if (busy || question?.Length == 0) return;
            busy = true;
            try
            {
                if (question is not null)
                {
                    talk.Add(Line($"{AppStrings.Ban}: {question}", "VfLabel"));
                    entry.Text = string.Empty;
                }

                bones.IsVisible = true;
                var reply = await AiConsent.WithAsync(() => api.ExplainExerciseAsync(new AiExplainRequest(exercise.Id, answer, question)));
                bones.IsVisible = false;
                if (reply.Value is not { } done)
                {
                    talk.Add(Line(reply.UserMessage(AppStrings.BanThuLaiSau), "VfBody"));
                    return;
                }

                talk.Add(Said(done.TextVi, question));
                _ = flashy.PlayAsync(FlashyMood.Encourage);
                ask.IsVisible = done.Quota.TurnsRemainingToday > 0;
                left.Text = string.Format(AppStrings.ConLuotHomNayFormat, done.Quota.TurnsRemainingToday, done.Quota.DailyTurnLimit);
            }
            finally
            {
                busy = false;
            }
        }

        // Bảng này đang mở nên không mở thêm bảng chọn lý do được: các lý do xổ ra ngay dưới câu
        View Said(string text, string? question)
        {
            var words = Line(text, "VfBody");
            var why = new VerticalStackLayout { Spacing = DesignTokens.Space8, IsVisible = false };
            var report = new OutlinedButton { Text = AppStrings.BaoAiNut, IsCompact = true, IsTextOnly = true, HorizontalOptions = LayoutOptions.Start };
            report.Command = new Command(() => why.IsVisible = !why.IsVisible);
            why.Add(Line(AppStrings.BaoAiHoi, "VfLabel"));
            foreach (var (reason, label) in AiReporting.Reasons)
            {
                why.Add(new OutlinedButton
                {
                    Text = label, IsCompact = true, Tone = ComponentTone.Accent,
                    Command = Safely.Command(async () =>
                    {
                        why.IsEnabled = false;
                        bool sent = await AiReporting.SendAsync(new CreateAiReportRequest(reason, ExerciseId: exercise.Id, Text: text, Asked: question ?? answer));
                        why.IsEnabled = true;
                        if (!sent) return;
                        words.Text = AppStrings.BaoAiDaAn;
                        report.IsVisible = why.IsVisible = false;
                    })
                });
            }

            return new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { words, report, why } };
        }
    }

    private static Label Line(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(VisualElement.StyleProperty, style);
        return label;
    }
}
