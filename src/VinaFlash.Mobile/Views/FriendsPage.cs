using VinaFlash.Mobile.Resources.Strings;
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

    public FriendsPage() : base(AppStrings.TabSocial, back: true)
    {
    }

    protected override string CacheName => "friends";

    protected override PageShape Shape => PageShape.Friends;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() is "privacy" or "requests") _tab = tab.ToString()!;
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

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        if (!_searchRequested) return;
        _searchRequested = false;
        await SearchAsync();
    }

    protected override async Task<Result<FriendsData>> FetchAsync()
    {
        // Hỏi cùng lúc: hỏi lần lượt thì mạng hỏng phải chờ gấp đôi mới báo
        var (friendsTask, privacyTask) = (Api.GetFriendsAsync(), Api.GetPrivacySettingsAsync());
        await Task.WhenAll(friendsTask, privacyTask);
        var (friends, privacy) = (friendsTask.Result, privacyTask.Result);

        // Dưới 16 tuổi vẫn phải chỉnh được quyền riêng tư
        if (friends.ErrorCode == "HTTP_403")
        {
            return Result<FriendsData>.Success(new FriendsData([], [], privacy.Value, friends.UserMessage(AppStrings.KhongTaiDuocDanhSachBan)));
        }

        if (!friends.IsSuccess)
        {
            return Result<FriendsData>.Failure(friends.ErrorCode ?? "ERROR", friends.UserMessage(AppStrings.KhongTaiDuocDanhSachBan));
        }

        var requests = await Api.GetPendingFriendRequestsAsync();
        return Result<FriendsData>.Success(new FriendsData([.. friends.Value ?? []], [.. requests.Value ?? []], privacy.Value, null));
    }

    protected override IReadOnlyList<Func<View>> Rows(FriendsData data)
    {
        _data = data;
        int incoming = data.Requests.Count(r => r.IsIncoming);
        Top = Segments(_tab, Select,
            ("friends", AppStrings.TabSocial), ("requests", incoming > 0 ? string.Format(AppStrings.LoiMoiFormat, incoming) : AppStrings.LoiMoi),
            ("search", AppStrings.TimBan), ("privacy", AppStrings.RiengTu));

        if (_tab == "privacy") return PrivacyRows(data);
        if (data.Restriction is { } restriction) return [() => Note(AppStrings.KetBanDangTat, restriction)];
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
            () => Action(AppStrings.MoiBanMaQr, () => AppShell.Main.GoToAsync("invite"), ComponentTone.Accent)
        };
        if (data.Friends.Count == 0)
        {
            rows.Add(() => Note(AppStrings.ChuaCoBanBe, AppStrings.TimBanBangTenNguoiDung));
            return rows;
        }

        foreach (var friend in data.Friends)
        {
            rows.Add(() => Card(
                Person(friend.Avatar, friend.DisplayName, friend.Username,
                    friend.CurrentStreak is { } streak ? string.Format(AppStrings.XpChuoiNgayFormat, friend.TotalXp, streak) : $"{friend.TotalXp} XP"),
                Pair(
                    Action(AppStrings.HoSo, () => OpenProfileAsync(friend.Username), ComponentTone.Neutral),
                    Action(AppStrings.HuyKetBan2, () => RemoveAsync(friend), ComponentTone.Neutral))));
        }

        return rows;
    }

    private IReadOnlyList<Func<View>> RequestRows(FriendsData data)
    {
        if (data.Requests.Count == 0) return [() => Note(AppStrings.KhongCoLoiMoiNao, AppStrings.LoiMoiDenVaDaGui)];

        var rows = new List<Func<View>>();
        foreach (var request in data.Requests.OrderByDescending(r => r.IsIncoming))
        {
            rows.Add(() => Card(
                Person(request.Avatar, request.DisplayName, request.Username, request.IsIncoming ? AppStrings.MuonKetBanVoiBan : AppStrings.DangChoDongY),
                request.IsIncoming
                    ? Pair(
                        Action(AppStrings.DongY2, async () =>
                        {
                            if (await RunAsync(() => Api.RespondFriendRequestAsync(request.FriendshipId, true), AppStrings.ChuaDongYDuoc)) Cheer(SoundEffect.Good);
                        }),
                        Action(AppStrings.TuChoi, () => RunAsync(() => Api.RespondFriendRequestAsync(request.FriendshipId, false), AppStrings.ChuaTuChoiDuoc), ComponentTone.Neutral))
                    : Action(AppStrings.ThuHoi, () => RunAsync(() => Api.RemoveOrCancelFriendAsync(request.OtherUserId), AppStrings.ChuaThuHoiDuoc), ComponentTone.Neutral)));
        }

        return rows;
    }

    private IReadOnlyList<Func<View>> SearchRows()
    {
        var rows = new List<Func<View>>
        {
            () =>
            {
                var entry = new Entry { Placeholder = AppStrings.TenNguoiDungHoacMaKet, Text = _query, MaxLength = 40, ReturnType = ReturnType.Search };
                entry.IsSpellCheckEnabled = entry.IsTextPredictionEnabled = false;
                SemanticProperties.SetDescription(entry, AppStrings.TenNguoiDungHoacMaKet);
                entry.TextChanged += (_, e) => _query = e.NewTextValue ?? string.Empty;
                entry.Completed += (_, _) => Safely.Run(() => SearchAsync());
                return Card(entry, Action(AppStrings.Tim, SearchAsync));
            }
        };

        if (_searching)
        {
            rows.Add(() => new SkeletonBox { HeightRequest = 72 });
        }
        else if (_searchError is not null)
        {
            rows.Add(() => Note(AppStrings.ChuaTimDuoc, _searchError));
        }
        else if (_results is { Count: 0 })
        {
            rows.Add(() => Note(AppStrings.KhongTimThayAi, AppStrings.KiemTraLaiTenNguoiDung));
        }
        else if (_results is not null)
        {
            foreach (var user in _results) rows.Add(() => ResultRow(user));
        }

        rows.Add(() => Action(AppStrings.MaCuaToi, () => AppShell.Main.GoToAsync("invite"), ComponentTone.Accent));
        return rows;
    }

    private View ResultRow(UserSearchResultDto user)
    {
        string status = user.RelationshipStatus switch
        {
            FriendshipStatus.Accepted => AppStrings.DaLaBanBe,
            FriendshipStatus.Pending => user.IsIncomingRequest ? AppStrings.DangGuiLoiMoiChoBan : AppStrings.DaGuiLoiMoi,
            _ => user.TitleName ?? AppStrings.HocVienVinaflash
        };
        var profile = Action(AppStrings.HoSo, () => OpenProfileAsync(user.Username), ComponentTone.Neutral);
        return Card(
            Person(user.Avatar, user.DisplayName, user.Username, status),
            user.RelationshipStatus is null
                ? Pair(profile, Action(AppStrings.KetBan2, async () =>
                {
                    if (!await RunAsync(() => Api.SendFriendRequestAsync(user.UserId), AppStrings.ChuaGuiDuoc)) return;
                    Cheer(SoundEffect.Message);
                    await SearchAsync();
                }))
                : profile);
    }

    private IReadOnlyList<Func<View>> PrivacyRows(FriendsData data)
    {
        if (data.Privacy is not { } privacy)
        {
            return [() => Note(AppStrings.ChuaTaiDuocCaiDat, AppStrings.KiemTraKetNoiRoiMo, FlashyMood.Unplugged)];
        }

        return
        [
            () => Styled(AppStrings.AiXemDuocHoSoCua, "VfHeading"),
            () => Segments(privacy.Visibility.ToString(),
                key => _ = SaveAsync(privacy with { Visibility = Enum.Parse<ProfileVisibility>(key) }),
                (nameof(ProfileVisibility.Private), AppStrings.RiengTu),
                (nameof(ProfileVisibility.FriendsOnly), AppStrings.TabSocial),
                (nameof(ProfileVisibility.Public), AppStrings.CongKhai)),
            () => Switch(AppStrings.HienChuoiNgayTrenHoSo, privacy.ShowStreakOnProfile,
                on => _ = SaveAsync(privacy with { ShowStreakOnProfile = on })),
            () => Switch(AppStrings.ChiaSeThanhTichLenBang, privacy.ShowActivityOnFeed,
                on => _ = SaveAsync(privacy with { ShowActivityOnFeed = on }))
        ];
    }

    private static View Switch(string title, bool value, Action<bool> changed)
    {
        var toggle = new VfToggleSwitch { Label = title, IsToggled = value, VerticalOptions = LayoutOptions.Center };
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
            await Dialogs.AlertAsync(AppStrings.ChuaLuuDuoc, result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
            Redraw();
            return;
        }

        await ReloadAsync();
    }

    private async Task SearchAsync()
    {
        if (_searching) return;
        _searchError = SocialPrivacyPolicy.IsLikelyEmailQuery(_query)
            ? AppStrings.KhongTimTheoEmailDeGiu
            : _query.Trim().Length < 2 ? AppStrings.NhapItNhat2KyTu : null;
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
            : result.ErrorCode == "NETWORK_ERROR" ? AppStrings.DangMatMang : result.UserMessage(AppStrings.BanThuLaiSau);
        Redraw();
    }

    private async Task RemoveAsync(FriendSummaryDto friend)
    {
        if (!await Dialogs.ConfirmAsync(AppStrings.HuyKetBan, string.Format(AppStrings.HuyKetBanVoiFormat, friend.DisplayName), AppStrings.HuyKetBan, AppStrings.GiuLai, isDanger: true))
        {
            return;
        }

        await RunAsync(() => Api.RemoveOrCancelFriendAsync(friend.UserId), AppStrings.ChuaHuyDuoc);
    }

    private static Task OpenProfileAsync(string username) =>
        AppShell.Main.GoToAsync($"public-profile?username={Uri.EscapeDataString(username)}");

    private static View Person(AvatarConfigDto? avatar, string name, string username, string detail) => Line(
        new AvatarBubble { DisplayName = name, Avatar = avatar, Size = 48 },
        Column(Styled(name, "VfBody"), Styled($"@{username}", "VfCaption"), Styled(detail, "VfCaption")));

    private static View Pair(View first, View second)
    {
        var grid = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        grid.Add(first);
        grid.Add(second, 1);
        return grid;
    }
}
