using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

public sealed record EventsData(List<SeasonalEventDetailDto> Events);

/// <summary>Trang sự kiện: bức tranh lễ hội, đường phần thưởng, quà hôm nay, thử thách và đổi quà.</summary>
public sealed class SeasonalEventsPage : VfDataPage<EventsData>
{
    private readonly FestivalScene _scene = new();
    private GraphicsView? _sceneView;
    private View? _flashy;
    private bool _lighting;
    private View? _cta;
    private Guid? _selected;
    private bool _busy;
    private EventsData? _data;

    public SeasonalEventsPage() : base(AppStrings.EventBadgeName, back: true)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.KhachSuKien, AppStrings.KhachSuKien2, GuestPeek.Shop(), FlashyMood.Fly);

    protected override string CacheName => "events";

    protected override PageShape Shape => PageShape.Event;

    protected override bool HidesHeader => true;

    protected override double FooterHeight => 112;

    protected override async Task<Result<EventsData>> FetchAsync()
    {
        var result = await Api.GetActiveSeasonalEventsAsync();
        return result.IsSuccess && result.Value is not null
            ? Result<EventsData>.Success(new EventsData([.. result.Value.Details ?? []]))
            : Result<EventsData>.Failure(result.ErrorCode ?? "ERROR", result.UserMessage(AppStrings.KhongTaiDuocSuKien));
    }

    private SeasonalEventDetailDto Current(EventsData data) =>
        data.Events.FirstOrDefault(e => e.Summary.EventId == _selected) ?? data.Events[0];

    private static bool Running(SeasonalEventDetailDto e) => e.Summary.EndsAtUtc > DateTime.UtcNow;

    private static FestivalTheme ThemeOf(SeasonalEventDetailDto e) =>
        e.Summary.CurrencyCode == "snowflake" ? FestivalTheme.Winter
        : e.Summary.CurrencyCode == "banh_chung" ? FestivalTheme.Tet
        : FestivalTheme.Generic;

    private static string TokenIcon(SeasonalEventDetailDto e) => ThemeOf(e) switch
    {
        FestivalTheme.Winter => "ev_snowflake.png",
        FestivalTheme.Tet => "ev_banhchung.png",
        _ => VfIcons.EventToken
    };

    private static string Left(DateTime untilUtc)
    {
        var left = untilUtc - DateTime.UtcNow;
        return left.TotalDays >= 1 ? string.Format(AppStrings.ConNgayFormat, (int)left.TotalDays)
            : left.TotalHours >= 1 ? string.Format(AppStrings.ConGioFormat, (int)left.TotalHours)
            : string.Format(AppStrings.ConPhutFormat, Math.Max(1, (int)left.TotalMinutes));
    }

    protected override IReadOnlyList<Func<View>> Rows(EventsData data)
    {
        _data = data;
        if (data.Events.Count == 0) return [];
        var current = Current(data);
        bool running = Running(current);

        var rows = new List<Func<View>> { () => Hero(current) };
        if (data.Events.Count > 1)
        {
            rows.Add(() => Segments(current.Summary.EventId.ToString(), key =>
            {
                _selected = Guid.Parse(key);
                Append(data);
            }, [.. data.Events.Select(e => (e.Summary.EventId.ToString(), e.Summary.Name))]));
        }

        rows.Add(() => Balance(current));
        if (!running)
        {
            rows.Add(() => Note(AppStrings.SuKienDaKhepLai,
                string.Format(AppStrings.DeNhanThuongVaDoiQuaFormat, (Left(current.ClaimEndsAtUtc ?? current.Summary.EndsAtUtc)))));
        }

        rows.Add(() => Section(AppStrings.DuongPhanThuong, AppStrings.MoiMocThapSangThemMot));
        rows.Add(() => Road(current));

        if (running && current.DailyGifts is { Count: > 0 } gifts)
        {
            rows.Add(() => Section(AppStrings.QuaHomNay, AppStrings.VaoHocBaiDeMoQua,
                current.DayEndsAtUtc is { } reset ? Left(reset) : null));
            rows.Add(() => DailyGifts(current, gifts));
        }

        if (current.Tasks.Count > 0)
        {
            rows.Add(() => Section(AppStrings.ThuThach, string.Format(AppStrings.HoanThanhDeNhanThemFormat, current.Summary.CurrencyName)));
            foreach (var task in current.Tasks) rows.Add(() => TaskRow(current, task));
        }

        var outfit = current.RewardTiers.LastOrDefault(t => t.RewardKind == EventRewardKind.AvatarPart && t.RewardItemCode is not null);
        if (current.ShopItems.Count > 0 || outfit is not null)
        {
            rows.Add(() => Section(AppStrings.DoiQua, string.Format(AppStrings.DungDeDoiFormat, current.Summary.CurrencyName)));
            if (outfit is not null) rows.Add(() => OutfitRow(current, outfit));
            foreach (var pair in current.ShopItems.Chunk(2)) rows.Add(() => ShopRow(current, pair));
        }

        return rows;
    }

    protected override void Decorate(EventsData data, Grid root, CollectionView list)
    {
        if (_cta is not null) root.Remove(_cta);
        _cta = null;
        if (data.Events.Count == 0 || !Running(Current(data))) return;

        _cta = new ContentView
        {
            Padding = new Thickness(20, 12, 20, 24),
            VerticalOptions = LayoutOptions.End,
            Content = Action(string.Format(AppStrings.HocDeNhanFormat, Current(data).Summary.CurrencyName),
                () => Shell.Current.GoToAsync("//learn?start=current"))
        };
        _cta.SetDynamicResource(BackgroundColorProperty, "PageBackgroundColor");
        _cta.BackgroundColor = ThemeTokenHelper.Themed("Canvas");
        root.Add(_cta, 0, 3);
    }

    // ----- Khung cảnh -----

    private View Hero(SeasonalEventDetailDto e)
    {
        _scene.Theme = ThemeOf(e);
        int total = e.RewardTiers.Count;
        string seenKey = $"festival_seen_{e.Summary.EventId:N}";
        var lights = FestivalLights.Plan(Preferences.Default.Get(seenKey, 0), e.RewardTiers.Count(t => t.IsUnlocked), total);
        if (!_lighting)
        {
            _scene.Lit = lights.To;
            _scene.LitBefore = lights.From;
            _scene.Reveal = lights.Plays ? 0 : 1;
        }

        double height = Math.Max(260, Math.Min(360, Height * 0.38));
        _sceneView = new GraphicsView { Drawable = _scene, HeightRequest = height };
        SemanticProperties.SetDescription(_sceneView, string.Format(AppStrings.BucTranhLeHoiDaThapFormat, lights.To, total));

        const double mascot = 132;
        var flashy = new FlashyView(mascot, hat: e.Summary.Theme.MascotHatKey)
        {
            VerticalOptions = LayoutOptions.End,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 100, 0) // lệch trái để không che cây thông và cửa nhà
        };
        _flashy = flashy;

        var close = new Button
        {
            ImageSource = VfIcons.CloseOnDark,
            BackgroundColor = ThemeTokenHelper.Get("Scrim"),
            CornerRadius = 24,
            WidthRequest = 48,
            HeightRequest = 48,
            Padding = 0,
            Margin = new Thickness(16, 14),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Command = new Command(() => _ = Shell.Current.GoToAsync(".."))
        };
        SemanticProperties.SetDescription(close, AppStrings.Dong);

        var countdown = Pill(Running(e) ? Left(e.Summary.EndsAtUtc) : AppStrings.DaKetThuc);
        countdown.Margin = new Thickness(16, 20);
        countdown.HorizontalOptions = LayoutOptions.End;
        countdown.VerticalOptions = LayoutOptions.Start;

        // Đủ cả 5 lớp thì cảnh chuyển động
        if (total > 0 && lights.To >= total)
        {
            int frame = 0;
            Motion.Loop(_sceneView, "festival", 5000, t =>
            {
                _scene.Phase = (float)t;
                if (frame++ % 2 == 0) _sceneView?.Invalidate(); // cảnh nền chỉ cần khoảng 30 hình mỗi giây
            });
        }

        if (lights.Plays && !_lighting)
        {
            Preferences.Default.Set(seenKey, lights.To);
            _ = LightUpAsync(lights.Completes, flashy);
        }

        return new Grid { StyleId = Bleed, HeightRequest = height, Children = { _sceneView, flashy, close, countdown } };
    }

    /// <summary>Tối nhẹ, lớp mới sáng lên từ tâm; đủ mọi mốc thì Flashy bước vào cảnh.</summary>
    private async Task LightUpAsync(bool completes, FlashyView flashy)
    {
        _lighting = true;
        if (completes && !Motion.Reduced) flashy.Opacity = 0;
        await Motion.Delay(450); // chờ trang trượt vào xong
        Service<ISoundEffectService>().Play(SoundEffect.EventLight);
        Service<IHapticFeedbackService>().Play(HapticEffect.Milestone);
        await Motion.RunAsync(this, "reveal", 1300, t =>
        {
            _scene.Reveal = (float)t;
            _sceneView?.Invalidate();
        }, Easing.CubicInOut);
        _lighting = false;
        if (!completes || _flashy is not FlashyView now) return;

        // Danh sách có thể vừa được vẽ lại bằng dữ liệu mới, nên lấy Flashy đang hiện
        now.Opacity = 1;
        await Motion.SlideXAsync(now, -260, 0, 900);
        await now.PlayAsync(FlashyMood.Cheer);
    }

    private static Border Pill(string text) => new()
    {
        BackgroundColor = ThemeTokenHelper.Get("Scrim"),
        StrokeThickness = 0,
        Padding = new Thickness(14, 6),
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 16 },
        Content = OnScene(text)
    };

    private static Label OnScene(string text)
    {
        var label = Styled(text, "VfHeading");
        label.TextColor = ThemeTokenHelper.Get("OnEventHero");
        return label;
    }

    private static View Balance(SeasonalEventDetailDto e) => Line(
        Picture(TokenIcon(e), 44),
        Column(Styled(e.Summary.Name, "VfHeading"),
            Styled(string.Format(AppStrings.DaGomDangCoFormat, e.Summary.EarnedCurrencyTotal, e.Summary.CurrentCurrencyBalance, e.Summary.CurrencyName), "VfCaption")));

    private static View Section(string label, string title, string? trailing = null)
    {
        var head = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        head.Add(Styled(label, "VfLabel"));
        if (trailing is not null) head.Add(Styled(trailing, "VfLabel"), 1);
        return new VerticalStackLayout { Spacing = 2, Margin = new Thickness(0, 14, 0, 0), Children = { head, Styled(title, "VfHeading") } };
    }

    // ----- Đường phần thưởng -----

    private View Road(SeasonalEventDetailDto e)
    {
        var road = new HorizontalStackLayout { Spacing = 0, Padding = new Thickness(0, 6) };
        int previous = 0;
        foreach (var tier in e.RewardTiers)
        {
            int span = Math.Max(1, tier.RequiredCurrency - previous);
            double progress = Math.Clamp((e.Summary.EarnedCurrencyTotal - previous) / (double)span, 0, 1);
            road.Add(new VfProgressBar { Progress = progress, Tone = ComponentTone.Success, WidthRequest = 34, VerticalOptions = LayoutOptions.Center });
            road.Add(TierNode(e, tier));
            previous = tier.RequiredCurrency;
        }

        return new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = road };
    }

    private View TierNode(SeasonalEventDetailDto e, EventRewardTierDto tier)
    {
        bool claimable = tier.IsUnlocked && !tier.IsClaimed;
        var chest = Picture(tier.IsClaimed ? VfIcons.ChestOpened : claimable ? VfIcons.Chest : VfIcons.ChestLocked, 52);
        View art = chest;
        // Mốc cuối cho thấy sẵn trang phục
        if (tier.RewardKind == EventRewardKind.AvatarPart)
        {
            art = new FlashyView(60, hat: tier.RewardItemCode ?? e.Summary.Theme.MascotHatKey);
        }

        var count = new HorizontalStackLayout
        {
            Spacing = 4,
            HorizontalOptions = LayoutOptions.Center,
            Children = { Picture(TokenIcon(e), 16), Styled(tier.RequiredCurrency.ToString(), "VfLabel") }
        };
        var node = new VerticalStackLayout { WidthRequest = 76, Spacing = 4, Children = { art, count } };
        SemanticProperties.SetDescription(node,
            $"{tier.Title}, {RewardText(tier.RewardKind, tier.RewardAmount)}, {(tier.IsClaimed ? AppStrings.DaNhan : claimable ? AppStrings.ChamDeMo : string.Format(AppStrings.CanFormat, tier.RequiredCurrency))}");

        if (claimable) Motion.WiggleLoop(art);
        return VfComponent.Touchable(node, SemanticProperties.GetDescription(node), async () =>
        {
            if (claimable) await OpenAsync(e, isGift: false, tier.Title, () => Api.ClaimEventTierAsync(e.Summary.EventId, tier.TierOrder));
            else
            {
                await Dialogs.AlertAsync(tier.Title,
                    $"{RewardText(tier.RewardKind, tier.RewardAmount)}. {(tier.IsClaimed ? AppStrings.BanDaNhan : string.Format(AppStrings.GomDuDeMoFormat, tier.RequiredCurrency, e.Summary.CurrencyName))}");
            }
        });
    }

    private static string RewardText(EventRewardKind kind, int amount) => kind switch
    {
        EventRewardKind.Coins => $"{amount} xu",
        EventRewardKind.Gems => string.Format(AppStrings.KimCuongFormat3, amount),
        EventRewardKind.ShopItem => string.Format(AppStrings.VatPhamFormat, Math.Max(1, amount)),
        EventRewardKind.AvatarPart => AppStrings.TrangPhucGioiHan,
        EventRewardKind.Title => AppStrings.DanhHieuGioiHan,
        _ => AppStrings.PhanThuong
    };

    // ----- Quà hôm nay -----

    private View DailyGifts(SeasonalEventDetailDto e, IReadOnlyList<EventDailyGiftDto> gifts)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        foreach (var gift in gifts)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var art = Picture(VfIcons.Gift, 56);
            art.HorizontalOptions = LayoutOptions.Center;
            art.Opacity = gift.IsClaimed || gift.CanClaim ? 1 : 0.55;
            var caption = Styled(gift.IsClaimed ? AppStrings.DaNhan2 : gift.CanClaim ? string.Format(AppStrings.MoFormat, gift.CurrencyReward) : string.Format(AppStrings.BaiHocFormat, gift.RequiredLessons), "VfLabel");
            caption.HorizontalOptions = LayoutOptions.Center;

            var card = Card(art,
                new VfProgressBar { Progress = Math.Clamp((double)e.LessonsToday / gift.RequiredLessons, 0, 1), Tone = ComponentTone.Accent },
                caption);
            SemanticProperties.SetDescription(card, string.Format(AppStrings.QuaBaiHocThuongFormat, gift.RequiredLessons, gift.CurrencyReward, e.Summary.CurrencyName));
            if (gift.CanClaim)
            {
                ((SurfaceCard)card).TapCommand = Safely.Command(async () => await OpenAsync(e, isGift: true, AppStrings.QuaHomNay2, () => Api.ClaimEventDailyGiftAsync(e.Summary.EventId, gift.Step)));
                Motion.WiggleLoop(art);
            }

            grid.Add(card, grid.ColumnDefinitions.Count - 1);
        }

        return grid;
    }

    // ----- Thử thách và đổi quà -----

    private View TaskRow(SeasonalEventDetailDto e, EventTaskDto task)
    {
        var views = new List<View>
        {
            Line(Picture(TokenIcon(e), 32),
                Column(Styled(task.Title, "VfBody"), Styled(task.Description, "VfCaption")),
                Styled(task.IsClaimed ? AppStrings.DaNhan2 : $"+{task.CurrencyReward}", "VfHeading")),
            new VfProgressBar { Progress = Math.Clamp((double)task.CurrentValue / task.TargetValue, 0, 1), Tone = ComponentTone.Success },
            Styled($"{task.CurrentValue} / {task.TargetValue}", "VfCaption")
        };
        if (task.IsCompleted && !task.IsClaimed)
        {
            views.Add(Action(AppStrings.NhanThuong, () => ClaimAsync(e, () => Api.ClaimEventTaskAsync(e.Summary.EventId, task.TaskId))));
        }

        return Card([.. views]);
    }

    private View ShopRow(SeasonalEventDetailDto e, EventShopItemDto[] pair)
    {
        var grid = new Grid { ColumnSpacing = 10, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        for (int i = 0; i < pair.Length; i++)
        {
            var item = pair[i];
            View art = item.RewardKind == EventRewardKind.AvatarPart && item.RewardItemCode is { } worn ? Portrait(worn, 84) : Picture(item.RewardKind switch
            {
                EventRewardKind.Coins => VfIcons.Coin,
                EventRewardKind.Gems => VfIcons.Gem,
                EventRewardKind.ShopItem => VfIcons.StreakFreeze,
                EventRewardKind.Title => VfIcons.ProfileTitle,
                _ => VfIcons.Gift
            }, 72);
            art.HorizontalOptions = LayoutOptions.Center;
            var name = Styled(item.Name, "VfBody");
            var detail = Styled(item.Description, "VfCaption");
            name.HorizontalTextAlignment = detail.HorizontalTextAlignment = TextAlignment.Center;
            bool soldOut = item.MaxPurchasesPerUser is { } limit && item.PurchasedCount >= limit;
            var price = new HorizontalStackLayout
            {
                Spacing = 4,
                HorizontalOptions = LayoutOptions.Center,
                Children = { Picture(TokenIcon(e), 18), Styled(item.CostEventCurrency.ToString(), "VfHeading") }
            };
            var views = new List<View> { art, name, detail, price };
            if (item.RewardKind == EventRewardKind.AvatarPart && item.RewardItemCode is { } part)
            {
                views.Add(Action(AppStrings.MacThu, () => TryOnAsync(item.Name, part), ComponentTone.Neutral));
            }

            views.Add(Action(soldOut ? AppStrings.DaDoi : AppStrings.Doi, () => BuyAsync(e, item), ComponentTone.Accent, item.CanPurchase));
            grid.Add(Card([.. views]), i);
        }

        return grid;
    }

    // ----- Mặc thử -----

    /// <summary>Trang phục là phần thưởng mốc cuối chứ không bán, nhưng vẫn cho thử để có động lực.</summary>
    private View OutfitRow(SeasonalEventDetailDto e, EventRewardTierDto tier) => Card(
        Line(Portrait(tier.RewardItemCode!, 72),
            Column(Styled(AppStrings.TrangPhucCuaMuaNay, "VfBody"),
                Styled(tier.IsClaimed
                    ? AppStrings.BanDaSoHuuMacTrong
                    : string.Format(AppStrings.PhanThuongKhiGomDuFormat, tier.RequiredCurrency, e.Summary.CurrencyName), "VfCaption"))),
        Action(AppStrings.MacThu, () => TryOnAsync(tier.Title, tier.RewardItemCode!), ComponentTone.Neutral));

    /// <summary>Chính nhân vật của tôi đang mặc món đó.</summary>
    private static AvatarView Portrait(string partCode, double size) =>
        new(AvatarOutfit.Wear(Service<MyAvatar>().Current ?? AvatarDefaults.For(partCode), partCode), size);

    private async Task TryOnAsync(string name, string partCode)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var wardrobe = await Api.GetAvatarWardrobeAsync();
            if (!wardrobe.IsSuccess || wardrobe.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaMacThuDuoc, Explain(wardrobe.ErrorCode, wardrobe.ErrorMessage));
                return;
            }

            await ShowTryOnAsync(name, AvatarOutfit.Wear(wardrobe.Value.Equipped, partCode));
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ShowTryOnAsync(string name, AvatarConfigDto dressed)
    {
        var view = new GraphicsView
        {
            Drawable = new Components.Avatar.AvatarCanvasDrawable { Config = dressed },
            HeightRequest = 240,
            WidthRequest = 240,
            HorizontalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(view, string.Format(AppStrings.NhanVatCuaBanMacThuFormat, name));

        var overlays = Service<IVfOverlayService>();
        await overlays.SheetAsync(name, AppStrings.XemThuTrenNhanVatCua, new VerticalStackLayout
        {
            Spacing = 12,
            Children = { view, Action(AppStrings.Dong2, overlays.CloseSheetAsync) }
        });
    }

    // ----- Thao tác -----

    /// <summary>Mở rương mốc hoặc hộp quà hôm nay. Trang phục thì khoe luôn trên nhân vật.</summary>
    private async Task OpenAsync(SeasonalEventDetailDto e, bool isGift, string title, Func<Task<Result<ClaimEventRewardResponseDto>>> claim)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var reward = await Service<IChestLauncher>().OpenEventAsync(isGift, title, e.Summary.CurrencyName, TokenIcon(e), claim);
            if (reward is null) return;
            if (reward is { IsAlreadyClaimed: false, ItemCodeAwarded: { } code }) await Service<ICeremonyLauncher>().ShowOutfitAsync(code, reward.Title);
            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task ClaimAsync(SeasonalEventDetailDto e, Func<Task<Result<ClaimEventRewardResponseDto>>> claim)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var result = await claim();
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaNhanDuoc, Explain(result.ErrorCode, result.ErrorMessage));
                return;
            }

            var reward = result.Value;
            await Service<ILocalWalletRepository>().SaveSnapshotAsync(reward.Wallet);
            if (!reward.IsAlreadyClaimed)
            {
                string gained = reward.EventCurrencyAwarded > 0 ? $"+{reward.EventCurrencyAwarded} {e.Summary.CurrencyName}"
                    : reward.GemsAwarded > 0 ? string.Format(AppStrings.KimCuongFormat4, reward.GemsAwarded)
                    : reward.CoinsAwarded > 0 ? $"+{reward.CoinsAwarded} xu"
                    : AppStrings.DaThemVaoTuiDoCua;
                await Service<IRewardQueue>().EnqueueAsync(new RewardEvent
                {
                    Type = RewardEventType.EventReward,
                    Title = reward.Title,
                    Subtitle = gained,
                    Amount = Math.Max(reward.EventCurrencyAwarded, Math.Max(reward.CoinsAwarded, reward.GemsAwarded)),
                    IconKey = TokenIcon(e),
                    Priority = RewardEvent.GetDefaultPriority(RewardEventType.EventReward)
                });
            }

            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task BuyAsync(SeasonalEventDetailDto e, EventShopItemDto item)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (!await Dialogs.ConfirmAsync(AppStrings.DoiQua2, string.Format(AppStrings.DungDeDoiFormat2, item.CostEventCurrency, e.Summary.CurrencyName, item.Name), AppStrings.Doi2, AppStrings.Later))
            {
                return;
            }

            // Giữ khóa tới khi có kết quả dứt khoát, để gửi lại sau khi mất mạng không bị trừ hai lần
            var user = await Service<ITokenStorageService>().GetCachedUserAsync();
            string keyName = $"event_key_{user?.Id:N}_{item.ShopItemId:N}";
            string key = Preferences.Default.Get(keyName, string.Empty);
            if (key.Length == 0)
            {
                key = Guid.NewGuid().ToString("N");
                Preferences.Default.Set(keyName, key);
            }

            var result = await Api.PurchaseEventShopItemAsync(e.Summary.EventId, new PurchaseEventShopItemRequest(item.ShopItemId, key));
            bool unknown = result.ErrorCode == "NETWORK_ERROR" || result.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
            if (result.IsSuccess || !unknown) Preferences.Default.Remove(keyName);
            if (!result.IsSuccess || result.Value is null)
            {
                await Dialogs.AlertAsync(AppStrings.ChuaDoiDuoc, unknown
                    ? AppStrings.MangChapChonBamDoiLai
                    : result.UserMessage(AppStrings.BanThuLaiSau));
                return;
            }

            await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
            bool shown = item is { RewardKind: EventRewardKind.AvatarPart, RewardItemCode: { } part } && await Service<ICeremonyLauncher>().ShowOutfitAsync(part, item.Name);
            if (!shown)
            {
                Toast(item.RewardKind is EventRewardKind.AvatarPart or EventRewardKind.Title
                    ? string.Format(AppStrings.DaCoTrongTuyChinhNhanFormat, item.Name)
                    : string.Format(AppStrings.BanDaNhanFormat, item.Name));
            }

            await ReloadAsync();
        }
        finally
        {
            _busy = false;
        }
    }

    private static string Explain(string? code, string? message) =>
        UserMessageMapper.For(code, message, AppStrings.BanThuLaiSau);
}
