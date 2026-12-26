using VinaFlash.Application.Common;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Payments;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Chuyển tiền cho một đơn. Người dùng không tự xác nhận được: màn này chỉ hỏi máy chủ xem tiền đã tới chưa,
/// 3 giây một lần rồi thưa dần, và nghỉ hẳn khi app xuống nền.
/// </summary>
public sealed class PaymentPage : VfDataPage<PaymentOrderDto>, IQueryAttributable
{
    private Guid _id;
    private PaymentOrderDto? _order;
    private Label? _clock;
    private CancellationTokenSource? _watch;
    private DateTime _until;
    private bool _celebrated;

    public PaymentPage() : base(AppStrings.ThanhToan, back: true)
    {
    }

    /// <summary>Đơn đang hiện trên màn hình.</summary>
    public static Guid? Showing { get; private set; }

    protected override string CacheName => $"payment_{_id:N}";

    protected override PageShape Shape => PageShape.Payment;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("order", out var value) && Guid.TryParse(value?.ToString(), out var id)) _id = id;
    }

    protected override void OnAppearing()
    {
        Showing = _id;
        base.OnAppearing();
        if (Window is { } window)
        {
            window.Stopped += OnStopped;
            window.Resumed += OnResumed;
        }

        StartWatching(askBank: false);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Showing = null;
        if (Window is { } window)
        {
            window.Stopped -= OnStopped;
            window.Resumed -= OnResumed;
        }

        _watch?.Cancel();
    }

    private void OnStopped(object? sender, EventArgs e) => _watch?.Cancel();

    // Vừa từ app ngân hàng quay lại thì hỏi ngay
    private void OnResumed(object? sender, EventArgs e) => StartWatching(askBank: true);

    protected override async Task<Result<PaymentOrderDto>> FetchAsync()
    {
        var result = await Api.GetPaymentOrderAsync(_id);
        if (result.Value is { } order) Take(order);
        return result;
    }

    private void Take(PaymentOrderDto order)
    {
        _order = order;
        _until = DateTime.UtcNow.AddSeconds(order.SecondsLeft);
    }

    private static bool IsOpen(PaymentOrderStatus status) => status is PaymentOrderStatus.Pending or PaymentOrderStatus.Underpaid or PaymentOrderStatus.Expired;

    private void StartWatching(bool askBank)
    {
        _watch?.Cancel();
        _watch = new CancellationTokenSource();
        var ct = _watch.Token;
        Safely.Run(() => WatchAsync(askBank, ct));
        Safely.Run(() => TickAsync(ct));
    }

    private async Task WatchAsync(bool askBank, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        if (askBank) await AskAsync(check: true);
        while (!ct.IsCancellationRequested && (_order is null || IsOpen(_order.Status)))
        {
            double waited = (DateTime.UtcNow - started).TotalSeconds;
            if (waited > 20 * 60) return;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(waited < 60 ? 3 : waited < 180 ? 6 : 15), ct);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (_order is not null) await AskAsync(check: false);
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            ShowClock();
            try
            {
                await Task.Delay(1000, ct);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }
    }

    private void ShowClock()
    {
        if (_clock is null) return;
        var left = _until - DateTime.UtcNow;
        _clock.Text = left > TimeSpan.Zero ? string.Format(AppStrings.ConLaiFormat, left.ToString(@"mm\:ss")) : AppStrings.HetGioVanNhan;
    }

    private async Task<bool> AskAsync(bool check)
    {
        var result = check ? await Api.CheckPaymentOrderAsync(_id) : await Api.GetPaymentOrderAsync(_id);
        if (result.Value is not { } order) return false;
        bool changed = _order is null || _order.Status != order.Status || _order.ReceivedVnd != order.ReceivedVnd;
        Take(order);
        if (changed) Append(order);
        return true;
    }

    protected override IReadOnlyList<Func<View>> Rows(PaymentOrderDto order)
    {
        _clock = null;
        if (!IsOpen(order.Status)) PendingTopUp.Clear(order.Id);
        return order.Status switch
        {
            PaymentOrderStatus.Paid => Paid(order),
            PaymentOrderStatus.Pending or PaymentOrderStatus.Underpaid when order.Transfer is { } transfer => Waiting(order, transfer),
            _ => Closed(order)
        };
    }

    private IReadOnlyList<Func<View>> Waiting(PaymentOrderDto order, PaymentTransferDto transfer)
    {
        bool phone = DeviceInfo.Current.Platform == Microsoft.Maui.Devices.DevicePlatform.Android;
        var rows = new List<Func<View>>();
        if (order.Status == PaymentOrderStatus.Underpaid)
        {
            rows.Add(() => Note(AppStrings.ConThieuTien, string.Format(AppStrings.ConThieuTienMoTaFormat, Vnd.Format(order.ReceivedVnd), Vnd.Format(transfer.AmountVnd))));
        }

        rows.Add(() => Line(Goods(order, 36), Column(
            Styled(NameOf(order), "VfHeading"), Clock(order)), Styled(Vnd.Format(transfer.AmountVnd), "VfTitle")));
        rows.Add(() => QrImage.Card(transfer.QrPayload, AppStrings.MaQrChuyenTien, phone ? 208 : 340));
        if (phone) rows.Add(() => Action(AppStrings.MoAppNganHang, () => PickBankAsync(order, transfer), ComponentTone.Accent));
        else rows.Add(() => Styled(AppStrings.QuetBangDienThoai, "VfCaption"));
        rows.Add(() => Pair(
            Action(AppStrings.LuuMaQr, () => SaveAsync(order, transfer), ComponentTone.Neutral),
            Action(AppStrings.ChiaSe, () => QrFiles.ShareAsync(transfer.QrPayload, order.Code), ComponentTone.Neutral)));
        rows.Add(() => Card(
            Copyable(AppStrings.NganHang, transfer.BankName),
            Copyable(AppStrings.NguoiNhan, transfer.AccountName),
            Copyable(AppStrings.SoTaiKhoan, transfer.AccountNumber),
            Copyable(AppStrings.SoTien, Vnd.Format(transfer.AmountVnd), transfer.AmountVnd.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Copyable(AppStrings.NoiDung, transfer.Content),
            Styled(AppStrings.GiuDungNoiDung, "VfCaption")));
        rows.Add(() => Action(AppStrings.ToiDaChuyen, CheckNowAsync, ComponentTone.Neutral));
        rows.Add(() => Action(AppStrings.ToiCanHoTro, () => TopUpSupport.AskAsync(Api, Service<IVfOverlayService>(), order.Code), ComponentTone.Neutral));
        if (order.Status == PaymentOrderStatus.Pending) rows.Add(() => Action(AppStrings.HuyDon, CancelAsync, ComponentTone.Neutral));
        return rows;
    }

    private Label Clock(PaymentOrderDto order)
    {
        var label = Styled("", "VfCaption");
        if (order.Status == PaymentOrderStatus.Pending)
        {
            _clock = label;
            ShowClock();
        }
        else
        {
            label.Text = order.PackageName;
        }

        return label;
    }

    private static View Pair(View left, View right)
    {
        var grid = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        grid.Add(left);
        grid.Add(right, 1);
        return grid;
    }

    private static View Copyable(string name, string shown, string? copied = null)
    {
        var button = new OutlinedButton
        {
            Text = AppStrings.Chep,
            IsCompact = true,
            VerticalOptions = LayoutOptions.Center,
            Command = Safely.Command(async () =>
            {
                await Clipboard.Default.SetTextAsync(copied ?? shown);
                Toast(string.Format(AppStrings.DaChepFormat, name));
            })
        };
        SemanticProperties.SetDescription(button, $"{AppStrings.Chep} {name}");
        var row = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        row.Add(Column(Styled(name, "VfCaption"), Styled(shown, "VfHeading")));
        row.Add(button, 1);
        return row;
    }

    private async Task SaveAsync(PaymentOrderDto order, PaymentTransferDto transfer)
    {
        if (await QrFiles.SaveAsync(transfer.QrPayload, order.Code)) Toast(AppStrings.DaLuuMaQr);
        else await QrFiles.ShareAsync(transfer.QrPayload, order.Code);
    }

    private async Task CheckNowAsync()
    {
        bool answered = await AskAsync(check: true);
        if (!answered) Toast(AppStrings.KiemTraKetNoiRoiThu, ToastTone.Error);
        else if (_order is { } order && IsOpen(order.Status)) Toast(AppStrings.TienChuaToi, ToastTone.Info);
    }

    private async Task CancelAsync()
    {
        if (!await Dialogs.ConfirmAsync(AppStrings.HuyDonHoi, AppStrings.HuyDonMoTa, AppStrings.HuyDon, AppStrings.Later)) return;
        var result = await Api.CancelPaymentOrderAsync(_id);
        if (result.Value is { } order)
        {
            Take(order);
            Append(order);
        }
        else
        {
            await Dialogs.AlertAsync(AppStrings.ChuaHuyDuoc, result.UserMessage(AppStrings.BanThuLaiSau));
        }
    }

    // ----- Chọn app ngân hàng -----

    private async Task PickBankAsync(PaymentOrderDto order, PaymentTransferDto transfer)
    {
        var apps = await BankAppStore.GetAsync();
        var overlays = Service<IVfOverlayService>();
        BankApp? chosen = null;
        var list = new VerticalStackLayout { Spacing = DesignTokens.Space4 };
        var search = new Entry { Placeholder = AppStrings.TimNganHang, ReturnType = ReturnType.Search };
        void Fill()
        {
            list.Clear();
            var recent = BankAppStore.Recent;
            foreach (var app in BankApps.Search(apps, search.Text, recent)) list.Add(BankRow(app, recent.Contains(app.Id)));
            if (list.Count == 0) list.Add(Styled(AppStrings.KhongThayNganHang, "VfCaption"));
        }

        View BankRow(BankApp app, bool used)
        {
            View logo = app.Logo is { } url
                ? new Image { Source = new UriImageSource { Uri = new Uri(url), CacheValidity = TimeSpan.FromDays(30) }, WidthRequest = 40, HeightRequest = 40, Aspect = Aspect.AspectFit }
                : Picture(VfIcons.Gem, 40);
            string note = app.Autofill ? AppStrings.TuDienSan : AppStrings.CanQuetTuAnh;
            var row = Line(logo, Column(Styled(app.Name, "VfHeading"), Styled(used ? $"{AppStrings.VuaDung} · {note}" : note, "VfCaption")));
            row.MinimumHeightRequest = 56;
            return VfComponent.Touchable(row, $"{app.Name}. {note}", async () =>
            {
                chosen = app;
                await overlays.CloseSheetAsync();
            });
        }

        search.TextChanged += (_, _) => Fill();
        Fill();
        await overlays.SheetAsync(AppStrings.ChonNganHang, AppStrings.ChonNganHangMoTa, new VerticalStackLayout
        {
            Spacing = DesignTokens.Space12,
            Children = { search, new ScrollView { Content = list, HeightRequest = 380 } }
        });
        if (chosen is not null) await OpenBankAsync(chosen, order, transfer);
    }

    private async Task OpenBankAsync(BankApp app, PaymentOrderDto order, PaymentTransferDto transfer)
    {
        if (!app.Autofill)
        {
            // Ngân hàng này không nhận thông tin điền sẵn: chuẩn bị sẵn ảnh QR và nội dung cho người dùng
            bool saved = await QrFiles.SaveAsync(transfer.QrPayload, order.Code);
            await Clipboard.Default.SetTextAsync(transfer.Content);
            string guide = string.Format(saved ? AppStrings.QuetTuAnhMoTaFormat : AppStrings.TuNhapMoTaFormat, app.Name);
            if (!await Dialogs.ConfirmAsync(AppStrings.QuetTuAnh, guide, AppStrings.MoApp, AppStrings.Later)) return;
        }

        BankAppStore.Used(app.Id);
        if (!await Launcher.Default.TryOpenAsync(BankApps.PayLink(app.Id, transfer))) await Dialogs.AlertAsync(AppStrings.ChuaMoDuocApp, AppStrings.ChuaMoDuocAppMoTa);
    }

    // ----- Kết quả -----

    /// <summary>Tên thứ đang mua: số kim cương, hoặc gói kèm thời hạn.</summary>
    public static string NameOf(PaymentOrderDto order) =>
        order.Kind == ProductKind.Plan ? order.PackageName : string.Format(AppStrings.SoKimCuongFormat, order.Gems);

    public static View Goods(PaymentOrderDto order, double size)
    {
        if (order.Kind != ProductKind.Plan) return Picture(VfIcons.Gem, size);
        return new GraphicsView { Drawable = new JarArt { IsUnlimited = true }, WidthRequest = size, HeightRequest = size, VerticalOptions = LayoutOptions.Center };
    }

    private IReadOnlyList<Func<View>> Paid(PaymentOrderDto order) => order.Kind == ProductKind.Plan ? PlanPaid(order) :
    [
        () => Success(order),
        () => Card(
            Styled(AppStrings.BienNhan, "VfHeading"),
            Fact(AppStrings.MaDon, order.Code),
            Fact(AppStrings.SoTien, Vnd.Format(order.AmountVnd)),
            Fact(AppStrings.ThoiGian, $"{(order.PaidAtUtc ?? order.CreatedAtUtc).ToLocalTime():HH:mm dd/MM/yyyy}")),
        () => Action(AppStrings.DenCuaHang, () => Shell.Current.GoToAsync("//learn/shop"), ComponentTone.Success),
        () => Action(AppStrings.ToiCanHoTro, () => TopUpSupport.AskAsync(Api, Service<IVfOverlayService>(), order.Code), ComponentTone.Neutral)
    ];

    private IReadOnlyList<Func<View>> PlanPaid(PaymentOrderDto order) =>
    [
        () => PlanSuccess(order),
        () => Card(
            Styled(AppStrings.BienNhan, "VfHeading"),
            Fact(AppStrings.MaDon, order.Code),
            Fact(AppStrings.SoTien, Vnd.Format(order.AmountVnd)),
            Fact(AppStrings.ThoiGian, $"{(order.PaidAtUtc ?? order.CreatedAtUtc).ToLocalTime():HH:mm dd/MM/yyyy}"),
            Styled(AppStrings.KhongTuDongTruTien, "VfCaption")),
        () => Action(AppStrings.HocNgay, () => Shell.Current.GoToAsync("//learn"), ComponentTone.Success),
        () => Action(AppStrings.ToiCanHoTro, () => TopUpSupport.AskAsync(Api, Service<IVfOverlayService>(), order.Code), ComponentTone.Neutral)
    ];

    private View PlanSuccess(PaymentOrderDto order)
    {
        var jar = Goods(order, 132);
        jar.HorizontalOptions = LayoutOptions.Center;
        var title = Styled(string.Format(AppStrings.GoiDaMoFormat, order.PackageName), "VfTitle");
        title.HorizontalTextAlignment = TextAlignment.Center;
        var view = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { jar, title } };
        if (_celebrated) return view;
        _celebrated = true;
        view.Loaded += (_, _) => Safely.Run(async () =>
        {
            Cheer(SoundEffect.EnergyFill);
            await Motion.PopIn(jar, 0.4);
            // Quyền có ngay: bình đổi sang không giới hạn mà không cần mở lại app
            await Service<Services.Plans.PlanStore>().RefreshAsync();
            await Service<VinaFlash.Application.Energy.IEnergyClient>().RefreshAsync();
        });
        return view;
    }

    /// <summary>Kim cương bay từ rương vào ô số dư, số chạy lên tới số mới.</summary>
    private View Success(PaymentOrderDto order)
    {
        var count = Styled($"+{order.Gems}", "VfTitle");
        var target = new HorizontalStackLayout { Spacing = DesignTokens.Space8, HorizontalOptions = LayoutOptions.Center, Children = { Picture(VfIcons.Gem, 36), count } };
        var gems = Enumerable.Range(0, 6).Select(_ => Picture(VfIcons.Gem, 28)).ToList();
        var stage = new Grid { HeightRequest = 150 };
        stage.Add(new FlashyView(130, FlashyMood.Celebrate) { HorizontalOptions = LayoutOptions.Center });
        foreach (var gem in gems)
        {
            gem.HorizontalOptions = LayoutOptions.Center;
            gem.Opacity = 0;
            stage.Add(gem);
        }

        var title = Styled(AppStrings.KimCuongDaVaoVi, "VfTitle");
        title.HorizontalTextAlignment = TextAlignment.Center;
        var view = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { target, stage, title } };
        SemanticProperties.SetDescription(target, string.Format(AppStrings.SoKimCuongFormat, order.Gems));
        if (_celebrated) return view;
        _celebrated = true;
        view.Loaded += (_, _) => Safely.Run(CelebrateAsync);
        return view;

        async Task CelebrateAsync()
        {
            Cheer(SoundEffect.Purchase);
            var flights = gems.Select(async (gem, i) =>
            {
                await Motion.Delay(i * 70);
                gem.Opacity = 1;
                await Motion.FlyTo(gem, 0, -100, bend: i % 2 == 0 ? 60 : -60, endScale: 0.6, milliseconds: 420);
                gem.Opacity = 0;
            });
            await Task.WhenAll(flights.Append(Motion.CountUp(count, 0, order.Gems, n => $"+{n}")));
            await Motion.Pulse(target);
        }
    }

    private static View Fact(string name, string value) => Line(Styled(name, "VfCaption"), new ContentView(), Styled(value, "VfHeading"));

    private IReadOnlyList<Func<View>> Closed(PaymentOrderDto order)
    {
        (string title, string text) = order.Status switch
        {
            PaymentOrderStatus.Expired => (AppStrings.DonHetGio, AppStrings.DonHetGioMoTa),
            PaymentOrderStatus.Cancelled => (AppStrings.DonDaHuy, AppStrings.DonDaHuyMoTa),
            PaymentOrderStatus.Refunded => (AppStrings.DonDaHoan, AppStrings.DonDaHoanMoTa),
            _ => (AppStrings.DonDangXem, AppStrings.DonDangXemMoTa)
        };
        var rows = new List<Func<View>> { () => Note(title, text) };
        if (order.Status is PaymentOrderStatus.Expired or PaymentOrderStatus.Cancelled)
        {
            rows.Add(() => Action(AppStrings.TaoDonMoi, () => Shell.Current.GoToAsync(".."), ComponentTone.Accent));
            rows.Add(() => Action(AppStrings.ToiDaChuyen, CheckNowAsync, ComponentTone.Neutral));
        }

        rows.Add(() => Action(AppStrings.ToiCanHoTro, () => TopUpSupport.AskAsync(Api, Service<IVfOverlayService>(), order.Code), ComponentTone.Neutral));
        return rows;
    }

    public static string StatusText(PaymentOrderStatus status) => status switch
    {
        PaymentOrderStatus.Pending => AppStrings.TtChoTien,
        PaymentOrderStatus.Paid => AppStrings.TtDaNap,
        PaymentOrderStatus.Expired => AppStrings.DonHetGio,
        PaymentOrderStatus.Cancelled => AppStrings.DonDaHuy,
        PaymentOrderStatus.Underpaid => AppStrings.ConThieuTien,
        PaymentOrderStatus.Refunded => AppStrings.DonDaHoan,
        _ => AppStrings.DonDangXem
    };
}
