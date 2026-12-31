#if DEBUG || VF_LAB
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>
/// Phòng thử hiệu ứng: xem lại mọi hoạt họa, âm thanh, kiểu rung và lớp phủ; chạy chậm, giảm chuyển động,
/// đổi sáng tối, giả lập máy chủ chậm hoặc lỗi. Chỉ có ở bản Debug.
/// </summary>
public sealed class EffectsLabPage : VfPage
{
    private enum Server { Fast, Slow, Broken }

    private readonly IAppPreferencesService _preferences = Service<IAppPreferencesService>();
    private readonly ISoundEffectService _sound = Service<ISoundEffectService>();
    private readonly IHapticFeedbackService _haptic = Service<IHapticFeedbackService>();
    private readonly IVfOverlayService _overlays = Service<IVfOverlayService>();
    private readonly Label _status = Styled(string.Empty, "VfCaption");
    private Server _server = Server.Fast;
    private bool _showWallet = true;

    public EffectsLabPage() : base("Phòng thử hiệu ứng", back: true)
    {
        _sound.Preload();
        Chest();
        Ceremonies();
        Pages();
        LessonResult();
        Feedback();
        Mascot();
        Settings();
        Clips();
        Motions();
        Controls();
        Overlays();
        Sounds();
        Haptics();
        Header("Trang thử cũ");
        Buttons(("Hàng đợi thưởng", () => Go("reward-playground")), ("Bộ component", () => Go("component-gallery")));
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // Rời phòng thử thì tốc độ trở lại bình thường (mở rương là trang phủ lên nên vẫn giữ)
        if (AppShell.Main?.Navigation.ModalStack.Count == 0) Motion.Speed = 1;
    }

    // ---------------------------------------------------------------- Mẫu mở rương

    private void Chest()
    {
        Header("Mở rương (mẫu)");
        Toggle("Hình lớn là 3D", BigArt.Clay, v => BigArt.Clay = v);
        Body.Add(new PrimaryButton { Text = "Mở rương", Command = new Command(async () => await OpenChestAsync("", new ChestLoot(20, 2))) });
        Buttons(
            ("Nhiệm vụ", () => _ = OpenChestAsync("quest", new ChestLoot(15, 0))),
            ("Sự kiện", () => _ = OpenChestAsync("event", new ChestLoot(50, 5, "Mũ tốt nghiệp"))),
            ("Quà bạn bè", () => _ = LabCeremonies.GiftAsync(_server == Server.Slow ? 5000 : 300, _showWallet)),
            ("Mở 30 lần", () => _ = StressAsync()));
        Body.Add(_status);
        Pick("Máy chủ", ["Nhanh", "Chậm 5 giây", "Lỗi lần đầu"], 0, i => _server = (Server)i);
        Toggle("Có ví trên màn hình", true, v => _showWallet = v);
    }

    private async Task OpenChestAsync(string palette, ChestLoot loot)
    {
        int attempts = 0;
        var server = _server;
        var got = await _overlays.CelebrateAsync(() => new ChestOpeningPage(new ChestSkin(palette), async () =>
        {
            attempts++;
            await Task.Delay(server == Server.Slow ? 5000 : 250);
            return server == Server.Broken && attempts == 1
                ? new ChestClaim<ChestLoot>(null, "Mạng đang chập chờn")
                : new ChestClaim<ChestLoot>(loot);
        }, _sound, _haptic, _showWallet ? new ChestWallet(1240, 36) : null));
        _status.Text = got is null ? "Đã đóng khi chưa mở được" : $"Đã nhận {got.Coins} xu, {got.Gems} kim cương sau {attempts} lần gọi";
    }

    /// <summary>Mở và đóng 30 màn liên tiếp để xem bộ nhớ có tăng dần không.</summary>
    private async Task StressAsync()
    {
        var samples = new List<long>();
        for (int i = 1; i <= 30; i++)
        {
            var page = new ChestOpeningPage(new ChestSkin(), () => Task.FromResult(new ChestClaim<ChestLoot>(new ChestLoot(5, 1))), _sound, _haptic, new ChestWallet(1, 1));
            await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
            await page.PlayOnceAsync();
            if (i % 10 != 0) continue;
            await Task.Delay(300);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            samples.Add(GC.GetTotalMemory(true) / 1024);
            _status.Text = $"Lần {i}: {string.Join(" → ", samples)} KB";
        }
    }

    // ---------------------------------------------------------------- Các màn ăn mừng khác

    private void Ceremonies()
    {
        Header("Màn ăn mừng");
        Buttons([.. LabCeremonies.All.Select(c => (c.Text, (Action)(() =>
        {
            int calls = 0;
            _ = LabCeremonies.ShowAsync(c.Kind, async () =>
            {
                await Task.Delay(_server == Server.Slow ? 5000 : 250);
                return _server == Server.Broken && calls++ == 0 ? "Mạng đang chập chờn" : null;
            });
        })))]);

        Header("Bức tranh lễ hội");
        var scene = new FestivalScene { Theme = FestivalTheme.Winter, Lit = 0 };
        var view = new GraphicsView { Drawable = scene, HeightRequest = 240 };
        Body.Add(view);
        Pick("Chủ đề", ["Giáng sinh", "Tết"], 0, i =>
        {
            scene.Theme = i == 0 ? FestivalTheme.Winter : FestivalTheme.Tet;
            view.Invalidate();
        });
        Buttons(("Thắp thêm một lớp", () =>
        {
            scene.LitBefore = scene.Lit % 5;
            scene.Lit = scene.LitBefore + 1;
            _sound.Play(SoundEffect.EventLight);
            _ = Motion.RunAsync(view, "reveal", 1300, t =>
            {
                scene.Reveal = (float)t;
                view.Invalidate();
            }, Easing.CubicInOut);
        }));
    }

    // ---------------------------------------------------------------- Lộ trình, bảng tin, tải dữ liệu, trạng thái trống

    private void Pages()
    {
        Header("Lộ trình, bảng tin, trạng thái");
        var bar = new ReactionBar(reaction => _status.Text = $"Đã chọn {ReactionBar.Name(reaction)}") { HorizontalOptions = LayoutOptions.Start };
        var bones = new VerticalStackLayout { Spacing = 12, Children = { new SkeletonBox { BoxHeight = 96 }, new SkeletonBox { BoxHeight = 56 } } };
        var refresh = new VfRefreshView { Body = bones, HeightRequest = 180 };
        var empty = new Grid { HeightRequest = 380 };
        Buttons(
            ("Mở khóa bài", async () =>
            {
                await AppShell.Main.GoToAsync("//learn");
                await Task.Delay(900);
                LabScript.UnlockNext((ViewModels.LearnViewModel)AppShell.Main.CurrentPage.BindingContext);
            }),
            ("Thả cảm xúc", () => _ = bar.OpenAsync()),
            ("Flashy vỗ cánh", () => refresh.IsRefreshing = !refresh.IsRefreshing),
            ("Phần chào mừng", () => Go("onboarding")));
        Body.Add(new Grid { HeightRequest = 56, Children = { bar } });
        Body.Add(refresh);
        Pick("Màn trống", ["Trống", "Mất mạng", "Lỗi", "Chưa đăng nhập"], 0, Show);
        Body.Add(empty);
        Show(0);

        void Show(int i)
        {
            empty.Clear();
            empty.Add(new EmptyState
            {
                Mood = new[] { FlashyMood.Think, FlashyMood.Sleep, FlashyMood.Encourage, FlashyMood.Wave }[i],
                Title = "Tiêu đề ngắn", Description = "Một câu nói nên làm gì tiếp.", ActionText = "Thử lại"
            });
        }
    }

    // ---------------------------------------------------------------- Bài học và kết quả

    private void LessonResult()
    {
        Header("Kết quả bài học (cả chuỗi)");
        string streak = "", extra = "";
        Pick("Chuỗi ngày", ["Ngày thường", "Mốc 7", "Mốc 30", "Mốc 100", "Khiên cứu"], 0, i => streak = new[] { "", "m7", "m30", "m100", "freeze" }[i]);
        Pick("Thêm", ["Không", "Huy hiệu và sự kiện"], 0, i => extra = i == 1 ? "badge" : "");
        Body.Add(new PrimaryButton
        {
            Text = "Chạy chuỗi kết quả",
            Command = new Command(() => _ = LabScript.ShowResultAsync(LabScript.Sample($"{streak} {extra}"), _server == Server.Slow ? 5000 : 300))
        });
        Buttons(("Mất mạng", () => _ = LabScript.ShowResultAsync(LabScript.Sample("plain"), 300)));
    }

    private void Feedback()
    {
        Header("Chấm một câu");
        var layer = new ComboLayer { HeightRequest = 260 };
        var panel = new FeedbackPanel { Margin = new Thickness(-16, 0), Command = new Command(() => { }) };
        var combo = new AnswerComboTracker();
        Buttons(
            ("Đúng", () => Show(AnswerOutcome.Correct, "Chính xác!", "", "")),
            ("Gần đúng", () => Show(AnswerOutcome.Almost, "Gần đúng", "", "", AnswerDiff.Mark("I am a studant", "I am a student"))),
            ("Sai", () => Show(AnswerOutcome.Wrong, "Chưa chính xác", "Đáp án: She goes to school", "Chủ ngữ ngôi thứ ba số ít thì động từ thêm -es")));
        Body.Add(layer);
        Body.Add(panel);

        void Show(AnswerOutcome outcome, string title, string message, string why, IReadOnlyList<(string, bool)>? marks = null)
        {
            var step = combo.Record(outcome);
            _sound.Play(step.Sound);
            _ = layer.ShowAsync(step);
            _ = panel.ShowAsync(new AnswerReport(outcome, step, title, message, why, marks));
        }
    }

    private void Mascot()
    {
        Header("Flashy");
        var host = new Grid { HeightRequest = 220 };
        FlashyView flashy = null!;
        Load("");
        Body.Add(host);
        Pick("Dáng", ["Gốc", "Khăn lửa", "Cánh lửa", "Phượng hoàng", "Vàng"], 0, i => Load(new[] { "", "firescarf", "firewing", "phoenix", "gold" }[i]));
        Buttons([.. Enum.GetValues<FlashyMood>().Select(mood => (mood.ToString(), (Action)(() =>
        {
            if (mood is FlashyMood.Idle or FlashyMood.Think or FlashyMood.Sleep or FlashyMood.Fly) flashy.Rest(mood);
            else _ = flashy.PlayAsync(mood);
        })))]);

        void Load(string palette)
        {
            host.Clear();
            host.Add(flashy = new FlashyView(180, palette: palette, canTap: true) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.End });
        }
    }

    // ---------------------------------------------------------------- Điều kiện thử

    private void Settings()
    {
        Header("Điều kiện thử");
        Pick("Tốc độ", ["Thường", "Chậm 0,25×"], 0, i => Motion.Speed = i == 0 ? 1 : 0.25);
        Toggle("Giảm chuyển động", _preferences.ReduceMotionEnabled, v => _preferences.ReduceMotionEnabled = v);
        Toggle("Nền tối", ThemeTokenHelper.IsDark, v => Microsoft.Maui.Controls.Application.Current!.UserAppTheme = v ? AppTheme.Dark : AppTheme.Light);
        Toggle("Hiệu ứng âm thanh", _preferences.SoundEnabled, v => _preferences.SoundEnabled = v);
        Toggle("Rung", _preferences.HapticEnabled, v => _preferences.HapticEnabled = v);
    }

    // ---------------------------------------------------------------- Từng đoạn hoạt họa

    private void Clips()
    {
        Header("Hoạt họa: rương");
        var host = new Grid { HeightRequest = 220 };
        var view = Load("");
        Body.Add(host);
        Pick("Màu", ["Vàng", "Nhiệm vụ", "Sự kiện", "Quà", "Khóa"], 0, i => view = Load(i switch { 1 => "quest", 2 => "event", 3 => "gift", 4 => "locked", _ => "" }));
        Buttons([.. new[] { "idle_locked", "idle_ready", "anticipate", "shake_loop", "open", "idle_open", "refuse" }.Select(segment =>
            (segment, (Action)(() =>
            {
                if (segment.StartsWith("idle") || segment.EndsWith("loop")) view.Loop(segment);
                else _ = view.PlayAsync(segment);
            })))]);

        VfLottieView Load(string palette)
        {
            var clip = new VfLottieView("chest", palette) { WidthRequest = 220, HeightRequest = 220, HorizontalOptions = LayoutOptions.Center };
            host.Clear();
            host.Add(clip);
            clip.Loop("idle_ready");
            return clip;
        }
    }

    private void Motions()
    {
        Header("Chuyển động dùng chung");
        var box = new Image { Source = VfIcons.Gem, WidthRequest = 64, HeightRequest = 64 };
        var number = Styled("0", "VfTitle");
        number.HorizontalTextAlignment = TextAlignment.Center;
        var stage = new Grid { HeightRequest = 120, Children = { box } };
        Body.Add(stage);
        Body.Add(number);
        Buttons(
            ("PopIn", () => _ = Motion.PopIn(box)),
            ("SlideUp", () => _ = Motion.SlideUp(box, 60)),
            ("Shake", () => _ = Motion.Shake(box)),
            ("Pulse", () => _ = Motion.Pulse(box, 1.2)),
            ("Flip", () => _ = Motion.Flip(box, () => { })),
            ("FadeSwap", () => _ = Motion.FadeSwap(box, () => box.Source = VfIcons.Coin)),
            ("CountUp", () => _ = Motion.CountUp(number, 0, 120, tick: () => _sound.Play(SoundEffect.CountTick))),
            ("FlyTo", async () =>
            {
                await Motion.FlyTo(box, 120, -90);
                (box.TranslationX, box.TranslationY, box.Scale) = (0, 0, 1);
            }));
    }

    private void Controls()
    {
        Header("Nút và thanh tiến độ");
        var button = new PrimaryButton { Text = "Nút chính" };
        var bar = new VfProgressBar { Progress = 0.3 };
        var quest = new ProgressWithChest { Title = "Học 3 bài", Current = 1, Target = 3 };
        var both = new DualProgressBar { MyValue = 40, PartnerValue = 60, Target = 200, PartnerName = "Lan" };
        var answer = new AnswerOption { Text = "Ô đáp án", LeadingBadge = "A" };
        foreach (var view in new View[] { button, new OutlinedButton { Text = "Nút viền" }, answer, bar, quest, both }) Body.Add(view);
        Buttons(
            ("Đang tải", () => button.IsLoading = !button.IsLoading),
            ("Vô hiệu", () => button.ButtonEnabled = !button.ButtonEnabled),
            ("Tăng tiến độ", () =>
            {
                bar.Progress = bar.Progress >= 1 ? 0.1 : bar.Progress + 0.3;
                quest.Current = quest.Current % 3 + 1;
                both.MyValue = both.MyValue % 140 + 40;
            }),
            ("Đáp án", () => answer.State = (AnswerOptionState)(((int)answer.State + 1) % 4)));
    }

    private void Overlays()
    {
        Header("Lớp phủ");
        var dialogs = Service<IVfDialogService>();
        Buttons(
            ("Hộp thoại", () => _ = dialogs.ConfirmAsync("Bật nhắc học?", "Mỗi ngày một lời nhắc vào giờ bạn chọn.", "Bật", "Để sau")),
            ("Nguy hiểm", () => _ = dialogs.ConfirmAsync("Xóa bộ thẻ?", "Các thẻ trong bộ sẽ mất.", "Xóa", "Giữ lại", isDanger: true)),
            ("Nhập chữ", () => _ = dialogs.PromptAsync("Tên bộ thẻ", "Đặt tên dễ nhớ.")),
            ("Bảng đáy", async () => _status.Text = $"Đã chọn: {await dialogs.ChooseAsync("Gửi cho ai?", ["Lan", "Minh", "Hà"])}"),
            ("Toast xong", () => _overlays.Toast("Đã sao chép mã mời.")),
            ("Toast lỗi", () => _overlays.Toast("Chưa gửi được.", ToastTone.Error)));
    }

    private void Sounds()
    {
        Header("Âm thanh");
        Buttons([.. Enum.GetValues<SoundEffect>().Select(e => (SoundCatalog.Get(e).File, (Action)(() => _sound.Play(e))))]);
    }

    private void Haptics()
    {
        Header("Rung");
        Buttons([.. Enum.GetValues<HapticEffect>().Select(e => (e.ToString(), (Action)(() => _haptic.Play(e))))]);
    }

    // ---------------------------------------------------------------- Khung dựng

    private void Header(string title) => Body.Add(new SectionHeader { Title = title });

    private void Buttons(params (string Text, Action Run)[] items)
    {
        var flow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var (text, run) in items)
        {
            flow.Add(new OutlinedButton { Text = text, IsCompact = true, Margin = new Thickness(0, 0, 8, 8), Command = new Command(run) });
        }

        Body.Add(flow);
    }

    private void Pick(string title, string[] options, int selected, Action<int> changed)
    {
        Body.Add(Styled(title, "VfLabel"));
        var flow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var buttons = options.Select((text, i) => new OutlinedButton { Text = text, IsCompact = true, Margin = new Thickness(0, 0, 8, 8) }).ToArray();
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            buttons[i].Command = new Command(() => { Mark(index); changed(index); });
            flow.Add(buttons[i]);
        }

        Mark(selected);
        Body.Add(flow);

        void Mark(int index)
        {
            for (int i = 0; i < buttons.Length; i++) buttons[i].Tone = i == index ? ComponentTone.Accent : ComponentTone.Neutral;
        }
    }

    private void Toggle(string title, bool value, Action<bool> changed)
    {
        var toggle = new VfToggleSwitch { Label = title, IsToggled = value, VerticalOptions = LayoutOptions.Center };
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == VfToggleSwitch.IsToggledProperty.PropertyName) changed(toggle.IsToggled);
        };
        var row = new Grid { MinimumHeightRequest = 48, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        var label = Styled(title, "VfBody");
        label.VerticalOptions = LayoutOptions.Center;
        row.Add(label);
        row.Add(toggle, 1);
        Body.Add(row);
    }
}
#endif
