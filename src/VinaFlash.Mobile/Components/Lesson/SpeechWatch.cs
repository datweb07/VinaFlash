using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Components;

/// <summary>Báo cho component biết máy đang đọc câu nào, tới chữ nào. Không giữ trang đã đóng lại trong bộ nhớ.</summary>
internal static class SpeechWatch
{
    // Khóa yếu, cùng cách với DesignTheme: bộ đọc sống suốt đời app nên không được trỏ thẳng tới trang
    private static readonly LivingViews<List<Action<SpokenPart?>>> Listeners = new();
    private static bool _listening;

    /// <summary><paramref name="heard"/> nhận null khi đọc xong hoặc bị dừng; luôn chạy trên luồng giao diện.</summary>
    public static void OnSpeech(this VisualElement view, Action<SpokenPart?> heard)
    {
        var ears = Listeners.Of(view);
        ears.Clear();
        ears.Add(heard);
        if (_listening || IPlatformApplication.Current?.Services.GetService<ITextToSpeechService>() is not { } speech) return;
        _listening = true;
        speech.Speaking += part => MainThread.BeginInvokeOnMainThread(() =>
        {
            foreach (var shown in Listeners.Shown()) shown.ForEach(hear => hear(part));
        });
    }
}

/// <summary>Câu có thể nghe đọc: máy đọc tới từ nào thì từ đó đổi màu. Máy không báo vị trí thì câu đứng yên như nhãn thường.</summary>
public sealed class SpokenLabel : Label
{
    public static readonly BindableProperty SentenceProperty = BindableProperty.Create(nameof(Sentence), typeof(string), typeof(SpokenLabel), string.Empty,
        propertyChanged: (b, _, _) => ((SpokenLabel)b).Rest());

    private bool _lit;

    public SpokenLabel() => this.OnSpeech(Follow);

    /// <summary>Dùng thay cho Text: lúc tô từng từ nhãn phải tự đổi Text, không để ràng buộc dữ liệu bị mất.</summary>
    public string Sentence { get => (string)GetValue(SentenceProperty); set => SetValue(SentenceProperty, value); }

    /// <summary>Nhãn chứa cả đoạn mà máy đọc từng câu: tô đúng câu đang đọc trong đoạn. Chỉ bật cho lời đang được đọc.</summary>
    public bool HasParts { get; set; }

    private void Follow(SpokenPart? part)
    {
        string text = Sentence?.Trim() ?? string.Empty;
        int from = part is null ? -1 : HasParts ? text.IndexOf(part.Text, StringComparison.Ordinal) : part.Text == text ? 0 : -1;
        if (part is null || from < 0)
        {
            if (_lit) Rest();
            return;
        }

        part = part with { Start = part.Start + from };
        if (part.Length <= 0 || part.Start < 0 || part.Start + part.Length > text.Length) return;
        _lit = true;
        var words = new FormattedString();
        int end = part.Start + part.Length;
        Add(text[..part.Start], "SecondaryText");
        Add(text[part.Start..end], "Secondary", underline: true);
        Add(text[end..], "TextPrimary");
        FormattedText = words;

        void Add(string run, string color, bool underline = false)
        {
            if (run.Length == 0) return;
            // Android không truyền phông và cỡ chữ của nhãn xuống từng đoạn, phải ghi rõ
            words.Spans.Add(new Span
            {
                Text = run, FontFamily = FontFamily, FontSize = FontSize, TextColor = ThemeTokenHelper.Themed(color),
                TextDecorations = underline ? TextDecorations.Underline : TextDecorations.None
            });
        }
    }

    private void Rest()
    {
        _lit = false;
        FormattedText = null;
        Text = Sentence?.Trim() ?? string.Empty;
    }
}
