using VinaFlash.Mobile.Resources.Strings;
using System.Text.Json;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Khung chung cho màn lấy dữ liệu từ máy chủ, đủ năm trạng thái: đang tải (khung xương), có dữ liệu,
/// trống, lỗi, mất mạng. Có bản lưu trong máy thì hiện ngay rồi cập nhật ngầm.
/// Nội dung là danh sách hàng trong CollectionView nên cuộn dài vẫn tái sử dụng phần tử.
/// </summary>
public abstract class VfDataPage<T> : ContentPage where T : class
{
    private readonly Grid _root;
    private readonly ContentView _banner = new() { Padding = new Thickness(20, 0) };
    private readonly Grid _host = new();
    private CollectionView? _list;
    private readonly ContentView _top = new() { Padding = new Thickness(20, 4) };
    private readonly double _bottom;
    private readonly TabHeader _header;
    // Đóng hộp thoại xác nhận làm trang tự tải lại, trùng lúc với lần tải sau khi mua, nhận quà...
    private readonly ReloadGate _reload = new();
    private readonly long _made = Environment.TickCount64;

    protected VfDataPage(string title, AppTab? tab = null, bool back = false, View? trailing = null)
    {
        Title = title;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        _bottom = tab is null ? 32 : 128;

        _root = new Grid { SafeAreaEdges = SafeAreaEdges.All, RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)] };
        _header = new TabHeader { Title = title, ShowBack = back, ShowProfile = tab is not null, Trailing = trailing };
        _root.Add(_header);
        _root.Add(_banner, 0, 1);
        _root.Add(_top, 0, 2);
        _root.Add(_host, 0, 3);
        _top.IsVisible = false;
        if (tab is { } active)
        {
            var bar = new AppTabBar { ActiveTab = active };
            _root.Add(bar);
            Grid.SetRowSpan(bar, 4);
        }

        // Đặt ngay từ khung hình đầu: đọc phiên đăng nhập trên máy yếu đã mất hơn một giây
        SetBody(Skeleton());
        Content = _root;
    }

    protected IApiClient Api { get; } = Service<IApiClient>();

    protected IVfDialogService Dialogs { get; } = Service<IVfDialogService>();

    /// <summary>Báo một việc đã xong mà không bắt người học bấm đóng.</summary>
    protected static void Toast(string message, ToastTone tone = ToastTone.Success) => Service<IVfOverlayService>().Toast(message, tone);

    /// <summary>Tiếng và nhịp rung cho một việc vừa thành công.</summary>
    protected static void Cheer(SoundEffect sound)
    {
        Service<ISoundEffectService>().Play(sound);
        Service<IHapticFeedbackService>().Play(HapticEffect.Success);
    }

    /// <summary>Tên tệp bản lưu của màn này.</summary>
    protected abstract string CacheName { get; }

    protected abstract Task<Result<T>> FetchAsync();

    /// <summary>Mỗi phần tử là một hàng; hàng chỉ được dựng khi cuộn tới.</summary>
    protected abstract IReadOnlyList<Func<View>> Rows(T data);

    /// <summary>Lớp phủ riêng của màn (hàng ghim đáy, màn kết quả). Được gọi lại mỗi lần vẽ.</summary>
    protected virtual void Decorate(T data, Grid root, CollectionView list)
    {
    }

    /// <summary>Gán vào StyleId của một hàng để hàng đó không bị chừa lề.</summary>
    protected const string Bleed = "bleed";

    private const string Bones = "skeleton";

    /// <summary>Màn tự vẽ phần đầu (khi có dữ liệu).</summary>
    protected virtual bool HidesHeader => false;

    /// <summary>Chỗ trống cuối danh sách, đủ cho nút ghim đáy.</summary>
    protected virtual double FooterHeight => 0;

    /// <summary>Phần đứng yên phía trên danh sách (thanh chuyển mục). Chỉ hiện khi có dữ liệu.</summary>
    protected View? Top
    {
        set => _top.Content = value;
    }

    protected static TService Service<TService>() where TService : notnull =>
        IPlatformApplication.Current!.Services.GetRequiredService<TService>();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => ReloadAsync());
    }

    protected Task ReloadAsync() => _reload.RunAsync(LoadAsync);

    private async Task LoadAsync()
    {
        try
        {
            var tokens = Service<ITokenStorageService>();
            if (string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync()))
            {
                _banner.Content = null;
                ShowGuest();
                return;
            }

            string path = await CachePathAsync(tokens);
            var cached = ReadCache(path);
            if (_list is null)
            {
                if (Waiting is null) SetBody(Skeleton());
                // Dựng danh sách từ bản lưu cũng mất vài giây trên máy yếu: để khung xương kịp lên hình trước đã
                if (cached is not null && Environment.TickCount64 - _made > PageBones.Patience) await Task.Delay(50);
            }

            if (cached is not null) Show(cached);

            var result = await FetchAsync();
            if (result.IsSuccess && result.Value is not null)
            {
                _banner.Content = null;
                Show(result.Value);
                WriteCache(path, result.Value);
                return;
            }

            bool offline = result.ErrorCode == "NETWORK_ERROR";
            string message = offline
                ? AppStrings.DangMatMang
                : result.ErrorCode == "HTTP_404"
                    ? AppStrings.MucNayChuaMoBanThu
                    : result.UserMessage(AppStrings.KhongTaiDuocDuLieu);

            if (cached is not null)
            {
                _banner.Content = new OfflineBanner
                {
                    Message = string.Format(AppStrings.DangHienDuLieuDaLuuFormat, message),
                    Command = Safely.Command(async () => await ReloadAsync())
                };
            }
            else if (result.ErrorCode == "HTTP_403")
            {
                ShowState(FlashyMood.Sleep, AppStrings.MucNayDangTat, message, null, null);
            }
            else
            {
                ShowState(offline ? FlashyMood.Unplugged : FlashyMood.Encourage, offline ? AppStrings.MatMang : AppStrings.ChuaTaiDuoc,
                    offline ? AppStrings.KiemTraKetNoiRoiThu : message, AppStrings.ThuLai2, ReloadAsync);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            ShowState(FlashyMood.Encourage, AppStrings.ChuaTaiDuoc, AppStrings.DaCoLoiBanThuLai, AppStrings.ThuLai2, ReloadAsync);
        }
    }

    /// <summary>Vẽ lại với dữ liệu đã bổ sung (tải thêm trang), giữ nguyên vị trí cuộn.</summary>
    protected void Append(T data) => Show(data);

    private void Show(T data)
    {
        var rows = Rows(data).ToList();
        if (rows.Count == 0)
        {
            ShowState(FlashyMood.Think, AppStrings.ChuaCoGiODay, AppStrings.HocThemMotBaiRoiQuay, AppStrings.DiHoc, () => Shell.Current.GoToAsync("//learn"));
            return;
        }

        // Giữ nguyên danh sách khi làm mới để không nhảy về đầu trang
        if (_list is not { } list)
        {
            _list = list = new CollectionView
            {
                SelectionMode = SelectionMode.None,
                RemainingItemsThreshold = 4,
                RemainingItemsThresholdReachedCommand = Safely.Command(NearEndAsync),
                ItemTemplate = new DataTemplate(() =>
                {
                    var cell = new ContentView { Padding = new Thickness(20, 6) };
                    cell.BindingContextChanged += (_, _) =>
                    {
                        var view = (cell.BindingContext as Func<View>)?.Invoke();
                        // Khung cảnh đầu trang tràn viền
                        cell.Padding = view?.StyleId == Bleed ? new Thickness(0) : new Thickness(20, 6);
                        cell.Content = view;
                    };
                    return cell;
                }),
                Footer = new BoxView { HeightRequest = Math.Max(_bottom, FooterHeight), Opacity = 0 }
            };
            SetBody(new VfRefreshView { Body = list, Command = new AsyncRelayCommand(ReloadAsync) });
        }

        list.ItemsSource = rows;
        _header.IsVisible = !HidesHeader;
        _top.IsVisible = _top.Content is not null;
        Decorate(data, _root, list);
    }

    private View? Waiting => _host.Children.OfType<View>().FirstOrDefault(v => v.StyleId == Bones);

    /// <summary>Đổi phần thân trang; khung xương tan dần để lộ nội dung chứ không biến mất đột ngột.</summary>
    private void SetBody(View view)
    {
        var skeleton = Waiting;
        _host.Clear();
        _host.Add(view);
        if (skeleton is null || skeleton.Opacity < 0.05) return; // chưa kịp hiện thì khỏi phải tan
        skeleton.InputTransparent = true;
        _host.Add(skeleton);
        _ = LeaveAsync();

        async Task LeaveAsync()
        {
            await Motion.Fade(skeleton, 0, MotionTokens.Exit);
            _host.Remove(skeleton);
        }
    }

    /// <summary>Lời mời và khung mờ dành cho khách, mỗi trang một kiểu.</summary>
    protected virtual (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.KhachBanHoc, AppStrings.KhachBanHoc2, GuestPeek.Friends(), FlashyMood.Wave);

    private void ShowGuest()
    {
        _top.IsVisible = false;
        _header.IsVisible = true;
        _list = null;
        var (title, text, peek, mood) = Guest;
        SetBody(new GuestGate(title, text, peek, mood, () => Shell.Current.GoToAsync("auth"), () => Shell.Current.GoToAsync("auth?mode=register"))
        {
            Padding = new Thickness(0, 0, 0, _bottom > 32 ? 104 : 0)
        });
    }

    private void ShowState(FlashyMood mood, string title, string description, string? action, Func<Task>? onAction)
    {
        _top.IsVisible = false;
        _header.IsVisible = true; // trạng thái trống và lỗi luôn có nút quay lại
        _list = null;
        SetBody(new EmptyState
        {
            Mood = mood,
            Title = title,
            Description = description,
            ActionText = action ?? string.Empty,
            ActionCommand = onAction is null ? null : Safely.Command(async () => await onAction()),
            VerticalOptions = LayoutOptions.Center
        });
    }

    /// <summary>Khung xương giống bố cục thật của trang.</summary>
    protected virtual PageShape Shape => PageShape.Cards;

    /// <summary>Cuộn gần cuối danh sách thì gọi; chỉ trang tải theo từng phần mới cần.</summary>
    protected virtual Task NearEndAsync() => Task.CompletedTask;

    private View Skeleton()
    {
        var stack = (VerticalStackLayout)PageBones.For(Shape);
        stack.StyleId = Bones;
        _ = ExplainSlowAsync(stack);
        return stack;
    }

    /// <summary>Máy chủ ngủ có thể mất cả phút mới dậy: chờ lâu thì nói một câu để không tưởng app treo.</summary>
    private static async Task ExplainSlowAsync(VerticalStackLayout stack)
    {
        await Task.Delay(TimeSpan.FromSeconds(6));
        if (stack.Parent is null) return;
        var note = Styled(AppStrings.ChoThemChut, "VfCaption");
        note.HorizontalTextAlignment = TextAlignment.Center;
        note.Opacity = 0;
        stack.Add(note);
        await Motion.Fade(note, 1);
    }

    // Tách theo tài khoản để đăng nhập tài khoản khác không thấy dữ liệu cũ
    private async Task<string> CachePathAsync(ITokenStorageService tokens) =>
        Path.Combine(FileSystem.CacheDirectory, $"screen_{CacheName}_{(await tokens.GetCachedUserAsync())?.Id:N}.json");

    private static T? ReadCache(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static void WriteCache(string path, T data)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(data));
        }
        catch (IOException)
        {
            // Mất bản lưu thì lần sau tải lại, không cần báo
        }
    }

    // ----- Mảnh giao diện dùng chung -----

    /// <summary>Thanh chuyển mục: mục đang chọn tô màu nhấn.</summary>
    protected static View Segments(string selected, Action<string> select, params (string Key, string Text)[] items)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var (key, text) in items)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.Add(new OutlinedButton
            {
                Text = text,
                IsCompact = true,
                Tone = key == selected ? ComponentTone.Accent : ComponentTone.Neutral,
                Command = new Command(() => select(key))
            }, grid.ColumnDefinitions.Count - 1);
        }

        return grid;
    }

    protected static View Note(string title, string description, FlashyMood mood = FlashyMood.Think) => new SurfaceCard
    {
        Content = Line(new FlashyView(64, mood), Column(Styled(title, "VfHeading"), Styled(description, "VfCaption")))
    };

    /// <summary>Gọi một thao tác; lỗi thì báo, thành công thì tải lại.</summary>
    protected async Task<bool> RunAsync<TValue>(Func<Task<Result<TValue>>> action, string failureTitle)
    {
        var result = await action();
        if (result.IsSuccess)
        {
            await ReloadAsync();
            return true;
        }

        await Dialogs.AlertAsync(failureTitle, result.ErrorCode == "NETWORK_ERROR"
            ? AppStrings.KiemTraKetNoiMangRoi
            : result.UserMessage(AppStrings.BanThuLaiSau));
        return false;
    }

    protected static Label Styled(string text, string style)
    {
        var label = new Label { Text = text, VerticalOptions = LayoutOptions.Center };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    protected static View Card(params View[] children)
    {
        var stack = new VerticalStackLayout { Spacing = 8 };
        foreach (var child in children) stack.Add(child);
        return new SurfaceCard { Content = stack };
    }

    // Việc phụ (Neutral) dùng nút viền, để mỗi thẻ chỉ có một nút nổi bật
    protected static View Action(string text, Func<Task> onTap, ComponentTone tone = ComponentTone.Success, bool enabled = true)
    {
        var command = Safely.Command(async () => await onTap(), () => enabled);
        return tone == ComponentTone.Neutral
            ? new OutlinedButton { Text = text, Command = command }
            : new PrimaryButton { Text = text, Tone = tone, ButtonEnabled = enabled, Command = command };
    }

    protected static View Line(View leading, View middle, View? trailing = null)
    {
        var grid = new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)]
        };
        grid.Add(leading);
        grid.Add(middle, 1);
        if (trailing is not null) grid.Add(trailing, 2);
        return grid;
    }

    protected static View Column(params View[] children)
    {
        var stack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        foreach (var child in children) stack.Add(child);
        return stack;
    }

    protected static Image Picture(string source, double size) =>
        new() { Source = source, WidthRequest = size, HeightRequest = size, Aspect = Aspect.AspectFit, VerticalOptions = LayoutOptions.Center };
}
