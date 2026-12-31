#if DEBUG || VF_LAB
using System.Reflection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>
/// Kịch bản tự chạy để chụp ảnh khung hình mà không chạm chuột: đặt biến môi trường VF_SCRIPT, các lệnh cách nhau dấu ";".
/// Ví dụ: dark:1;speed:0.25;open:effects-lab;result:milestone. Chỉ có trong bản phòng thử.
/// </summary>
internal static class LabMemory
{
    /// <summary>
    /// Ghi nhật ký phòng thử mà không bao giờ ném lỗi. Hàm này chạy cả trong UnhandledException: ghi vào tệp đang bị
    /// chương trình khác giữ mà ném tiếp thì Windows tràn ngăn xếp (0xC00000FD) và lỗi thật mất dấu.
    /// </summary>
    public static void Write(string path, string text)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            file.Write(System.Text.Encoding.UTF8.GetBytes(text));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Mất một dòng nhật ký còn hơn làm sập app đang thử
        }
    }

    public static string Snapshot()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return $"{GC.GetTotalMemory(true) / 1024} KB quản lý, {process.PrivateMemorySize64 / 1048576} MB tổng";
    }
}

internal static class LabScript
{
    /// <summary>Diễn cảnh mở khóa bài kế tiếp trên lộ trình bằng tiến độ giả, không ghi gì xuống máy.</summary>
    public static void UnlockNext(LearnViewModel road)
    {
        int now = road.CurrentIndex;
        var fake = road.Items.ToList();
        fake[now] = fake[now] with { Node = fake[now].Node with { IsCompleted = true, IsCurrent = false }, ShowMascot = false };
        fake[now + 1] = fake[now + 1] with { Node = fake[now + 1].Node with { IsUnlocked = true, IsCurrent = true }, ShowMascot = true };
        road.Show(fake);
    }

    private static readonly List<WeakReference> Pages = [];

    public static async void Start()
    {
        if (Environment.GetEnvironmentVariable("VF_SCRIPT") is not { Length: > 0 } script) return;
        string? log = Environment.GetEnvironmentVariable("VF_LOG");
        // Ngoại lệ trên luồng giao diện của Windows làm app tắt mà không để lại lời nào: ghi lại từ lúc nó vừa ném ra
        if (log is not null) AppDomain.CurrentDomain.FirstChanceException += (_, e) => LabMemory.Write(log + ".ex", $"{DateTimeOffset.Now:HH:mm:ss.fff} {e.Exception.GetType().Name}: {e.Exception.Message}\n{Environment.StackTrace}\n\n");
        // Làm chậm ngay từ lúc mở app để chụp được cảnh logo tan ra
        if (Environment.GetEnvironmentVariable("VF_SPEED") is { } slow) Motion.Speed = double.Parse(slow, System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < 60 && AppShell.Main?.CurrentPage is null; i++) await Task.Delay(250);
        if (AppShell.Main is { } shell)
        {
            shell.Navigated += (_, e) => Services.LabSeen.Note("Page", $"{shell.CurrentPage?.GetType().Name} {e.Current.Location}");
            shell.Navigated += (_, _) => { if (shell.CurrentPage is { } page && !Pages.Any(w => w.Target == page)) Pages.Add(new WeakReference(page)); };
            Services.LabSeen.Note("Page", $"{shell.CurrentPage?.GetType().Name} {shell.CurrentState.Location}");
        }

        await Task.Delay(1500);
        await PlayAsync(script);
        // Nhận lệnh tiếp trong lúc app đang chạy, để thử nhiều màn mà không phải mở lại app
        while (Environment.GetEnvironmentVariable("VF_MORE") is { Length: > 0 } more)
        {
            await Task.Delay(150);
            if (!File.Exists(more)) continue;
            try
            {
                string next = await File.ReadAllTextAsync(more);
                File.Delete(more);
                await PlayAsync(next);
            }
            catch (IOException)
            {
                // Bên kia còn đang ghi tệp: vòng sau đọc lại
            }
        }

        async Task PlayAsync(string lines)
        {
            foreach (string line in lines.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] part = line.Split(':', 2);
                string arg = part.Length > 1 ? part[1] : string.Empty;
                Mark($"> {line}");
                try
                {
                    await RunAsync(part[0], arg);
                }
                catch (Exception ex)
                {
                    Mark(ex.ToString());
                }
            }

            Mark("end");
        }

        void Mark(string text)
        {
            if (log is not null) LabMemory.Write(log, $"{DateTimeOffset.Now.ToUnixTimeMilliseconds()} {text}\n");
        }

        async Task RunAsync(string command, string arg)
        {
            switch (command)
            {
                case "dark":
                    Microsoft.Maui.Controls.Application.Current!.UserAppTheme = arg == "1" ? AppTheme.Dark : AppTheme.Light;
                    break;
                case "reduce":
                    IPlatformApplication.Current!.Services.GetRequiredService<Services.IAppPreferencesService>().ReduceMotionEnabled = arg == "1";
                    break;
                case "speed":
                    Motion.Speed = double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "size":
                    var size = arg.Split('x').Select(int.Parse).ToArray();
                    var window = Microsoft.Maui.Controls.Application.Current!.Windows[0];
                    (window.Width, window.Height, window.X, window.Y) = (size[0], size[1], 40, 20);
                    break;
                case "mic":
                    Environment.SetEnvironmentVariable("VF_MIC", arg.Length == 0 ? null : arg);
                    break;
#if WINDOWS
                case "device":
                    // Giả làm vừa đổi loa (device:speaker) hay micro (device:mic): luồng đang chạy phải mở lại, tiếng đang phát đi tiếp
                    var watch = arg == "mic" ? Platforms.Windows.DefaultDevices.Mic : Platforms.Windows.DefaultDevices.Speaker;
                    Mark($"device {watch.Changed($"thử {Environment.TickCount64}")} nghe được Windows: {Platforms.Windows.DefaultDevices.IsListening}");
                    break;
#endif
                case "fit":
                    // fit:1.3 phóng chữ 1,3 lần rồi ghi ra chữ bị cắt và phần tử tràn mép
                    foreach (string line in await LabFit.CheckAsync(double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture))) Mark("! " + line);
                    break;
                case "wait":
                    await Task.Delay(int.Parse(arg));
                    break;
                case "open":
                    await AppShell.Main.GoToAsync(arg);
                    break;
                case "result":
                    _ = ShowResultAsync(Sample(arg), arg.Contains("slow") ? 4000 : 400);
                    break;
                case "next":
                    Result?.Back();
                    break;
                case "learn":
                    var lessons = IPlatformApplication.Current!.Services.GetRequiredService<ILocalLearningRepository>();
                    await AppShell.Main.GoToAsync($"lessonplayer?lessonId={await FirstLessonAsync(lessons)}");
                    break;
                case "answer":
                    await AnswerAsync(arg);
                    break;
                case "key":
                    Mark($"key {Services.Keyboarding.Press(Enum.Parse<VinaFlash.Application.Exercises.LessonKey>(arg), false)}");
                    break;
                case "notlisten":
                    await Lesson().SkipListeningCommand.ExecuteAsync(null);
                    break;
                case "speak":
                    Lesson().PlayAudioCommand.Execute(null);
                    break;
                case "ear":
                    // Trả lời câu luyện tai hiện tại: ear:right, ear:wrong, ear:next
                    var ears = AppShell.Main.CurrentPage;
                    if (arg == "next") Field<FeedbackPanel>(ears, "_feedback")!.Command!.Execute(null);
                    else
                    {
                        var asked = Field<IReadOnlyList<VinaFlash.Application.Practice.SoundQuestion>>(ears, "_round")![(int)Field<object>(ears, "_index")!];
                        ((AnswerOption)Field<VerticalStackLayout>(ears, "_options")!.Children[arg == "right" ? asked.Answer : 1 - asked.Answer]).Command!.Execute(null);
                    }

                    break;
                case "say":
                    // Đọc một câu bất kỳ bằng đúng đường đọc của app, rồi ghi cách nó kết thúc
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await IPlatformApplication.Current!.Services.GetRequiredService<ITextToSpeechService>().SpeakAsync(arg);
                            Mark("ĐỌC XONG");
                        }
                        catch (Exception ex)
                        {
                            Mark($"ĐỌC HỎNG {ex.GetType().Name}");
                        }
                    });
                    break;
                case "effect":
                    IPlatformApplication.Current!.Services.GetRequiredService<ISoundEffectService>().Play(Enum.Parse<VinaFlash.Application.Effects.SoundEffect>(arg));
                    break;
                case "sound":
                    // Mở một ô trong bảng âm theo thứ tự: sound:3
                    object tile = Field<System.Collections.IList>(AppShell.Main.CurrentPage, "_tiles")![int.Parse(arg)]!;
                    ((Command)tile.GetType().GetProperty("Command")!.GetValue(tile)!).Execute(null);
                    break;
                case "rate":
                    await ((StudyViewModel)AppShell.Main.CurrentPage.BindingContext).RateCardCommand.ExecuteAsync(Enum.Parse<ReviewRating>(arg));
                    break;
                case "continue":
                    await Lesson().NextExerciseCommand.ExecuteAsync(null);
                    break;
                case "finish":
                    // Học nốt tới hết bài, câu nào cũng đúng
                    while (!Lesson().IsCompleted)
                    {
                        if (!Lesson().IsChecked) await AnswerAsync("right");
                        await Task.Delay(700);
                        Mark($"câu {Lesson().ProgressRatio:0.00}");
                        await Lesson().NextExerciseCommand.ExecuteAsync(null);
                        await Task.Delay(300);
                    }

                    break;
#if WINDOWS
                case "frames":
                    // frames:on … frames:tên → khoảng cách giữa các khung hình thật sự được vẽ trong đoạn vừa rồi
                    if (arg == "on")
                    {
                        Gaps.Clear();
                        _lastFrame = 0;
                        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
                        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFrame;
                        break;
                    }

                    Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
                    var sorted = Gaps.Order().ToList();
                    if (sorted.Count > 0) Mark(FormattableString.Invariant($"KHUNG {arg}|{sorted.Count}|giữa {sorted[sorted.Count / 2]:0}|95% {sorted[sorted.Count * 95 / 100]:0}|lâu nhất {sorted[^1]:0}|trên 100ms {sorted.Count(g => g > 100)}"));
                    break;
#endif
                case "course":
                    // Tải một khóa đã xuất bản trên máy chủ thử vào máy, để học thử khóa mà app chưa tự lấy
                    var bundle = await IPlatformApplication.Current!.Services.GetRequiredService<IApiClient>().GetCourseBundleAsync(Guid.Parse(arg));
                    await IPlatformApplication.Current!.Services.GetRequiredService<ILocalLearningRepository>().SaveCourseBundleAsync(bundle.Value!);
                    Mark($"khóa {bundle.Value!.Title}: {bundle.Value.Units.Sum(u => u.Lessons.Count)} bài");
                    break;
                case "play":
                    await PlayLessonAsync(int.Parse(arg), Mark);
                    break;
                case "combo":
                    // Mốc chuỗi câu trên trang bài học thật
                    int count = int.Parse(arg);
                    var moment = count == 5 ? ComboMoment.Five : count == 10 ? ComboMoment.Ten : ComboMoment.Again;
                    _ = Field<ComboLayer>(AppShell.Main.CurrentPage, "_combo")!.ShowAsync(new ComboStep(count, moment, SoundEffect.Combo5, true));
                    break;
                case "study":
                    var decks = await IPlatformApplication.Current!.Services.GetRequiredService<IDeckRepository>().GetAllAsync();
                    await AppShell.Main.GoToAsync($"{nameof(StudyPage)}?deckId={decks[0].Id}");
                    break;
                case "ceremony":
                    // Ví dụ ceremony:cup:up, ceremony:medal:Gold, ceremony:gift; thêm ",slow" hoặc ",fail" để giả lập máy chủ
                    string[] what = arg.Split(',');
                    int delay = what.Contains("slow") ? 5000 : 300, calls = 0;
                    if (what[0] == "gift") await LabCeremonies.GiftAsync(delay);
                    else if (what[0].StartsWith("chest")) await LabCeremonies.ChestAsync(what[0].Split(':').ElementAtOrDefault(1) ?? "", delay, what.Contains("fail"));
                    else await LabCeremonies.ShowAsync(what[0], async () =>
                    {
                        await Task.Delay(delay);
                        return what.Contains("fail") && calls++ == 0 ? "Mạng đang chập chờn" : null;
                    });
                    break;
                case "clay":
                    BigArt.Clay = arg == "1";
                    break;
                case "tap":
                    // Chạm vào rương đang mở
                    ((Services.IKeyTarget)AppShell.Main.Navigation.ModalStack[^1]).OnKey(VinaFlash.Application.Exercises.LessonKey.Enter, false);
                    break;
                case "press":
                    // Bấm nút chính của màn ăn mừng đang mở
                    (Field<PrimaryButton>(AppShell.Main.Navigation.ModalStack[^1], "_action") ?? Field<PrimaryButton>(AppShell.Main.Navigation.ModalStack[^1], "_continue"))!.Command!.Execute(null);
                    break;
                case "do":
                    // Bấm một nút của trang đang mở theo tên trường, ví dụ do:_googleButton
                    var button = Field<View>(AppShell.Main.CurrentPage, arg)!;
                    ((System.Windows.Input.ICommand)button.GetType().GetProperty("Command")!.GetValue(button)!).Execute(null);
                    break;
                case "fill":
                    // Điền một ô của trang đang mở, ví dụ fill:_password=abc
                    string[] pair = arg.Split('=', 2);
                    Field<Entry>(AppShell.Main.CurrentPage, pair[0])!.Text = pair[1];
                    break;
                case "back":
                    AppShell.Main.Navigation.ModalStack.LastOrDefault()?.SendBackButtonPressed();
                    break;
                case "data":
                    // Vẽ trang cần máy chủ bằng dữ liệu giả: data:league, data:event3, data:tet5
                    object sample = arg == "league" ? LabCeremonies.League() : arg == "paid" ? LabCeremonies.PaidOrder() : LabCeremonies.Festival(arg[^1] - '0', arg.StartsWith("tet"));
                    if (sample is EventsData events) Preferences.Default.Set($"festival_seen_{events.Events[0].Summary.EventId:N}", Math.Max(0, arg[^1] - '1'));
                    var shell = AppShell.Main.CurrentPage;
                    shell.GetType().BaseType!.GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(shell, [sample]);
                    break;
                case "pages":
                    // Dọn rác rồi đếm những trang đã rời mà vẫn còn sống. pages:0 thì chỉ đo, không dọn
                    if (arg != "0") Mark(LabMemory.Snapshot());
                    Mark($"gen2 {GC.CollectionCount(2)} lần, quản lý {GC.GetTotalMemory(false) / 1048576} MB; trang còn sống: {string.Join(", ", Pages.Where(w => w.IsAlive).GroupBy(w => w.Target?.GetType().Name).Select(g => $"{g.Key} {g.Count()}"))}");
                    break;
                case "memory":
                    // Mở rồi đóng nhiều màn ăn mừng, ghi lại bộ nhớ
                    var kinds = LabCeremonies.All.Select(c => c.Kind).ToArray();
                    var seen = new List<WeakReference>();
                    Mark($"bắt đầu {LabMemory.Snapshot()}");
                    for (int n = 1; n <= int.Parse(arg); n++)
                    {
                        var opened = await LabCeremonies.ShowAsync(kinds[n % kinds.Length]);
                        seen.Add(new WeakReference(opened));
                        await opened.PlayOnceAsync();
                        opened = null;
                        if (n % 10 != 0) continue;
                        await Task.Delay(500);
                        Mark($"lần {n}: {LabMemory.Snapshot()}, còn giữ {seen.Count(w => w.IsAlive)} màn");
                    }

                    break;
                case "leak":
                    // Món nào giữ trang lại sau khi đóng: mỗi món mở 6 lần, đếm số trang còn sống
                    foreach (var (label, make) in new (string, Func<View>)[]
                    {
                        ("chữ", () => new Label { Text = "x" }), ("nút chính", () => new PrimaryButton { Text = "x" }), ("nút viền", () => new OutlinedButton { Text = "x" }),
                        ("tia", () => new GraphicsView { Drawable = new LightRays() }), ("hạt", () => new ParticleView(new SparkBurst())),
                        ("lottie", () => new VfLottieView("medal")), ("rương 3D", () => { var v = new ClayChest(""); v.Loop("idle_ready"); return v; }), ("lottie lặp", () => { var v = new VfLottieView("medal"); v.Loop("idle"); return v; }),
                        ("flashy", () => new FlashyView(100)), ("cử chỉ", () => new Grid { GestureRecognizers = { new TapGestureRecognizer() } }),
                        ("viền", () => new Border { Content = new Label { Text = "x" } }), ("lặp", () => { var v = new Label { Text = "x" }; Motion.Loop(v, "l", 500, _ => { }); return v; }),
                        ("tiêu điểm", () => { var v = new PrimaryButton { Text = "x" }; v.Loaded += (_, _) => v.SetSemanticFocus(); return v; }),
                        ("đọc", () => { var v = new Label { Text = "x" }; v.Loaded += (_, _) => Announcer.Say("x"); return v; }),
                        ("mờ", () => { var v = new Label { Text = "x" }; v.Loaded += (_, _) => _ = Motion.Fade(v, 0.5); return v; })
                    })
                    {
                        var kept = new List<WeakReference>();
                        for (int n = 0; n < 6; n++)
                        {
                            await OpenCloseAsync(make, kept);
                        }

                        await Task.Delay(300);
                        LabMemory.Snapshot();
                        Mark($"giữ {label}: {kept.Count(w => w.IsAlive)}/6");
                    }

                    foreach (string kind in new[] { "flame:", "medal:Gold", "cup:stay", "outfit:hat_santa", "outfit:frame_golden_lotus", "loot:coin.png" })
                    {
                        var kept = new List<WeakReference>();
                        for (int n = 0; n < 4; n++) await CeremonyAsync(kind, kept, full: false);
                        LabMemory.Snapshot();
                        int quick = kept.Count(w => w.IsAlive);
                        kept.Clear();
                        for (int n = 0; n < 4; n++) await CeremonyAsync(kind, kept, full: true);
                        await Task.Delay(300);
                        LabMemory.Snapshot();
                        Mark($"giữ {kind}: đóng ngay {quick}/4, diễn hết {kept.Count(w => w.IsAlive)}/4");
                    }

                    break;

                    static async Task CeremonyAsync(string kind, List<WeakReference> kept, bool full)
                    {
                        var page = await LabCeremonies.ShowAsync(kind);
                        kept.Add(new WeakReference(page));
                        if (full) await page.PlayOnceAsync();
                        else await AppShell.Main.Navigation.PopModalAsync(animated: false);
                    }

                    static async Task OpenCloseAsync(Func<View> make, List<WeakReference> kept)
                    {
                        var page = new ContentPage { Content = new Grid { Children = { make() } } };
                        // Theo dõi món nằm trong trang: nó bị giữ thì lệnh và sự kiện của nó giữ luôn cả trang
                        kept.Add(new WeakReference(((Grid)page.Content).Children[0]));
                        await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
                        await Task.Delay(180);
                        await AppShell.Main.Navigation.PopModalAsync(animated: false);
                    }
                case "memory0":
                    // Mốc so sánh: trang trắng, chỉ có phần của MAUI
                    var blank = new List<WeakReference>();
                    Mark($"trắng bắt đầu {LabMemory.Snapshot()}");
                    for (int n = 1; n <= int.Parse(arg); n++)
                    {
                        var page = new ContentPage { Content = new Label { Text = "x" } };
                        blank.Add(new WeakReference(page));
                        await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
                        await Task.Delay(60);
                        await AppShell.Main.Navigation.PopModalAsync(animated: false);
                        page = null;
                        if (n % 10 != 0) continue;
                        await Task.Delay(500);
                        Mark($"trắng lần {n}: {LabMemory.Snapshot()}, còn giữ {blank.Count(w => w.IsAlive)} màn");
                    }

                    break;
                case "gallery":
                    // Những thứ chỉ hiện khi máy chủ có dữ liệu: mũ sự kiện và ba trạng thái rương
                    var stack = new VerticalStackLayout { Padding = 16, Spacing = 24 };
                    var hats = new HorizontalStackLayout { Spacing = 12 };
                    foreach (string key in new[] { "santa", "tet", "conical" })
                    {
                        hats.Add(new FlashyView(110, hat: key));
                    }

                    var chests = new HorizontalStackLayout { Spacing = 24 };
                    foreach (var state in Enum.GetValues<ChestState>()) chests.Add(new RewardChest { State = state, Size = 72 });
                    stack.Add(hats);
                    stack.Add(chests);
                    stack.Add(new HorizontalStackLayout { Spacing = 12, Children = { new Image { Source = "art_flashcards.png", WidthRequest = 160 }, new Image { Source = "art_trophy.png", WidthRequest = 160 } } });
                    await AppShell.Main.Navigation.PushModalAsync(new ContentPage { Content = stack }, animated: false);
                    break;
                case "vocab":
                    await Lesson().AddVocabularyToFlashcardsCommand.ExecuteAsync(null);
                    break;
                case "flip":
                    await ((StudyViewModel)AppShell.Main.CurrentPage.BindingContext).FlipCardCommand.ExecuteAsync(null);
                    break;
                case "drag":
                    // Đi đúng đường của ngón tay: bắt đầu, kéo dần, thả
                    var pan = AppShell.Main.CurrentPage.GetType().GetMethod("OnCardPanned", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    Pan(GestureStatus.Started, 0);
                    for (int i = 1; i <= 15; i++)
                    {
                        Pan(GestureStatus.Running, double.Parse(arg) * i / 15);
                        await Task.Delay(20);
                    }

                    await Task.Delay(250);
                    Pan(GestureStatus.Completed, 0);

                    void Pan(GestureStatus status, double x) => pan.Invoke(AppShell.Main.CurrentPage, [null, new PanUpdatedEventArgs(status, 1, x, 0)]);
                    break;
                case "share":
                    var target = log + ".share.png";
                    File.Copy(await StreakShareCard.RenderAsync(int.Parse(arg)), target, overwrite: true);
                    break;
                case "unlock":
                    // Diễn cảnh mở khóa bài kế tiếp trên lộ trình với tiến độ giả (không ghi gì xuống máy)
                    UnlockNext((LearnViewModel)AppShell.Main.CurrentPage.BindingContext);
                    break;
                case "state":
                    // state:Sleep, state:Wave...: màn trống với từng dáng của Flashy
                    await AppShell.Main.Navigation.PushModalAsync(new ContentPage
                    {
                        Content = new EmptyState { Mood = Enum.Parse<FlashyMood>(arg), Title = AppStrings.MatMang, Description = AppStrings.KiemTraKetNoiRoiThu, ActionText = AppStrings.ThuLai2 }
                    }, animated: false);
                    break;
                case "bones":
                    // Khung xương lúc máy chủ chậm, và Flashy lúc kéo để làm mới
                    var bones = new VerticalStackLayout { Padding = 20, Spacing = 12 };
                    foreach (double height in new double[] { 120, 72, 72 }) bones.Add(new SkeletonBox { BoxHeight = height });
                    var pull = new VfRefreshView { Body = bones };
                    await AppShell.Main.Navigation.PushModalAsync(new ContentPage { Content = pull }, animated: false);
                    await Task.Delay(1500);
                    pull.IsRefreshing = true;
                    await Task.Delay(2500);
                    pull.IsRefreshing = false;
                    break;
                case "onboard":
                    // onboard:1 … onboard:5: nhảy tới một bước của phần chào mừng
                    var welcome = AppShell.Main.CurrentPage;
                    var show = welcome.GetType().GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    show.Invoke(welcome, [Enum.ToObject(show.GetParameters()[0].ParameterType, int.Parse(arg))]);
                    break;
                case "welcomed":
                    // Coi như đã qua phần chào mừng rồi về lộ trình, để chụp các trang như người đang học
                    IPlatformApplication.Current!.Services.GetRequiredService<Services.IAppPreferencesService>().OnboardingCompleted = arg == "1";
                    if (arg != "1" || AppShell.Main.CurrentPage is not OnboardingPage) break;
                    // Lộ trình vừa mở trang này: lùi lại khi nó chưa vào xong thì điều hướng kẹt luôn
                    await Task.Delay(1000);
                    await AppShell.Main.GoToAsync("..", animate: false);
                    break;
                case "react":
                    // Bảng tin giả: bung dải cảm xúc của dòng đầu
                    var bar = new ReactionBar(_ => { }) { HorizontalOptions = LayoutOptions.Center };
                    await AppShell.Main.Navigation.PushModalAsync(new ContentPage { Content = bar }, animated: false);
                    await Task.Delay(600);
                    await bar.OpenAsync();
                    break;
                case "scroll":
                    if (AppShell.Main.CurrentPage.GetVisualTreeDescendants().OfType<CollectionView>().FirstOrDefault() is { } view) view.ScrollTo(int.Parse(arg), position: ScrollToPosition.Start, animate: false);
                    break;
                case "down":
                    // Cuộn trang tới một phần chiều dài: down:0.5, down:1
                    if (AppShell.Main.CurrentPage.GetVisualTreeDescendants().OfType<ScrollView>().FirstOrDefault(s => s.ContentSize.Height > s.Height) is { } long_)
                        // Khung cuộn đang ẩn thì lệnh cuộn không bao giờ xong
                        await Task.WhenAny(long_.ScrollToAsync(0, (long_.ContentSize.Height - long_.Height) * double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture), false), Task.Delay(1500));
                    break;
                case "skip":
                    // Trên trang bài học thật: phím quay lại đóng vai chạm và nút Tiếp tục
                    Field<LessonResultView>(AppShell.Main.CurrentPage, "_result")?.Back();
                    break;
                case "crash":
                    // crash:nut (văng trong hàng đợi giao diện), crash:cho (văng sau một await), crash:hinh (văng trong sự kiện của WinUI), crash:luong (văng ở luồng nền), crash:viec (việc nền hỏng không ai đợi)
                    // Câu lỗi cố ý mang thứ riêng tư để soi xem có lọt ra ngoài không
                    var secret = new InvalidOperationException(@"Không mở được C:\Users\Nguyen Van An\AppData\Local\VinaFlash\vinaflash.db3 của an.nguyen@example.com số 0912345678 câu 'I love my wife' token eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9");
                    if (arg == "luong") new Thread(() => throw secret).Start();
                    else if (arg == "cho") Later(secret);
                    else if (arg == "nhip") AppShell.Main.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(20), () => throw secret);
#if WINDOWS
                    else if (arg == "hinh" && AppShell.Main.Window.Handler?.PlatformView is Microsoft.UI.Xaml.Window { Content: Microsoft.UI.Xaml.FrameworkElement root })
                    {
                        root.SizeChanged += (_, _) => throw secret;
                        root.Margin = new Microsoft.UI.Xaml.Thickness(1);
                    }
#endif
                    else if (arg == "viec") _ = Task.Run(() => throw secret);
                    else AppShell.Main.Dispatcher.Dispatch(() => throw secret);
                    if (arg == "viec")
                    {
                        await Task.Delay(300);
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                    }
                    break;
                case "where":
                    Mark($"{AppShell.Main.CurrentState.Location} modal={AppShell.Main.Navigation.ModalStack.Count} page={AppShell.Main.CurrentPage.GetType().Name}");
                    break;
            }
        }
    }

    private static async void Later(Exception error)
    {
        await Task.Delay(20);
        throw error;
    }

#if WINDOWS
    private static readonly List<double> Gaps = [];
    private static long _lastFrame;

    private static void OnFrame(object? sender, object e)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_lastFrame != 0) Gaps.Add(System.Diagnostics.Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds);
        _lastFrame = now;
    }
#endif

    private static LessonResultView? Result { get; set; }

    private static LessonPlayerViewModel Lesson() => (LessonPlayerViewModel)AppShell.Main.CurrentPage.BindingContext;

    private static async Task<Guid> FirstLessonAsync(ILocalLearningRepository lessons)
    {
        var course = await lessons.GetCourseDetailAsync((await lessons.GetCoursesAsync())[0].Id);
        return course!.Units.SelectMany(u => u.Lessons).First().Id;
    }

    private static ExerciseDto Asked(LessonPlayerViewModel vm) =>
        (ExerciseDto)typeof(LessonPlayerViewModel).GetProperty("Now", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(vm)!;

    /// <summary>
    /// Làm trọn một bài theo số thứ tự trong khóa học (từ 0) và ghi lại app chấm mỗi câu ra sao. Mỗi bài cố ý sai một câu,
    /// vị trí đổi theo bài, để qua cả phần làm lại. Câu nói thì gõ câu thay, câu gõ chữ thì xen một câu gõ nhầm một ký tự.
    /// </summary>
    private static async Task PlayLessonAsync(int number, Action<string> mark)
    {
        var lessons = IPlatformApplication.Current!.Services.GetRequiredService<ILocalLearningRepository>();
        var course = await lessons.GetCourseDetailAsync((await lessons.GetCoursesAsync()).MaxBy(c => c.TotalLessons)!.Id);
        var target = course!.Units.SelectMany(u => u.Lessons).ElementAt(number);
        await AppShell.Main.GoToAsync($"lessonplayer?lessonId={target.Id}");
        for (int i = 0; i < 80 && (AppShell.Main.CurrentPage.BindingContext is not LessonPlayerViewModel ready || Field<LessonDetailDto>(ready, "_lesson") is null); i++) await Task.Delay(100);
        await Task.Delay(500);
        var vm = Lesson();
        AnswerReport? report = null;
        void Checked(AnswerReport r) => report = r;
        vm.AnswerChecked += Checked;
        int step = 0;
        for (; step < 40 && !vm.IsCompleted; step++)
        {
            var exercise = Asked(vm);
            bool redo = vm.IsRedo;
            string how = !redo && step == number % 12 && exercise.Type != ExerciseType.Speaking ? "wrong"
                : exercise.Type is ExerciseType.TranslateViToEn or ExerciseType.ListenAndType && step % 2 == 1 && !redo ? "almost" : "right";
            report = null;
            if (exercise.Type == ExerciseType.Speaking)
            {
                vm.SpeakingManualInput = vm.SpeakingTargetSentence;
                await vm.AssessSpeakingManualCommand.ExecuteAsync(null);
            }
            else
            {
                await AnswerAsync(how);
            }

            for (int i = 0; i < 30 && report is null; i++) await Task.Delay(50);
            mark($"BÀI {number}|{step}|{exercise.Type}|{(redo ? "lại " : "")}{how}|{report?.Outcome.ToString() ?? "KHÔNG CHẤM"}|{vm.IsChecked}|{vm.Prompt} {vm.SourceText}|{report?.Message}");
            await Task.Delay(200);
            await vm.NextExerciseCommand.ExecuteAsync(null);
            await Task.Delay(250);
        }

        vm.AnswerChecked -= Checked;
        mark($"XONG {number}|{target.Title}|{step} câu|xong={vm.IsCompleted}|lỗi={vm.ErrorMessage}");
        await Task.Delay(600);
        await AppShell.Main.GoToAsync("..", false);
        await Task.Delay(300);
    }

    /// <summary>Trả lời câu hiện tại: "right" đúng, "wrong" sai, "almost" gần đúng (chỉ câu gõ chữ).</summary>
    private static async Task AnswerAsync(string how)
    {
        var vm = Lesson();
        var exercise = Asked(vm);
        using var payload = System.Text.Json.JsonDocument.Parse(exercise.PayloadJson);
        var root = payload.RootElement;
        bool right = how == "right";
        switch (exercise.Type)
        {
            case ExerciseType.MultipleChoice or ExerciseType.ListenChoose:
                // Các lựa chọn đã bị xáo nên phải tìm theo chữ, không theo số thứ tự gốc
                string key = Get("options")[Get("correctIndex").GetInt32()].GetString()!;
                vm.SelectChoiceCommand.Execute(vm.ChoiceItems.First(c => (c.Text == key) == right));
                break;
            case ExerciseType.WordOrder:
                foreach (var word in Get("correctTokens").EnumerateArray().Select(t => t.GetString()).Skip(right ? 0 : 1).ToList())
                {
                    vm.ToggleWordTokenCommand.Execute(vm.WordBank.First(t => t.Word == word && !vm.SelectedWordTokens.Contains(t)));
                    await Task.Delay(120);
                }

                break;
            case ExerciseType.FillBlank when vm.Blank is { IsTyping: false } blank:
                // Đi qua khung điền từ như khi người học chạm, để chỗ trống được vẽ lại
                var box = Field<FillBlankView>(AppShell.Main.CurrentPage, "BlankBox")!;
                object slot = Field<System.Collections.IList>(box, "_slots")![blank.NextBlank]!;
                typeof(FillBlankView).GetMethod("Put", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(box,
                    [slot, blank.Bank.First(t => t.Word.Equals(Get("acceptedAnswers")[0].GetString(), StringComparison.OrdinalIgnoreCase) == right), null]);
                break;
            case ExerciseType.MatchPairs:
                if (!right)
                {
                    // Nối nhầm một cặp trước rồi mới nối đúng
                    string[][] sides = [.. Get("pairs").EnumerateArray().Take(2).Select(p => new[] { Of(p, "left").GetString()!, Of(p, "right").GetString()! })];
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.LeftMatchItems.First(n => n.Key == sides[0][0]));
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.RightMatchItems.First(n => n.Key == sides[1][1]));
                    await Task.Delay(900);
                }

                foreach (var pair in Get("pairs").EnumerateArray())
                {
                    string left = Of(pair, "left").GetString()!, match = Of(pair, "right").GetString()!;
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.LeftMatchItems.First(n => n.Key == left));
                    await vm.TapMatchNodeCommand.ExecuteAsync(vm.RightMatchItems.First(n => n.Key == match));
                }

                return;
            case ExerciseType.Speaking:
                await vm.SkipSpeakingCommand.ExecuteAsync(null);
                return;
            default:
                string answer = Get("acceptedAnswers")[0].GetString()!;
                vm.UserTextAnswer = how switch { "right" => answer, "almost" => answer[..^1] + (answer[^1] == 'x' ? 'y' : 'x'), _ => "???" };
                break;
        }

        await Task.Delay(250);
        vm.CheckAnswerCommand.Execute(null);

        System.Text.Json.JsonElement Get(string name) => Of(root, name);
        static System.Text.Json.JsonElement Of(System.Text.Json.JsonElement item, string name) =>
            item.EnumerateObject().First(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static T? Field<T>(object target, string name) =>
        (T?)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

    // ---------------------------------------------------------------- Chuỗi kết quả với dữ liệu giả

    public static LessonOutcome Sample(string kind)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        int streak = kind.Contains("m100") ? 100 : kind.Contains("m30") ? 30 : kind.Contains("m7") || kind.Contains("milestone") ? 7 : 12;
        bool plain = kind.Contains("plain");
        var quest = new QuestProgressDto(Guid.NewGuid(), "LESSONS", "Học 3 bài", "", QuestPeriod.Daily, "", 2, 3, false, false, false, 15, 0, null);
        var words = quest with { QuestId = Guid.NewGuid(), Code = "WORDS", Title = "Ôn 20 thẻ từ", CurrentValue = 8, TargetValue = 20 };
        return new LessonOutcome
        {
            Xp = 15,
            AccuracyPercent = plain ? 80 : 100,
            Seconds = 134,
            Coins = plain ? 0 : 20,
            Gems = kind.Contains("milestone") ? 2 : 0,
            IsProvisional = plain,
            Today = today,
            IsFirstOfDay = !plain,
            StreakBefore = streak - 1,
            StreakAfter = streak,
            FreezeUsed = kind.Contains("freeze"),
            StudyDays = [.. Enumerable.Range(kind.Contains("freeze") ? 2 : 1, 5).Select(i => today.AddDays(-i))],
            TodayXpBefore = 10,
            TodayXpAfter = 25,
            DailyGoalXp = 20,
            QuestsBefore = plain ? null : [quest, words],
            QuestsAfter = plain ? null : [quest with { CurrentValue = 3, IsCompleted = true, CanClaim = true }, words with { CurrentValue = 12 }],
            Badges = kind.Contains("badge") ? [new UnlockedAchievementDto(Guid.NewGuid(), "FIRST", "Bước đầu tiên", "Học xong bài đầu tiên", "badge", DateTime.UtcNow)] : [],
            Event = kind.Contains("badge") ? new ResultEvent("Giáng sinh", 5, "bông tuyết") : null
        };
    }

    public static async Task ShowResultAsync(LessonOutcome outcome, int serverDelay)
    {
        var provisional = LessonResultPlanner.Build(outcome).Summary with { Coins = 0, Gems = 0, IsProvisional = true };
        Result = new LessonResultView("Chào hỏi mỗi ngày", null, () => AppShell.Main.Navigation.PopModalAsync(animated: false));
        await AppShell.Main.Navigation.PushModalAsync(new ContentPage { Content = Result }, animated: false);
        await Result.RunAsync(provisional, PlanAsync());

        async Task<LessonResultPlan> PlanAsync()
        {
            await Task.Delay(serverDelay);
            return LessonResultPlanner.Build(outcome);
        }
    }
}
#endif
