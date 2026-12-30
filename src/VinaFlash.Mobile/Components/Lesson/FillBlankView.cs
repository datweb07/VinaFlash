using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>Câu điền từ: chỗ trống là đường gạch chân nằm trong dòng chữ, từ bay lên đúng chỗ đó.</summary>
public sealed class FillBlankView : ContentView
{
    public static readonly BindableProperty FillProperty = BindableProperty.Create(nameof(Fill), typeof(BlankFill), typeof(FillBlankView),
        propertyChanged: (b, old, now) => ((FillBlankView)b).Swap((BlankFill?)old, (BlankFill?)now));

    private readonly List<Slot> _slots = [];
    private FlexLayout? _sentence, _bank;
    private WordTokenItem? _dragged;

    public FillBlankView() => this.OnDesignThemeChanged(Build);

    public BlankFill? Fill { get => (BlankFill?)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    /// <summary>Lớp nền để từ bay qua, thường là lưới gốc của trang.</summary>
    public Grid? Stage { get; set; }

    /// <summary>Điền đúng: từng từ vừa điền nhảy lên lần lượt.</summary>
    public Task CelebrateAsync() =>
        Task.WhenAll(_slots.Select((slot, i) => Motion.Hop(slot, 16, VinaFlash.Application.Effects.HopWave.DelayOf(i, _slots.Count))));

    /// <summary>Bấm Enter (hoặc Xong trên bàn phím ảo) trong ô đang gõ.</summary>
    public event Action? Submitted;

    public Task ShakeAsync() => _sentence is { } sentence ? Motion.Shake(sentence) : Task.CompletedTask;

    private void Swap(BlankFill? old, BlankFill? now)
    {
        if (old is not null) old.Graded -= Paint;
        if (now is not null) now.Graded += Paint;
        Build();
    }

    private void Build()
    {
        _slots.Clear();
        _sentence = _bank = null;
        Content = null;
        if (Fill is not { } fill) return;

        _sentence = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Center, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };
        foreach (var chunk in fill.Sentence.Chunks)
        {
            var row = new HorizontalStackLayout { Margin = new Thickness(0, 0, DesignTokens.Space8, DesignTokens.Space8) };
            foreach (var piece in chunk) row.Add(piece.Blank < 0 ? Text(piece.Text) : AddSlot(fill, piece.Blank));
            FlexLayout.SetShrink(row, 0);
            _sentence.Add(row);
        }

        var page = new VerticalStackLayout { Spacing = DesignTokens.Space32 };
        // Trình đọc màn hình nghe trọn câu một lần, rồi tới từng chỗ trống
        var whole = new Grid { _sentence };
        SemanticProperties.SetDescription(whole, string.Join(' ', fill.Sentence.Chunks.Select(c => string.Concat(c.Select(p => p.Blank < 0 ? p.Text : AppStrings.ChoTrong)))));
        page.Add(whole);

        if (!fill.IsTyping)
        {
            _bank = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Center };
            foreach (var token in fill.Bank) _bank.Add(Tile(token));
            var area = new Grid { BackgroundColor = Colors.Transparent, Children = { _bank } };
            area.GestureRecognizers.Add(Drop(() =>
            {
                int at = _slots.FindIndex(s => fill[s.Blank] == _dragged);
                if (at >= 0) Take(at, fly: false);
            }));
            page.Add(area);
        }

        Content = page;
        Paint();
    }

    private static Label Text(string text)
    {
        var label = new Label { Text = text, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontTitle, LineBreakMode = LineBreakMode.NoWrap, VerticalTextAlignment = TextAlignment.Center, TextColor = ThemeTokenHelper.Themed("TextPrimary") };
        AutomationProperties.SetIsInAccessibleTree(label, false);
        return label;
    }

    private Slot AddSlot(BlankFill fill, int blank)
    {
        var slot = new Slot(fill, blank);
        slot.Submitted += () => Submitted?.Invoke();
        _slots.Add(slot);
        if (fill.IsTyping) return slot;

        slot.AutomationId = "the_Blank";
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Take(_slots.IndexOf(slot), fly: true);
        slot.GestureRecognizers.Add(tap);
        slot.GestureRecognizers.Add(Drag(() => fill[blank]));
        slot.GestureRecognizers.Add(Drop(() =>
        {
            if (_dragged is not { } token || fill[blank] == token) return;
            int from = _slots.FindIndex(s => fill[s.Blank] == token);
            if (from >= 0) Take(from, fly: false);
            Put(slot, token, null);
        }));
        return slot;
    }

    private WordTile Tile(WordTokenItem token)
    {
        var tile = new WordTile { BindingContext = token, Margin = new Thickness(DesignTokens.Space4, 0, DesignTokens.Space4, DesignTokens.Space12) };
        tile.Tapped += (_, _) =>
        {
            if (Fill is { } fill && _slots.Count > 0) Put(_slots[fill.NextBlank], token, tile);
        };
        tile.GestureRecognizers.Add(Drag(() => token.IsSelected ? null : token));
        return tile;
    }

    private DragGestureRecognizer Drag(Func<WordTokenItem?> pick)
    {
        var drag = new DragGestureRecognizer { CanDrag = true };
        drag.DragStarting += (_, e) =>
        {
            _dragged = Fill is { IsLocked: false } ? pick() : null;
            if (_dragged is null) e.Cancel = true;
            else e.Data.Text = _dragged.Word;
        };
        drag.DropCompleted += (_, _) => _dragged = null;
        return drag;
    }

    private static DropGestureRecognizer Drop(Action dropped)
    {
        var drop = new DropGestureRecognizer { AllowDrop = true };
        drop.DragOver += (_, e) => e.AcceptedOperation = DataPackageOperation.Copy;
        drop.Drop += (_, e) =>
        {
            e.Handled = true;
            dropped();
        };
        return drop;
    }

    /// <summary>Đưa từ lên chỗ trống; chỗ đó đang có từ thì từ cũ bay về cùng lúc.</summary>
    private void Put(Slot slot, WordTokenItem token, VisualElement? from)
    {
        if (Fill is not { IsLocked: false } fill || token.IsSelected) return;
        if (fill[slot.Blank] is not null) Take(_slots.IndexOf(slot), fly: true, announce: false);
        Move(from, token.Word, () =>
        {
            fill.Put(slot.Blank, token);
            slot.Refresh();
        }, () => slot.Word);
        SemanticScreenReader.Default.Announce(string.Format(AppStrings.DaDienTuFormat, token.Word));
    }

    private void Take(int index, bool fly, bool announce = true)
    {
        if (Fill is not { IsLocked: false } fill || fill[_slots[index].Blank] is not { } token) return;
        var slot = _slots[index];
        Move(fly ? slot.Word : null, slot.Word.Text, () =>
        {
            fill.Take(slot.Blank, quiet: !announce);
            slot.Refresh();
        }, () => _bank?.Children.OfType<WordTile>().FirstOrDefault(t => t.BindingContext == token));
        if (announce) SemanticScreenReader.Default.Announce(string.Format(AppStrings.DaBoTuFormat, token.Word));
    }

    private void Move(VisualElement? from, string word, Action change, Func<VisualElement?> landing)
    {
        if (from is null || Stage is null) change();
        else _ = WordFlight.PlayAsync(Stage, from, word, change, landing);
    }

    private void Paint()
    {
        foreach (var slot in _slots) slot.Paint();
    }

    /// <summary>Một chỗ trống: chữ nằm trên đường gạch chân, đường này co giãn theo từ.</summary>
    private sealed class Slot : Grid
    {
        private const double Empty = 88;

        private readonly BlankFill _fill;
        private readonly BoxView _line = new() { HeightRequest = 3, CornerRadius = DesignTokens.RadiusRound, VerticalOptions = LayoutOptions.End, InputTransparent = true };
        private readonly Entry? _entry;

        public Slot(BlankFill fill, int blank)
        {
            _fill = fill;
            Blank = blank;
            BackgroundColor = Colors.Transparent;
            MinimumHeightRequest = DesignTokens.SizeTouchTarget;
            WidthRequest = Empty;
            Word = Text(fill.Word(blank));
            Word.HorizontalTextAlignment = TextAlignment.Center;
            Word.InputTransparent = true;
            Add(_line);
            if (fill.IsTyping)
            {
                Word.IsVisible = false;
                _entry = new Entry { Text = fill.Word(blank), FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontTitle, HorizontalTextAlignment = TextAlignment.Center, MaxLength = 40, BackgroundColor = Colors.Transparent, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false };
                SemanticProperties.SetDescription(_entry, AppStrings.ChoTrong);
                _entry.Completed += (_, _) => Submitted?.Invoke();
                _entry.TextChanged += (_, e) =>
                {
                    fill.Type(blank, e.NewTextValue);
                    Stretch(e.NewTextValue);
                };
                _entry.HandlerChanged += (_, _) => _entry.TypeEnglish();
                Add(_entry);
            }
            else Add(Word);

            Describe();
            Loaded += (_, _) => Stretch(fill.Word(blank));
        }

        public event Action? Submitted;

        public int Blank { get; }
        public Label Word { get; }

        public void Refresh()
        {
            Word.Text = _fill.Word(Blank);
            Stretch(Word.Text);
            Describe();
        }

        private void Describe()
        {
            if (_entry is not null) return;
            string word = _fill.Word(Blank);
            SemanticProperties.SetDescription(this, word.Length == 0 ? AppStrings.ChoTrong : string.Format(AppStrings.ChoTrongDaDienFormat, word));
        }

        private void Stretch(string? text)
        {
            double to = Empty;
            if (!string.IsNullOrEmpty(text))
            {
                var ruler = _entry is null ? Word : Ruler(text);
                to = Math.Max(Empty, ruler.Measure(double.PositiveInfinity, double.PositiveInfinity).Width + DesignTokens.Space24);
            }

            if (Math.Abs(to - WidthRequest) > 0.5) _ = Motion.Value(this, "stretch", WidthRequest, to, MotionTokens.Standard, w => WidthRequest = w, Easing.CubicOut);
        }

        // Ô gõ tự cuộn chữ nên không cho biết chữ dài bao nhiêu; đo bằng nhãn ẩn cùng phông
        private Label Ruler(string text)
        {
            if (Word.Parent is null) Add(Word);
            Word.IsVisible = true;
            Word.Opacity = 0;
            Word.Text = text;
            return Word;
        }

        public void Paint()
        {
            var tone = _fill.State switch { AnswerOptionState.Correct => ComponentTone.Success, AnswerOptionState.Wrong => ComponentTone.Error, _ => ComponentTone.Accent };
            var (_, text, border) = ThemeTokenHelper.GetTonePalette(tone);
            Word.TextColor = text;
            _line.Color = _fill.IsLocked ? border : ThemeTokenHelper.Themed("TextMuted");
            if (_entry is null) return;
            _entry.TextColor = text;
            _entry.IsReadOnly = _fill.IsLocked;
        }
    }
}
