using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Bảng âm tiếng Anh: chạm một âm để nghe từ mẫu và xem cách đặt miệng; "Luyện tai" hỏi những âm còn yếu.</summary>
public sealed class SoundsPage : VfPage
{
    private const int Columns = 3;
    private const string ProgressKey = "speech_sound_marks";

    private readonly ITextToSpeechService _speech = Service<ITextToSpeechService>();
    private readonly List<SoundTile> _tiles = [];
    private readonly Label _summary = Styled(string.Empty, "VfCaption");
    private readonly VfProgressBar _bar = new() { Tone = ComponentTone.Accent };
    private SurfaceCard? _open;

    public SoundsPage() : base(AppStrings.BangAm, back: true)
    {
        _summary.HorizontalTextAlignment = TextAlignment.Center;
        var title = Styled(AppStrings.NgheRaTungAm, "VfTitle");
        title.HorizontalTextAlignment = TextAlignment.Center;
        Body.Add(new SurfaceCard
        {
            Content = new VerticalStackLayout
            {
                Spacing = DesignTokens.Space12,
                Children =
                {
                    new FlashyView(96, FlashyMood.Listen) { HorizontalOptions = LayoutOptions.Center },
                    title, _summary, _bar,
                    new PrimaryButton { Text = AppStrings.LuyenTai, IsShiny = true, Tone = ComponentTone.Accent, Command = new Command(() => Go("sound-quiz")) }
                }
            }
        });
        Family(AppStrings.NguyenAm, SoundFamily.Vowel);
        Family(AppStrings.NguyenAmDoi, SoundFamily.Diphthong);
        Family(AppStrings.PhuAm, SoundFamily.Consonant);
    }

    public static SoundProgress LoadProgress() => SoundProgress.Parse(Preferences.Default.Get(ProgressKey, string.Empty));

    public static void SaveProgress(SoundProgress progress) => Preferences.Default.Set(ProgressKey, progress.ToString());

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var progress = LoadProgress();
        foreach (var tile in _tiles) tile.Marks = progress.Of(tile.Sound);
        _summary.Text = string.Format(AppStrings.AmDaVungFormat, progress.Mastered, SpeechSounds.All.Count);
        _bar.Progress = (double)SpeechSounds.All.Sum(progress.Of) / (SpeechSounds.All.Count * SoundProgress.Full);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _speech.Stop();
    }

    private void Family(string title, SoundFamily family)
    {
        Body.Add(new SectionHeader { Title = title });
        foreach (var row in SpeechSounds.All.Where(s => s.Family == family).Chunk(Columns))
        {
            var line = new Grid { ColumnSpacing = DesignTokens.Space8 };
            for (int i = 0; i < Columns; i++) line.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var detail = new SurfaceCard { IsVisible = false };
            for (int i = 0; i < row.Length; i++)
            {
                var sound = row[i];
                var tile = new SoundTile(sound);
                tile.Command = new Command(() => Open(tile, detail));
                _tiles.Add(tile);
                line.Add(tile, i);
            }

            Body.Add(line);
            Body.Add(detail);
        }
    }

    /// <summary>Đọc từ mẫu và mở phần giải thích ngay dưới hàng vừa chạm.</summary>
    private void Open(SoundTile tile, SurfaceCard detail)
    {
        Speak(tile.Sound.Word);
        foreach (var other in _tiles) other.IsOpen = other == tile;
        if (_open is { } old && old != detail) old.IsVisible = false;
        _open = detail;

        var tip = Styled(tile.Sound.Tip, "VfBody");
        var pair = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (string word in new[] { tile.Sound.Word, tile.Sound.Rival })
        {
            pair.Add(new OutlinedButton { Text = word, IsContent = true, IsCompact = true, Tone = ComponentTone.Accent, IconSource = VfIcons.Speaker, Margin = new Thickness(0, 0, DesignTokens.Space8, 0), Command = new Command(() => Speak(word)) });
        }

        detail.Content = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { tip, Styled(AppStrings.DeNgheLan, "VfCaption"), pair } };
        bool appearing = !detail.IsVisible;
        detail.IsVisible = true;
        if (appearing) _ = Motion.PopIn(detail, 0.94);
    }

    private void Speak(string word) => _ = _speech.SpeakAsync(word);

    /// <summary>Một ô âm: ký hiệu, từ mẫu và ba vạch tiến bộ. Đang đọc thì ký hiệu nhún theo.</summary>
    private sealed class SoundTile : VfComponent
    {
        private int _marks;
        private bool _isOpen;

        public SoundTile(SpeechSound sound)
        {
            Sound = sound;
            this.OnSpeech(part =>
            {
                if (part?.Text == sound.Word && _isOpen && Content is not null) _ = Motion.Pulse(this, 1.05);
            });
        }

        public SpeechSound Sound { get; }
        public Command? Command { get; set; }

        public int Marks
        {
            get => _marks;
            set
            {
                if (_marks == value) return;
                _marks = value;
                Invalidate();
            }
        }

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (_isOpen == value) return;
                _isOpen = value;
                Invalidate();
            }
        }

        protected override View Build()
        {
            var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(_isOpen ? ComponentTone.Accent : _marks == SoundProgress.Full ? ComponentTone.Warning : ComponentTone.Neutral);
            var symbol = Text(Sound.Symbol, "VfTitle", strong);
            symbol.HorizontalOptions = LayoutOptions.Center;
            // Phông Nunito thiếu vài ký hiệu phát âm; để hệ thống chọn một phông chung cho cả bảng thì các ô mới đều nhau
            symbol.FontFamily = null;
            symbol.FontAttributes = FontAttributes.Bold;
            var word = Text(Sound.Word, "VfCaption");
            word.HorizontalOptions = LayoutOptions.Center;

            var marks = new HorizontalStackLayout { Spacing = 3, HorizontalOptions = LayoutOptions.Center };
            for (int i = 0; i < SoundProgress.Full; i++)
            {
                marks.Add(new BoxView { WidthRequest = 16, HeightRequest = 5, CornerRadius = DesignTokens.RadiusRound, Color = i < _marks ? ThemeTokenHelper.Get("GoldLight") : ThemeTokenHelper.Themed("DisabledBg") });
            }

            var card = Box(new VerticalStackLayout { Spacing = DesignTokens.Space4, VerticalOptions = LayoutOptions.Center, Children = { symbol, word, marks } }, soft, border, DesignTokens.RadiusCard);
            card.Padding = new Thickness(DesignTokens.Space4, DesignTokens.Space12);
            return Tappable(card, string.Format(AppStrings.OAmFormat, Sound.Word, _marks, SoundProgress.Full), () => Command?.Execute(null));
        }

        protected override View BuildSkeleton() => Block(-1, 88, DesignTokens.RadiusCard);
    }
}
