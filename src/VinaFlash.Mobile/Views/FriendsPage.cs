using VinaFlash.Application.Common;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

public sealed record FriendsData(
    List<FriendSummaryDto> Friends,
    List<FriendRequestDto> Requests,
    PrivacySettingsDto? Privacy,
    string? Restriction);

/// <summary>Thêm bạn: danh sách bạn, lời mời, tìm bạn và quyền riêng tư hồ sơ.</summary>
public sealed class FriendsPage : VfDataPage<FriendsData>, IQueryAttributable
{
    private string _tab = "friends";
    private string _query = string.Empty;
    private List<UserSearchResultDto>? _results;
    private string? _searchError;
    private bool _searching;
    private bool _searchRequested;
    private FriendsData? _data;

    public FriendsPage() : base("Thêm bạn", back: true)
    {
    }

    protected override string CacheName => "friends";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() == "privacy") _tab = "privacy";
        if (query.TryGetValue("code", out var code) && code?.ToString() is { Length: > 0 } value)
        {
            // Đến từ liên kết mời: điền sẵn mã và tìm luôn
            _tab = "search";
            _query = Uri.UnescapeDataString(value);
            _results = null;
            _searchRequested = true;
        }

        query.Clear();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_searchRequested) return;
        _searchRequested = false;
        await SearchAsync();
    }

    protected override async Task<Result<FriendsData>> FetchAsync()
    {
        var friends = await Api.GetFriendsAsync();
        var privacy = await Api.GetPrivacySettingsAsync();

        // Dưới 16 tuổi vẫn phải chỉnh được quyền riêng tư
        if (friends.ErrorCode == "HTTP_403")
        {
            return Result<FriendsData>.Success(new FriendsData([], [], privacy.Value, friends.ErrorMessage));
        }

        if (!friends.IsSuccess)
        {
            return Result<FriendsData>.Failure(friends.ErrorCode ?? "ERROR", friends.ErrorMessage ?? "Không tải được danh sách bạn.");
        }

        var requests = await Api.GetPendingFriendRequestsAsync();
        return Result<FriendsData>.Success(new FriendsData([.. friends.Value ?? []], [.. requests.Value ?? []], privacy.Value, null));
    }

    protected override IReadOnlyList<Func<View>> Rows(FriendsData data)
    {
        _data = data;
        int incoming = data.Requests.Count(r => r.IsIncoming);
        Top = Segments(_tab, Select,
            ("friends", "Bạn bè"), ("requests", incoming > 0 ? $"Lời mời ({incoming})" : "Lời mời"),
            ("search", "Tìm bạn"), ("privacy", "Riêng tư"));

        if (_tab == "privacy") return PrivacyRows(data);
        if (data.Restriction is { } restriction) return [() => Note("Kết bạn đang tắt", restriction)];
        return _tab switch
        {
            "requests" => RequestRows(data),
            "search" => SearchRows(),
            _ => FriendRows(data)
        };
    }

    private void Select(string tab)
    {
        _tab = tab;
        Redraw();
    }

    private void Redraw()
    {
        if (_data is not null) Append(_data);
    }

    private IReadOnlyList<Func<View>> FriendRows(FriendsData data)
    {
        var rows = new List<Func<View>>
        {
            () => Action("MỜI BẠN (MÃ QR)", () => Shell.Current.GoToAsync("invite"), ComponentTone.Accent)
        };
        if (data.Friends.Count == 0)
        {
            rows.Add(() => Note("Chưa có bạn bè", "Tìm bạn bằng tên người dùng, hoặc đưa mã QR cho bạn quét."));
            return rows;
        }

        foreach (var friend in data.Friends)
        {
            rows.Add(() => Card(
                Person(friend.DisplayName, friend.Username,
                    friend.CurrentStreak is { } streak ? $"{friend.TotalXp} XP · chuỗi {streak} ngày" : $"{friend.TotalXp} XP"),
                Pair(
                    Action("HỒ SƠ", () => OpenProfileAsync(friend.Username), ComponentTone.Neutral),
                    Action("HỦY KẾT BẠN", () => RemoveAsync(friend), ComponentTone.Error))));
        }

        return rows;
    }

    private IReadOnlyList<Func<View>> RequestRows(FriendsData data)
    {
        if (data.Requests.Count == 0) return [() => Note("Không có lời mời nào", "Lời mời đến và đã gửi sẽ hiện ở đây.")];

        var rows = new List<Func<View>>();
        foreach (var request in data.Requests.OrderByDescending(r => r.IsIncoming))
        {
            rows.Add(() => Card(
                Person(request.DisplayName, request.Username, request.IsIncoming ? "Muốn kết bạn với bạn" : "Đang chờ đồng ý"),
                request.IsIncoming
                    ? Pair(
                        Action("ĐỒNG Ý", () => RunAsync(() => Api.RespondFriendRequestAsync(request.FriendshipId, true), "Chưa đồng ý được")),
                        Action("TỪ CHỐI", () => RunAsync(() => Api.RespondFriendRequestAsync(request.FriendshipId, false), "Chưa từ chối được"), ComponentTone.Neutral))
                    : Action("THU HỒI", () => RunAsync(() => Api.RemoveOrCancelFriendAsync(request.OtherUserId), "Chưa thu hồi được"), ComponentTone.Neutral)));
        }

        return rows;
    }

    private IReadOnlyList<Func<View>> SearchRows()
    {
        var rows = new List<Func<View>>
        {
            () =>
            {
                var entry = new Entry { Placeholder = "Tên người dùng hoặc mã kết bạn", Text = _query, ReturnType = ReturnType.Search };
                entry.TextChanged += (_, e) => _query = e.NewTextValue ?? string.Empty;
                entry.Completed += async (_, _) => await SearchAsync();
                return Card(entry, Action("TÌM", SearchAsync));
            }
        };

        if (_searching)
        {
            rows.Add(() => new SkeletonBox { HeightRequest = 72 });
        }
        else if (_searchError is not null)
        {
            rows.Add(() => Note("Chưa tìm được", _searchError));
        }
        else if (_results is { Count: 0 })
        {
            rows.Add(() => Note("Không tìm thấy ai", "Kiểm tra lại tên người dùng hoặc mã kết bạn."));
        }
        else if (_results is not null)
        {
            foreach (var user in _results) rows.Add(() => ResultRow(user));
        }

        rows.Add(() => Action("MÃ CỦA TÔI", () => Shell.Current.GoToAsync("invite"), ComponentTone.Accent));
        return rows;
    }

    private View ResultRow(UserSearchResultDto user)
    {
        string status = user.RelationshipStatus switch
        {
            FriendshipStatus.Accepted => "Đã là bạn bè",
            FriendshipStatus.Pending => user.IsIncomingRequest ? "Đang gửi lời mời cho bạn" : "Đã gửi lời mời",
            _ => user.TitleName ?? "Học viên VinaFlash"
        };
        var profile = Action("HỒ SƠ", () => OpenProfileAsync(user.Username), ComponentTone.Neutral);
        return Card(
            Person(user.DisplayName, user.Username, status),
            user.RelationshipStatus is null
                ? Pair(profile, Action("KẾT BẠN", async () =>
                {
                    if (await RunAsync(() => Api.SendFriendRequestAsync(user.UserId), "Chưa gửi được")) await SearchAsync();
                }))
                : profile);
    }

    private IReadOnlyList<Func<View>> PrivacyRows(FriendsData data)
    {
        if (data.Privacy is not { } privacy)
        {
            return [() => Note("Chưa tải được cài đặt", "Kiểm tra kết nối rồi mở lại trang này.")];
        }

        return
        [
            () => Styled("Ai xem được hồ sơ của bạn?", "VfHeading"),
            () => Segments(privacy.Visibility.ToString(),
                key => _ = SaveAsync(privacy with { Visibility = Enum.Parse<ProfileVisibility>(key) }),
                (nameof(ProfileVisibility.Private), "Riêng tư"),
                (nameof(ProfileVisibility.FriendsOnly), "Bạn bè"),
                (nameof(ProfileVisibility.Public), "Công khai")),
            () => Switch("Hiện chuỗi ngày trên hồ sơ", privacy.ShowStreakOnProfile,
                on => _ = SaveAsync(privacy with { ShowStreakOnProfile = on })),
            () => Switch("Chia sẻ thành tích lên bảng tin", privacy.ShowActivityOnFeed,
                on => _ = SaveAsync(privacy with { ShowActivityOnFeed = on }))
        ];
    }

    private static View Switch(string title, bool value, Action<bool> changed)
    {
        var toggle = new VfToggleSwitch { IsToggled = value, VerticalOptions = LayoutOptions.Center };
        SemanticProperties.SetDescription(toggle, title);
        toggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == VfToggleSwitch.IsToggledProperty.PropertyName && toggle.IsToggled != value) changed(toggle.IsToggled);
        };

        var row = new Grid { MinimumHeightRequest = 56, ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        row.Add(Styled(title, "VfBody"));
        row.Add(toggle, 1);
        return row;
    }

    private async Task SaveAsync(PrivacySettingsDto settings)
    {
        var result = await Api.UpdatePrivacySettingsAsync(settings);
        if (!result.IsSuccess)
        {
            await Dialogs.AlertAsync("Chưa lưu được", result.ErrorMessage ?? "Kiểm tra kết nối rồi thử lại nhé.");
            Redraw();
            return;
        }

        await ReloadAsync();
    }

    private async Task SearchAsync()
    {
        if (_searching) return;
        _searchError = SocialPrivacyPolicy.IsLikelyEmailQuery(_query)
            ? "Không tìm theo email để giữ an toàn. Hãy nhập tên người dùng hoặc mã kết bạn."
            : _query.Trim().Length < 2 ? "Nhập ít nhất 2 ký tự." : null;
        if (_searchError is not null)
        {
            _results = null;
            Redraw();
            return;
        }

        _searching = true;
        Redraw();
        var result = await Api.SearchUsersAsync(_query.Trim());
        _searching = false;
        _results = result.IsSuccess ? [.. result.Value ?? []] : null;
        _searchError = result.IsSuccess ? null
            : result.ErrorCode == "NETWORK_ERROR" ? "Đang mất mạng." : result.ErrorMessage ?? "Bạn thử lại sau.";
        Redraw();
    }

    private async Task RemoveAsync(FriendSummaryDto friend)
    {
        if (!await Dialogs.ConfirmAsync("Hủy kết bạn", $"Hủy kết bạn với {friend.DisplayName}?", "Hủy kết bạn", "Giữ lại", isDanger: true))
        {
            return;
        }

        await RunAsync(() => Api.RemoveOrCancelFriendAsync(friend.UserId), "Chưa hủy được");
    }

    private static Task OpenProfileAsync(string username) =>
        Shell.Current.GoToAsync($"public-profile?username={Uri.EscapeDataString(username)}");

    private static View Person(string name, string username, string detail) => Line(
        new AvatarBubble { DisplayName = name, Size = 40 },
        Column(Styled(name, "VfBody"), Styled($"@{username}", "VfCaption"), Styled(detail, "VfCaption")));

    private static View Pair(View first, View second)
    {
        var grid = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        grid.Add(first);
        grid.Add(second, 1);
        return grid;
    }
}
