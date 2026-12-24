#if DEBUG || VF_LAB
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>Trang trưng bày component, chỉ có trong bản debug.</summary>
public sealed class ComponentGalleryPage : ContentPage
{
    private static readonly string[] Art =
    [
        "tab_learn", "tab_practice", "tab_quests", "tab_league", "tab_social",
        "chest_locked", "chest_ready", "chest_open", "coin", "gem", "shield", "flame", "flame_off",
        "cup_bronze", "cup_silver", "cup_gold", "cup_platinum", "cup_diamond",
        "flashy_hello", "flashy_happy", "flashy_cheer", "flashy_sleepy", "flashy_thinking", "flashy_celebrate"
    ];

    private readonly VerticalStackLayout _body = new() { Spacing = 16, Padding = new Thickness(20, 12, 20, 40) };
    private readonly List<VfComponent> _stateful = [];
    private string _state = "Thường";

    public ComponentGalleryPage(IAppPreferencesService preferences)
    {
        Shell.SetNavBarIsVisible(this, false);

        var controls = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        controls.Add(Control("Quay lại", async () => await Shell.Current.GoToAsync("..")));
        controls.Add(Control("Sáng / tối", () =>
        {
            var app = Microsoft.Maui.Controls.Application.Current!;
            app.UserAppTheme = app.RequestedTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        }));
        controls.Add(Control("Tương phản", () => DesignTheme.SetHighContrast(!DesignTheme.IsHighContrast)));
        controls.Add(Control("Vô hiệu", () => SetState("Vô hiệu")));
        controls.Add(Control("Đang tải", () => SetState("Đang tải")));
        controls.Add(Control("Thường", () => SetState("Thường")));

        var root = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        root.Add(new VerticalStackLayout { Padding = new Thickness(12, 8), Children = { controls } });
        root.Add(new ScrollView { Content = _body }, 0, 1);

        var tabBar = new AppTabBar { BadgedTabs = [AppTab.Quests] };
        _stateful.Add(tabBar);
        root.Add(tabBar, 0, 2);
        Content = root;

        BuildSections();

        // Trả lại lựa chọn của người dùng khi rời trang
        Disappearing += (_, _) => DesignTheme.SetHighContrast(preferences.HighContrastEnabled);
    }

    private void BuildSections()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        Section("Sáu kiểu chữ");
        foreach (var (style, sample) in new[]
        {
            ("VfDisplay", "Chuỗi 12 ngày"), ("VfTitle", "Nhiệm vụ"), ("VfHeading", "Nhiệm vụ hôm nay"),
            ("VfBody", "Học mỗi ngày một chút để nhớ lâu hơn."), ("VfLabel", "Nhãn mục"), ("VfCaption", "Chú thích phụ")
        })
        {
            var label = new Label { Text = sample };
            label.SetDynamicResource(StyleProperty, style);
            _body.Add(label);
        }

        Section("Nút");
        _body.Add(new PrimaryButton { Text = "Tiếp tục" });
        _body.Add(new PrimaryButton { Text = "Nhận thưởng", Tone = ComponentTone.Accent });
        _body.Add(new PrimaryButton { Text = "Xóa bộ thẻ", Tone = ComponentTone.Error });
        _body.Add(new PrimaryButton { Text = "Đang lưu", IsLoading = true });
        _body.Add(new PrimaryButton { Text = "Chưa thể bấm", ButtonEnabled = false });
        _body.Add(new OutlinedButton { Text = "Để sau", Tone = ComponentTone.Neutral });

        Section("TabHeader và VfIconButton");
        var trailing = new VfIconButton { IconSource = "ic_add_friend.png", Description = "Thêm bạn", BadgeCount = 3 };
        _stateful.Add(trailing);
        Add(new TabHeader { Title = "Bạn bè", Trailing = trailing, Margin = new Thickness(-20, 0) });

        Section("SectionHeader và CountdownLabel");
        Add(new SectionHeader { Title = "Nhiệm vụ hằng ngày", EndsAtUtc = DateTime.UtcNow.AddHours(7) });
        Add(new SectionHeader { Title = "Giải đấu tuần", EndsAtUtc = DateTime.UtcNow.AddDays(3).AddHours(2) });
        Add(new CountdownLabel { EndsAtUtc = DateTime.UtcNow.AddMinutes(-1) });

        Section("ListRow");
        Add(new ListRow { IconSource = "ic_bell.png", Title = "Thông báo", BadgeCount = 5 });
        Add(new ListRow { IconSource = "ic_book.png", Title = "Sổ từ" });

        Section("RewardChest: khóa, sẵn sàng (chạm thử), đã mở");
        var chests = new HorizontalStackLayout { Spacing = 24 };
        foreach (var state in new[] { ChestState.Locked, ChestState.Ready, ChestState.Opened })
        {
            var chest = new RewardChest { State = state, Size = 72 };
            chest.Claimed += (_, _) => chest.State = ChestState.Opened;
            _stateful.Add(chest);
            chests.Add(chest);
        }

        _body.Add(chests);

        Section("ProgressWithChest");
        Add(new ProgressWithChest { Title = "Kiếm 30 XP", Current = 18, Target = 30 });
        Add(new ProgressWithChest { Title = "Học 1 bài", Current = 1, Target = 1 });
        Add(new ProgressWithChest { Title = "Ôn 10 thẻ", Current = 10, Target = 10, IsClaimed = true });

        Section("DualProgressBar");
        Add(new DualProgressBar { MyValue = 140, PartnerValue = 90, Target = 400, PartnerName = "Minh Anh" });

        Section("EventBadge");
        Add(new EventBadge { EventName = "Mùa đông ấm", EndsAtUtc = DateTime.UtcNow.AddDays(5).AddHours(1) });

        Section("RewardTrack");
        Add(new RewardTrack
        {
            Items =
            [
                new("50 XP", ChestState.Opened), new("Mốc 100", ChestState.Ready, "chest_ready.png"),
                new("Mốc 200", ChestState.Locked), new("Mốc 300", ChestState.Locked), new("Mốc 500", ChestState.Locked)
            ]
        });

        Section("StreakCalendar");
        var studied = Enumerable.Range(1, 9).Select(i => today.AddDays(-i * (i > 4 ? 2 : 1))).Append(today).ToHashSet();
        studied.Remove(today.AddDays(-3));
        Add(new StreakCalendar { StudiedDays = studied, FrozenDays = new HashSet<DateOnly> { today.AddDays(-3) } });

        Section("AvatarBubble");
        var avatars = new HorizontalStackLayout { Spacing = 16 };
        foreach (var (name, streak) in new (string?, int)[] { ("Minh Anh", 12), ("Bảo", 0), (null, 0) })
        {
            var avatar = new AvatarBubble { DisplayName = name, Streak = streak };
            _stateful.Add(avatar);
            avatars.Add(avatar);
        }

        _body.Add(avatars);

        Section("OfflineBanner");
        Add(new OfflineBanner { Command = new Command(() => { }) });

        Section("Trạng thái trống");
        _body.Add(new EmptyState
        {
            ImageSource = "empty_state.png",
            Title = "Chưa có bộ thẻ nào",
            Description = "Tạo bộ thẻ đầu tiên để bắt đầu ôn tập."
        });

        Section("Thành phần có sẵn");
        _body.Add(new VfProgressBar { Progress = 0.6 });
        _body.Add(new VfToggleSwitch { IsToggled = true, HorizontalOptions = LayoutOptions.Start });
        _body.Add(new SkeletonBox { BoxHeight = 40 });

        Section("Hình vẽ");
        var art = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var name in Art)
        {
            var image = new Image { Source = name + ".png", WidthRequest = 56, HeightRequest = 56, Margin = 6 };
            SemanticProperties.SetDescription(image, name);
            art.Add(image);
        }

        _body.Add(art);
    }

    private void SetState(string state)
    {
        _state = state;
        foreach (var component in _stateful)
        {
            component.IsLoading = _state == "Đang tải";
            component.IsEnabled = _state != "Vô hiệu";
        }
    }

    private void Add(VfComponent component)
    {
        _stateful.Add(component);
        _body.Add(component);
    }

    private void Section(string title)
    {
        var label = new Label { Text = title, Margin = new Thickness(0, 16, 0, 0) };
        label.SetDynamicResource(StyleProperty, "VfLabel");
        _body.Add(label);
    }

    private static Button Control(string text, Action action)
    {
        var button = new Button { Text = text, FontSize = 13, TextColor = ThemeTokenHelper.Get("OnColor"), BackgroundColor = ThemeTokenHelper.Get("QuestProgressPartner"), Margin = 4, Padding = new Thickness(12, 0), HeightRequest = 48 };
        button.Clicked += (_, _) => action();
        return button;
    }
}
#endif
