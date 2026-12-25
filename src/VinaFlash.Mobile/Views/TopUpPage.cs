using VinaFlash.Application.Common;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Payments;

namespace VinaFlash.Mobile.Views;

/// <summary>Chọn gói kim cương. Giá luôn do máy chủ quyết định.</summary>
public sealed class TopUpPage : VfDataPage<TopUpCatalogDto>
{
    // Mất mạng giữa chừng thì bấm lại phải dùng đúng khóa cũ, không thì thành hai đơn
    private readonly Dictionary<Guid, string> _keys = [];
    private bool _busy;

    public TopUpPage() : base(AppStrings.NapKimCuong, back: true)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.NapKimCuong, AppStrings.DangNhapDeNap, GuestPeek.Shop(), FlashyMood.Shop);

    protected override string CacheName => "topup";

    protected override PageShape Shape => PageShape.Payment;

    protected override Task<Result<TopUpCatalogDto>> FetchAsync() => Api.GetTopUpCatalogAsync();

    protected override IReadOnlyList<Func<View>> Rows(TopUpCatalogDto data)
    {
        if (!data.Enabled) return [() => Note(AppStrings.NapTamDong, AppStrings.NapTamDongMoTa, FlashyMood.Sleep)];
        if (data.AgeRestricted) return [() => Note(AppStrings.NhoPhuHuynh, AppStrings.NhoPhuHuynhMoTa, FlashyMood.Wave)];

        var rows = new List<Func<View>> { () => Styled(AppStrings.NapLoiGioiThieu, "VfCaption") };
        double best = data.Packages.Count > 1 ? data.Packages.Min(p => (double)p.PriceVnd / p.Gems) : 0;
        foreach (var package in data.Packages) rows.Add(() => PackageCard(package, (double)package.PriceVnd / package.Gems == best));
        rows.Add(() => Card(Styled(AppStrings.HoanTien, "VfHeading"), Styled(AppStrings.HoanTienMoTa, "VfCaption")));
        rows.Add(() => Action(AppStrings.LichSuNap, () => Shell.Current.GoToAsync("topup-history"), ComponentTone.Neutral));
        return rows;
    }

    private View PackageCard(TopUpPackageDto package, bool best)
    {
        var text = Column(Styled(string.Format(AppStrings.SoKimCuongFormat, package.Gems), "VfHeading"), Styled(package.Name, "VfCaption"));
        var card = Line(Picture(VfIcons.Gem, 48), text, best ? Styled(AppStrings.LoiNhat, "VfLabel") : null);
        return Card(card, Action(Vnd.Format(package.PriceVnd), () => BuyAsync(package), ComponentTone.Accent));
    }

    private async Task BuyAsync(TopUpPackageDto package)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (!_keys.TryGetValue(package.Id, out var key)) _keys[package.Id] = key = Guid.NewGuid().ToString("N");
            var order = await Api.CreatePaymentOrderAsync(new CreatePaymentOrderRequest(package.Id, key));
            bool unknown = order.ErrorCode == "NETWORK_ERROR" || order.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
            if (!unknown) _keys.Remove(package.Id);
            if (order.Value is { } created)
            {
                PendingTopUp.Remember(created.Id);
                await Shell.Current.GoToAsync($"payment?order={created.Id:N}");
                return;
            }

            if (order.ErrorCode == "TOO_MANY_PENDING" || order.ErrorMessage?.Contains('3') == true && order.ErrorCode == "HTTP_409")
            {
                if (await Dialogs.ConfirmAsync(AppStrings.DonConCho, AppStrings.DonConChoMoTa, AppStrings.XemDon, AppStrings.Later)) await Shell.Current.GoToAsync("topup-history");
                return;
            }

            await Dialogs.AlertAsync(AppStrings.ChuaTaoDuocDon, order.UserMessage(AppStrings.BanThuLaiSau));
        }
        finally
        {
            _busy = false;
        }
    }
}

public sealed record TopUpHistory(List<PaymentOrderDto> Orders);

/// <summary>Mọi đơn đã tạo, kèm trạng thái và lối nhờ hỗ trợ.</summary>
public sealed class TopUpHistoryPage : VfDataPage<TopUpHistory>
{
    public TopUpHistoryPage() : base(AppStrings.LichSuNap, back: true)
    {
    }

    protected override string CacheName => "topup_history";

    protected override PageShape Shape => PageShape.Payment;

    protected override async Task<Result<TopUpHistory>> FetchAsync()
    {
        var orders = await Api.GetPaymentHistoryAsync();
        return orders.Value is { } list
            ? Result<TopUpHistory>.Success(new TopUpHistory([.. list]))
            : Result<TopUpHistory>.Failure(orders.ErrorCode ?? "ERROR", orders.ErrorMessage ?? "");
    }

    protected override IReadOnlyList<Func<View>> Rows(TopUpHistory data) => data.Orders.Count == 0
        ? [() => Note(AppStrings.ChuaNapLanNao, AppStrings.ChuaNapLanNaoMoTa)]
        : data.Orders.Select(o => (Func<View>)(() => OrderCard(o))).ToList();

    private View OrderCard(PaymentOrderDto order)
    {
        var text = Column(
            Styled(string.Format(AppStrings.SoKimCuongFormat, order.Gems), "VfHeading"),
            Styled($"{Vnd.Format(order.AmountVnd)} · {order.CreatedAtUtc.ToLocalTime():HH:mm dd/MM/yyyy}", "VfCaption"),
            Styled(string.Format(AppStrings.MaDonFormat, order.Code), "VfCaption"));
        var views = new List<View> { Line(Picture(VfIcons.Gem, 36), text), Styled(PaymentPage.StatusText(order.Status), "VfLabel") };
        if (order.Status is PaymentOrderStatus.Pending or PaymentOrderStatus.Underpaid)
        {
            views.Add(Action(AppStrings.TiepTucNap, () => Shell.Current.GoToAsync($"payment?order={order.Id:N}"), ComponentTone.Accent));
        }

        views.Add(Action(AppStrings.ToiCanHoTro, () => TopUpSupport.AskAsync(Api, Service<Services.IVfOverlayService>(), order.Code), ComponentTone.Neutral));
        return Card([.. views]);
    }
}
