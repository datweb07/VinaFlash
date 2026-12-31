using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Plans;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Nói chuyện với Bông. Điện thoại: Bông ở trên, lời ở giữa, ô nhập ở đáy; bàn phím bật lên thì Bông thu nhỏ.
/// Màn hình rộng: Bông bên trái, lời bên phải.
/// </summary>
public sealed class BongPage : ContentPage, IWidePage
{
    private const double WideFrom = 820, MostChat = 720;

    private readonly BongViewModel _talk;
    private readonly BongView _bong = new();
    private readonly Label _state = Styled(string.Empty, "VfBody", center: true);
    private readonly Label _left = Styled(string.Empty, "VfCaption", center: true);
    private readonly View _touch;
    private readonly Grid _stage, _main = new() { RowSpacing = 0 };
    private readonly VerticalStackLayout _lines = new() { Spacing = DesignTokens.Space12, Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space8, DesignTokens.Space16, DesignTokens.Space16) };
    private readonly ScrollView _chat;
    private readonly ScrollView _doorway;
    private readonly HorizontalStackLayout _hints = new() { Spacing = DesignTokens.Space8, Padding = new Thickness(DesignTokens.Space12, 0) };
    private readonly ScrollView _hintBar;
    private readonly Label _notice = Styled(string.Empty, "VfCaption");
    private readonly OutlinedButton _settings = new() { Text = AppStrings.BongMoCaiDat, IsCompact = true };
    private readonly Editor _draft;
    private readonly Border _box;
    private readonly RoundButton _mic, _send;
    private readonly VerticalStackLayout _bar;
    private readonly OutlinedButton _above;
    private readonly VfIconButton _voice = new();
    private readonly ActivityIndicator _busy = new() { IsRunning = false, IsVisible = false, HeightRequest = 24, WidthRequest = 24 };
    private bool _wide, _leaving = true;

    public BongPage(BongViewModel talk)
    {
        BindingContext = _talk = talk;
        Title = AppStrings.Bong;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        _touch = VfComponent.Touchable(_bong, AppStrings.ChamVaoBong, Poke);
        _touch.HorizontalOptions = _touch.VerticalOptions = LayoutOptions.Center;
        _stage = new Grid
        {
            RowDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            Padding = new Thickness(DesignTokens.Space16, 0, DesignTokens.Space16, DesignTokens.Space4)
        };
        _stage.Add(_touch);
        _stage.Add(_state, 0, 1);
        _stage.Add(_left, 0, 2);

        _above = new OutlinedButton { Text = AppStrings.BongLoiCu, IsCompact = true, IsTextOnly = true, IsVisible = false, HorizontalOptions = LayoutOptions.Center, Command = talk.ShowOlderCommand };
        _chat = new ScrollView { Content = new VerticalStackLayout { Children = { _above, _lines } } };
        _doorway = new ScrollView { IsVisible = false };

        _draft = new Editor
        {
            FontFamily = "NunitoSemiBold", FontSize = DesignTokens.FontBody, AutoSize = EditorAutoSizeOption.TextChanges,
            BackgroundColor = Colors.Transparent, Placeholder = AppStrings.BongMoiViet, MaximumHeightRequest = 120, MinimumHeightRequest = 44, VerticalTextAlignment = TextAlignment.Center,
            MaxLength = AiTutorPolicyAndGuardEngine.MaxUserMessageLength
        };
        _draft.SetBinding(Editor.TextProperty, new Binding(nameof(BongViewModel.Draft), BindingMode.TwoWay));
        SemanticProperties.SetDescription(_draft, AppStrings.BongMoiViet);
        KeyboardLanguage.SetEnglish(_draft, false);
        EnterSends();
        _box = new Border { Content = _draft, StrokeThickness = DesignTokens.SizeBorder, StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard }, Padding = new Thickness(DesignTokens.Space12, 2), VerticalOptions = LayoutOptions.Center };
        _mic = new RoundButton { Icon = VfIcons.SpeakingOnColor, Size = 52, Command = talk.MicCommand, IsVisible = talk.CanSpeak };
        _send = new RoundButton { Icon = VfIcons.SendOnColor, Size = 52, Tone = ComponentTone.Success, Description = AppStrings.Gui, Command = talk.SendDraftCommand };
        _settings.Command = talk.OpenMicSettingsCommand;

        var typing = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space8, Padding = new Thickness(DesignTokens.Space12, 0) };
        typing.Add(_mic);
        typing.Add(_box, 1);
        typing.Add(_send, 2);
        var telling = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space8, Padding = new Thickness(DesignTokens.Space16, 0) };
        _notice.VerticalOptions = LayoutOptions.Center;
        telling.Add(_notice);
        telling.Add(_settings, 1);
        _hintBar = new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = _hints };
        _bar = new VerticalStackLayout { Spacing = DesignTokens.Space8, Padding = new Thickness(0, DesignTokens.Space8), Children = { telling, _hintBar, typing } };

        _voice.Clicked += (_, _) => _talk.IsMuted = !_talk.IsMuted;
        var more = new VfIconButton { IconSource = VfIcons.More, Description = AppStrings.BongMenu };
        more.Clicked += (_, _) => Safely.Run(MenuAsync);
        var header = new TabHeader { Title = AppStrings.Bong, ShowBack = true, Trailing = new HorizontalStackLayout { Children = { _busy, _voice, more } } };

        // All: bàn phím bật lên thì trang co lại, ô nhập luôn nằm trên bàn phím
        var root = new Grid { SafeAreaEdges = SafeAreaEdges.All, RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        root.Add(header);
        root.Add(_main, 0, 1);
        Content = root;
        Arrange(wide: false);
        _main.SizeChanged += (_, _) => Fit();

        talk.PropertyChanged += OnChanged;
        talk.Lines.CollectionChanged += OnLines;
        talk.Hints.CollectionChanged += (_, _) => ShowHints();
        talk.Felt += _bong.Feel;
        talk.Level += level => _bong.Heard = level;
        talk.Grew += () => Safely.Run(ToEndAsync);
        talk.GrewAbove += reading => Safely.Run(() => reading ? StayAsync() : ToEndAsync());
        this.OnDesignThemeChanged(Paint, painted: true);
        Paint();
        ShowState();
        ShowVoice();
        ShowNotice();
        ShowMic();
    }

    private static Label Styled(string text, string style, bool center = false)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(StyleProperty, style);
        if (center) label.HorizontalTextAlignment = TextAlignment.Center;
        return label;
    }

    private static T Service<T>() where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Bảng chọn đóng lại cũng gọi vào đây; chỉ mở lại khi đã thật sự rời đi
        if (!_leaving) return;
        _leaving = false;
        Service<Application.Effects.SoundGate>().WentToBackground += Hide;
        Safely.Run(_talk.OpenAsync);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (_leaving || Navigation.ModalStack.Count > 0) return;
        _leaving = true;
        Service<Application.Effects.SoundGate>().WentToBackground -= Hide;
        _talk.Leave();
    }

    /// <summary>Thu nhỏ app: im lặng và đóng micro. Mở lại thì phiên vẫn còn nguyên.</summary>
    private void Hide() => MainThread.BeginInvokeOnMainThread(() =>
    {
        _talk.Leave();
        if (!_leaving) Safely.Run(_talk.OpenAsync);
    });

    // ---------------------------------------------------------------- Bố cục

    private void Arrange(bool wide)
    {
        _wide = wide;
        // Hai cột: Bông và lời trạng thái đi liền nhau ở giữa cột, không để chữ rơi xuống đáy cửa sổ
        _stage.VerticalOptions = wide ? LayoutOptions.Center : LayoutOptions.Fill;
        _main.Clear();
        _main.RowDefinitions.Clear();
        _main.ColumnDefinitions.Clear();
        foreach (var view in new View[] { _stage, _chat, _doorway, _bar }) Grid.SetRowSpan(view, 1);
        if (wide)
        {
            _main.ColumnDefinitions = [new(new GridLength(2, GridUnitType.Star)), new(new GridLength(3, GridUnitType.Star))];
            _main.RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)];
            _main.Add(_stage);
            Grid.SetRowSpan(_stage, 2);
            _main.Add(_chat, 1);
            _main.Add(_doorway, 1);
            _main.Add(_bar, 1, 1);
        }
        else
        {
            _main.RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)];
            _main.Add(_stage);
            _main.Add(_chat, 0, 1);
            _main.Add(_doorway, 0, 1);
            _main.Add(_bar, 0, 2);
        }

        _lines.MaximumWidthRequest = _bar.MaximumWidthRequest = MostChat;
    }

    private void Fit()
    {
        double width = _main.Width, height = _main.Height;
        if (width <= 0 || height <= 0) return;
        if (width >= WideFrom != _wide) Arrange(width >= WideFrom);
        double size = _wide ? Math.Min(width * 0.34, height * 0.62) : height < 420 ? 76 : Math.Clamp(height * 0.33, 110, 250);
        (_bong.HeightRequest, _bong.WidthRequest) = (size, size * 180 / 190);
        // Bàn phím đang mở: nhường chỗ cho lời và ô nhập
        _hintBar.IsVisible = _hints.Count > 0 && (_wide || height >= 420);
        Safely.Run(ToEndAsync);
    }

    private void Paint()
    {
        BackgroundColor = ThemeTokenHelper.Themed("Canvas");
        _box.BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated");
        _box.Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border"));
        _draft.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        _draft.PlaceholderColor = ThemeTokenHelper.Themed("TextSecondary");
        _busy.Color = ThemeTokenHelper.Themed("Secondary");
        // Chỉ tô lại, không dựng lại: dựng lại cả cuộc trò chuyện từng làm máy yếu đứng mấy giây mỗi lần đổi nền
        foreach (var (_, paint) in _watched.Values) paint();
        ShowHints();
    }

    private int _scrolls;
    private double? _reading;

    /// <summary>Lời cũ chen vào phía trên thì đẩy trang xuống đúng bấy nhiêu, chỗ đang đọc không nhảy.</summary>
    private async Task StayAsync()
    {
        int mine = ++_scrolls;
        double below = _reading ??= _chat.ContentSize.Height - _chat.ScrollY;
        await Task.Delay(60);
        if (mine != _scrolls) return;
        _reading = null;
        await _chat.ScrollToAsync(0, Math.Max(0, _chat.ContentSize.Height - below), false);
    }

    /// <summary>Tin mới nằm dưới cùng; đợi bố cục xong mới biết cuộn tới đâu. Lời đáp dài hơn chỗ hiện thì dừng ở câu đầu, không để người học phải kéo ngược lên.</summary>
    private async Task ToEndAsync()
    {
        // Nhiều lời, gợi ý, bàn phím và dòng nhắc cùng đổi chỗ một lúc: chờ mọi thứ xếp xong rồi cuộn một lần
        int mine = ++_scrolls;
        _reading = null;
        for (double seen = double.NaN, now = double.NaN; seen != now;)
        {
            seen = now;
            await Task.Delay(60);
            if (mine != _scrolls) return;
            now = _chat.ContentSize.Height - _chat.Height;
        }

        double end = _chat.ContentSize.Height - _chat.Height;
        if (end <= 0) return;
        if (_talk.Lines.LastOrDefault() is { IsMine: false } && _lines.LastOrDefault() is View last) end = Math.Min(end, _lines.Y + last.Y);
        await _chat.ScrollToAsync(0, end, !Motion.Reduced);
    }

    // ---------------------------------------------------------------- Theo trạng thái

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BongViewModel.Doing):
                _bong.Do(_talk.Doing);
                break;
            case nameof(BongViewModel.StateText):
            case nameof(BongViewModel.TurnsLeft):
                ShowState();
                break;
            case nameof(BongViewModel.Door):
            case nameof(BongViewModel.DoorText):
                ShowDoor();
                break;
            case nameof(BongViewModel.HasOlder):
                _above.IsVisible = _talk.HasOlder;
                break;
            case nameof(BongViewModel.IsMuted):
                ShowVoice();
                break;
            case nameof(BongViewModel.Notice):
            case nameof(BongViewModel.MicBlocked):
                ShowNotice();
                Safely.Run(ToEndAsync);
                break;
            case nameof(BongViewModel.IsHearing):
                ShowMic();
                break;
            case nameof(BongViewModel.IsBusy):
                _busy.IsRunning = _busy.IsVisible = _talk.IsBusy && _talk.Door != BongDoor.None;
                break;
        }
    }

    private void ShowState()
    {
        _state.Text = _talk.StateText;
        _left.Text = _talk.TurnsLeft ?? string.Empty;
        _left.IsVisible = _talk.TurnsLeft is not null;
    }

    private void ShowVoice()
    {
        _voice.IconSource = _talk.IsMuted ? VfIcons.VoiceOff : VfIcons.VoiceOn;
        _voice.Description = _talk.IsMuted ? AppStrings.BongBatTieng : AppStrings.BongTatTieng;
    }

    private void ShowNotice()
    {
        _notice.Text = _talk.Notice ?? string.Empty;
        _notice.IsVisible = _talk.Notice is not null;
        _settings.IsVisible = _talk.MicBlocked;
        ((View)_notice.Parent).IsVisible = _notice.IsVisible || _settings.IsVisible;
        if (_talk.Notice is { } said) Announcer.Say(said);
    }

    private void ShowMic()
    {
        _mic.Icon = _talk.IsHearing ? VfIcons.CloseOnDark : VfIcons.SpeakingOnColor;
        _mic.Tone = _talk.IsHearing ? ComponentTone.Error : ComponentTone.Accent;
        _mic.Description = _talk.IsHearing ? AppStrings.Cancel : AppStrings.BongBamDeNoi;
        _draft.IsReadOnly = _talk.IsHearing;
        if (_talk.IsHearing) _draft.Unfocus();
    }

    private void ShowHints()
    {
        _hints.Clear();
        foreach (string hint in _talk.Hints)
        {
            var words = Styled(hint, "VfBody");
            words.MaximumWidthRequest = 280;
            words.LineBreakMode = LineBreakMode.WordWrap;
            AutomationProperties.SetIsInAccessibleTree(words, false);
            var chip = new Border
            {
                Content = words, Padding = new Thickness(DesignTokens.Space12, DesignTokens.Space8), StrokeThickness = DesignTokens.SizeBorder, MinimumHeightRequest = 44,
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard }, Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border")), BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated")
            };
            _hints.Add(VfComponent.Touchable(chip, hint, () => _talk.UseHintCommand.Execute(hint)));
        }

        _hintBar.IsVisible = _hints.Count > 0 && (_wide || _main.Height >= 420);
    }

    private void Poke()
    {
        if (_talk.Doing is BongDoing.Talking || _talk.IsHearing) _talk.PokeCommand.Execute(null);
        else if (_talk.Doing != BongDoing.Asleep) _bong.Show(Greetings[Random.Shared.Next(Greetings.Length)]);
    }

    private static readonly BongFace[] Greetings = [BongFace.Happy, BongFace.Excited, BongFace.Laugh, BongFace.Love, BongFace.Surprised, BongFace.Shy];

    // ---------------------------------------------------------------- Lời

    private void OnLines(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add) _lines.Insert(e.NewStartingIndex, Bubble((BongLine)e.NewItems![0]!));
        else if (e.Action == NotifyCollectionChangedAction.Remove)
        {
            _lines.RemoveAt(e.OldStartingIndex);
            Forget((BongLine)e.OldItems![0]!);
        }
        else
        {
            _lines.Clear();
            foreach (var line in _watched.Keys.ToList()) Forget(line);
            foreach (var line in _talk.Lines) _lines.Add(Bubble(line));
        }
    }

    private readonly Dictionary<BongLine, (PropertyChangedEventHandler Watcher, Action Paint)> _watched = [];

    /// <summary>Lời còn giữ để xem lại, nhưng không được giữ theo cả bong bóng cũ của nó.</summary>
    private void Forget(BongLine line)
    {
        if (_watched.Remove(line, out var kept)) line.PropertyChanged -= kept.Watcher;
    }

    private View Bubble(BongLine line)
    {
        OutlinedButton? again = null;
        VfIconButton? listen = null;
        View? meant = null;
        Label? meantWords = null;
        List<Label> textTools = [];
        var text = new SpokenLabel { Sentence = line.Text };
        text.SetDynamicResource(StyleProperty, "VfBody");
        var meaning = Styled(string.Empty, "VfCaption");
        var extra = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        var tools = new HorizontalStackLayout { Spacing = 0, Margin = new Thickness(-DesignTokens.Space8, 0) };
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { text, meaning, extra, tools } };
        var bubble = new Border
        {
            Content = stack,
            Padding = new Thickness(DesignTokens.Space12, DesignTokens.Space8),
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            HorizontalOptions = line.IsMine ? LayoutOptions.End : LayoutOptions.Start,
            Margin = line.IsMine ? new Thickness(DesignTokens.Space32, 0, 0, 0) : new Thickness(0, 0, DesignTokens.Space32, 0)
        };
        Forget(line);
        PropertyChangedEventHandler watcher = (_, e) => Update(e.PropertyName);
        _watched[line] = (watcher, PaintBubble);
        line.PropertyChanged += watcher;
        PaintBubble();
        Update(null);
        return bubble;

        void PaintBubble()
        {
            text.TextColor = ThemeTokenHelper.Themed("TextPrimary");
            bubble.BackgroundColor = ThemeTokenHelper.Themed(line.IsMine ? "SecondarySoft" : "SurfaceElevated");
            bubble.Stroke = new SolidColorBrush(line.IsMine ? ThemeTokenHelper.Get("SecondaryLight") : ThemeTokenHelper.Themed("Border"));
            foreach (var label in textTools) label.TextColor = ThemeTokenHelper.Themed("Secondary");
        }

        void Update(string? changed)
        {
            if (changed is null or nameof(BongLine.IsPlaying))
            {
                text.HasParts = line.IsPlaying;
                if (!line.IsPlaying) text.Sentence = line.Text;
            }

            if (changed is null or nameof(BongLine.Text)) text.Sentence = line.Text;
            if (changed is null or nameof(BongLine.Meaning) or nameof(BongLine.ShowsMeaning))
            {
                meaning.Text = line.Meaning ?? string.Empty;
                meaning.IsVisible = line.ShowsMeaning && line.Meaning is not null;
            }

            if (changed is null or nameof(BongLine.Fix) or nameof(BongLine.Words)) More();
            if (changed is null or nameof(BongLine.Meaning) or nameof(BongLine.ShowsMeaning) or nameof(BongLine.IsPlaying) or nameof(BongLine.IsBroken) or nameof(BongLine.IsDone) or nameof(BongLine.IsHidden)) Tools();
        }

        void More()
        {
            extra.Clear();
            if (line.Fix is { } fix)
            {
                extra.Add(new SurfaceCard { CardPadding = new Thickness(DesignTokens.Space12, DesignTokens.Space8), Content = new VerticalStackLayout { Spacing = 2, Children = { Styled(AppStrings.BongAnhMeo, "VfCaption"), Styled(fix.SuggestedPhrase, "VfHeading"), Styled(fix.ExplanationVi, "VfCaption") } } });
            }

            foreach (var word in line.Words)
            {
                extra.Add(new OutlinedButton { IsCompact = true, IsContent = true, Tone = ComponentTone.Accent, Text = $"{word.Word} · {word.MeaningVi}", Command = _talk.KeepWordCommand, CommandParameter = word });
            }

            extra.IsVisible = extra.Count > 0;
        }

        // Dựng nút một lần rồi chỉ đổi hình, đổi chữ: dựng lại mỗi lần đổi trạng thái làm máy yếu khựng ngay lúc Bông bắt đầu nói
        void Tools()
        {
            if (line.IsBroken && again is null) tools.Insert(0, again = new OutlinedButton { Text = AppStrings.BongThuLai, IsCompact = true, Tone = ComponentTone.Warning, Command = _talk.ResendCommand, CommandParameter = line });
            if (again is not null) again.IsVisible = line.IsBroken;
            if (line.IsHidden)
            {
                foreach (var tool in tools.OfType<View>()) tool.IsVisible = false;
            }
            else if (!line.IsMine && line.IsDone)
            {
                if (listen is null)
                {
                    tools.Add(listen = Tool(VfIcons.Speaker, AppStrings.BongDocLai, () => _talk.PlayCommand.Execute(line)));
                    tools.Add(Tool(VfIcons.SpeakerSlow, AppStrings.BongDocCham, () => _talk.PlaySlowlyCommand.Execute(line)));
                    tools.Add(TextTool(AppStrings.BongChep, () => Safely.Run(() => CopyAsync(line.Text)), out var copy));
                    textTools.Add(copy);
                    if (line.Id is not null)
                    {
                        tools.Add(TextTool(AppStrings.BaoAiNut, () => Safely.Run(() => _talk.ReportAsync(line)), out var report));
                        textTools.Add(report);
                    }
                }

                (listen.IconSource, listen.Description) = line.IsPlaying ? (VfIcons.Close, AppStrings.BongDungDoc) : (VfIcons.Speaker, AppStrings.BongDocLai);
                if (line.Meaning is not null)
                {
                    if (meant is null)
                    {
                        tools.Insert(tools.IndexOf(listen) + 2, meant = TextTool(AppStrings.BongXemNghia, () => line.ShowsMeaning = !line.ShowsMeaning, out meantWords));
                        textTools.Add(meantWords);
                    }

                    meantWords!.Text = line.ShowsMeaning ? AppStrings.BongAnNghia : AppStrings.BongXemNghia;
                    if (((Grid)meant)[^1] is Button cover) SemanticProperties.SetDescription(cover, meantWords.Text);
                }
            }

            tools.IsVisible = tools.Any(t => t is View { IsVisible: true });
        }
    }

    /// <summary>Nút chỉ có chữ, nhẹ hơn hẳn <see cref="OutlinedButton"/>: mỗi lời của Bông có hai nút như vậy.</summary>
    private static View TextTool(string words, Action tapped, out Label label)
    {
        label = Styled(words, "VfCaption");
        label.TextColor = ThemeTokenHelper.Themed("Secondary");
        label.FontFamily = "NunitoExtraBold";
        label.VerticalOptions = LayoutOptions.Center;
        // Nút phủ bên trên đã đọc tên thay cho chữ
        AutomationProperties.SetIsInAccessibleTree(label, false);
        return VfComponent.Touchable(new Grid { MinimumHeightRequest = 44, Padding = new Thickness(DesignTokens.Space12, 0), Children = { label } }, words, tapped);
    }

    private static VfIconButton Tool(string icon, string description, Action tapped)
    {
        var button = new VfIconButton { IconSource = icon, Description = description };
        button.Clicked += (_, _) => tapped();
        return button;
    }

    private static async Task CopyAsync(string text)
    {
        await Clipboard.Default.SetTextAsync(text);
        Service<IVfOverlayService>().Toast(AppStrings.BongDaChep);
    }

    // ---------------------------------------------------------------- Cửa

    private void ShowDoor()
    {
        bool closed = _talk.Door != BongDoor.None;
        _doorway.IsVisible = closed;
        _chat.IsVisible = _bar.IsVisible = !closed;
        _busy.IsRunning = _busy.IsVisible = _talk.IsBusy && closed;
        if (!closed) return;

        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        var title = Styled(_talk.Door switch
        {
            BongDoor.SignIn => AppStrings.BongCanDangNhap,
            BongDoor.BirthYear => AppStrings.BongCanTuoi,
            BongDoor.TooYoung => AppStrings.BongChuaDuTuoi,
            BongDoor.Consent => AppStrings.BongXinPhep,
            BongDoor.MyTurns => AppStrings.BongHetLuot,
            BongDoor.MyWeek => AppStrings.BongHetCuoc,
            BongDoor.AppTurns => AppStrings.BongCaAppHet,
            BongDoor.Offline => AppStrings.BongMatMang,
            _ => AppStrings.BongTamDung
        }, "VfTitle", center: true);
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level2);
        stack.Add(title);
        stack.Add(Styled(_talk.DoorText, "VfBody", center: _talk.Door != BongDoor.Consent));

        var knock = _talk.KnockCommand;
        var learn = new Command(() => _ = AppShell.Main.GoToAsync("//learn"));
        switch (_talk.Door)
        {
            case BongDoor.BirthYear:
                var year = new Entry { Keyboard = Keyboard.Numeric, MaxLength = 4, Placeholder = AppStrings.BongNamSinh, HorizontalTextAlignment = TextAlignment.Center };
                year.SetDynamicResource(StyleProperty, "FormEntryStyle");
                var wrap = new Border { Content = year };
                wrap.SetDynamicResource(StyleProperty, "InputWrapperStyle");
                var wrong = Styled(string.Empty, "VfCaption", center: true);
                wrong.SetBinding(Label.TextProperty, new Binding(nameof(BongViewModel.Notice), source: _talk));
                stack.Add(wrap);
                stack.Add(wrong);
                stack.Add(new PrimaryButton { Text = AppStrings.BongXacNhan, Command = Safely.Command(() => _talk.TellBirthYearAsync(year.Text)) });
                break;
            case BongDoor.SignIn:
                stack.Add(new PrimaryButton { Text = AppStrings.DangNhap, Command = knock });
                break;
            case BongDoor.Consent:
                stack.Add(new PrimaryButton { Text = AppStrings.DongYAiNut, Command = knock });
                stack.Add(new OutlinedButton { Text = AppStrings.Later, IsTextOnly = true, Command = new Command(() => _ = AppShell.Main.GoToAsync("..")) });
                break;
            case BongDoor.MyWeek when Service<PlanStore>().Sells:
                stack.Add(new PrimaryButton { Text = AppStrings.BongXemGoi, Command = new Command(() => _ = AppShell.Main.GoToAsync("plans")) });
                stack.Add(new OutlinedButton { Text = AppStrings.BongHocBai, Command = learn });
                break;
            case BongDoor.TooYoung or BongDoor.MyTurns or BongDoor.MyWeek or BongDoor.AppTurns:
                stack.Add(new PrimaryButton { Text = AppStrings.BongHocBai, Command = learn });
                break;
            default:
                stack.Add(new PrimaryButton { Text = AppStrings.ThuLai, Command = knock });
                stack.Add(new OutlinedButton { Text = AppStrings.BongHocBai, Command = learn });
                break;
        }

        // Lề đặt ở khung ngoài: Windows cắt mép phải của thẻ vừa có lề vừa có bề ngang tối đa
        var card = new SurfaceCard { IsElevated = true, MaximumWidthRequest = 520, Content = stack };
        _doorway.Content = new Grid { Padding = new Thickness(DesignTokens.Space20, DesignTokens.Space8), VerticalOptions = LayoutOptions.Start, Children = { card } };
    }

    // ---------------------------------------------------------------- Bảng chọn

    private async Task MenuAsync()
    {
        var overlay = Service<IVfOverlayService>();
        var rows = new VerticalStackLayout { Spacing = 0 };
        if (_talk.Door == BongDoor.None)
        {
            if (_talk.CanSpeak) rows.Add(Switch(VfIcons.HandsFree, AppStrings.BongRanhTay, AppStrings.BongRanhTayMoTa, _talk.IsHandsFree, _ => Safely.Run(HandsFreeAsync)));
            if (_talk.CanSpeak && _talk.CanHearVietnamese) rows.Add(Switch(VfIcons.HearVietnamese, AppStrings.BongNgheTiengViet, null, _talk.HearsVietnamese, on => _talk.HearsVietnamese = on));
            rows.Add(Choice(VfIcons.NewChat, AppStrings.BongTroChuyenMoi, () => _talk.StartOverCommand.ExecuteAsync(null)));
        }

        if (_talk.HasMemory && _talk.Door is not (BongDoor.SignIn or BongDoor.TooYoung or BongDoor.Offline)) rows.Add(Choice(VfIcons.BongMemory, AppStrings.BongTriNho, () => new BongMemorySheet().ShowAsync()));
        rows.Add(Choice(VfIcons.Tutor, AppStrings.BongNhapVai, () => AppShell.Main.GoToAsync("roleplay")));
        await overlay.SheetAsync(AppStrings.Bong, null, rows);

        // Bảng đóng hẳn rồi mới mở micro: lúc bảng còn trên màn thì trang chưa ở trước mặt, micro mở ra là bị đóng lại
        async Task HandsFreeAsync()
        {
            await overlay.CloseSheetAsync();
            _talk.ToggleHandsFreeCommand.Execute(null);
        }

        ListRow Choice(string icon, string title, Func<Task> open) => new()
        {
            IconSource = icon, Title = title,
            Command = Safely.Command(async () =>
            {
                await overlay.CloseSheetAsync();
                await open();
            })
        };
    }

    internal static View Switch(string icon, string title, string? detail, bool on, Action<bool> changed)
    {
        var words = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Styled(title, "VfHeading") } };
        if (detail is not null) words.Add(Styled(detail, "VfCaption"));
        var toggle = new VfToggleSwitch { Label = title, IsToggled = on, VerticalOptions = LayoutOptions.Center };
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VfToggleSwitch.IsToggled)) changed(toggle.IsToggled);
        };
        var row = new Grid { MinimumHeightRequest = 56, Padding = new Thickness(0, DesignTokens.Space8), ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        row.Add(new Image { Source = icon, WidthRequest = 32, HeightRequest = 32, VerticalOptions = LayoutOptions.Center });
        row.Add(words, 1);
        row.Add(toggle, 2);
        return row;
    }

    /// <summary>Bàn phím thật: Enter gửi, Shift+Enter xuống dòng.</summary>
    private void EnterSends()
    {
#if WINDOWS
        _draft.HandlerChanged += (_, _) =>
        {
            if (_draft.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.TextBox box) return;
            box.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != global::Windows.System.VirtualKey.Enter) return;
                bool shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(global::Windows.System.VirtualKey.Shift).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
                if (shift) return;
                e.Handled = true;
                _talk.SendDraftCommand.Execute(null);
            };
        };
#endif
    }
}
