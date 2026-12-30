using System.ComponentModel;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>Từ mới của bài, thu gọn dưới màn tổng kết; mở ra để xem và lưu vào bộ ôn tập.</summary>
public sealed class VocabularyCard : ContentView
{
    private readonly LessonPlayerViewModel _lesson;
    private readonly VerticalStackLayout _words = new() { Spacing = DesignTokens.Space12, IsVisible = false };
    private readonly OutlinedButton _toggle;
    private readonly Label _saved = Line(string.Empty, "VfCaption");

    public VocabularyCard(LessonPlayerViewModel lesson)
    {
        _lesson = lesson;
        _toggle = new OutlinedButton { Text = Closed, IsTextOnly = true, Command = new Command(Toggle) };
        foreach (var word in lesson.LessonVocabulary)
        {
            var row = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space8 };
            row.Add(new WordPicture(word.FrontText, word.BackText, 48));
            row.Add(new VerticalStackLayout { Children = { Line(word.FrontText, "VfHeading"), Line(word.BackText, "VfBody") } }, 1);
            var sound = Line(word.Phonetic ?? string.Empty, "VfCaption");
            sound.VerticalOptions = LayoutOptions.Center;
            row.Add(sound, 2);
            _words.Add(row);
        }

        _words.Add(new OutlinedButton { Text = AppStrings.LuuTuMoiVaoOnTap, Tone = ComponentTone.Accent, Command = lesson.AddVocabularyToFlashcardsCommand });
        _words.Add(_saved);
        Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { _toggle, _words } };
        Loaded += (_, _) => _lesson.PropertyChanged += OnLessonChanged;
        Unloaded += (_, _) => _lesson.PropertyChanged -= OnLessonChanged;
    }

    private string Closed => string.Format(AppStrings.XemTuVungFormat, _lesson.LessonVocabulary.Count);

    private void Toggle()
    {
        _words.IsVisible = !_words.IsVisible;
        _toggle.Text = _words.IsVisible ? AppStrings.AnBot : Closed;
        if (_words.IsVisible) _ = Motion.SlideUp(_words, DesignTokens.Space12);
    }

    private void OnLessonChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LessonPlayerViewModel.VocabularyAddedMessage)) _saved.Text = _lesson.VocabularyAddedMessage;
    }

    private static Label Line(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }
}
