using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Payments;

/// <summary>Tạo đơn rồi mở trang chuyển khoản. Kim cương và gói học đi chung một đường.</summary>
public static class OrderFlow
{
    /// <param name="api">Kết nối máy chủ.</param>
    /// <param name="dialogs">Nơi báo lỗi.</param>
    /// <param name="productId">Gói kim cương hoặc gói học.</param>
    /// <param name="keys">Mất mạng giữa chừng thì bấm lại phải dùng đúng khóa cũ, không thì thành hai đơn.</param>
    public static async Task CreateAsync(IApiClient api, IVfDialogService dialogs, Guid productId, Dictionary<Guid, string> keys)
    {
        // Bấm Mua liên tiếp: cú chạm sau rơi vào trang đang trượt đi, lúc đơn đầu đã mở
        if (AppShell.Main.CurrentPage is Views.PaymentPage) return;
        if (!keys.TryGetValue(productId, out var key)) keys[productId] = key = Guid.NewGuid().ToString("N");
        var order = await api.CreatePaymentOrderAsync(new CreatePaymentOrderRequest(productId, key));
        bool unknown = order.ErrorCode == "NETWORK_ERROR" || order.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
        if (!unknown) keys.Remove(productId);
        if (order.Value is { } created)
        {
            PendingTopUp.Remember(created.Id);
            await AppShell.Main.GoToAsync($"payment?order={created.Id:N}");
            return;
        }

        if (order.ErrorCode == "TOO_MANY_PENDING" || order.ErrorMessage?.Contains('3') == true && order.ErrorCode == "HTTP_409")
        {
            if (await dialogs.ConfirmAsync(AppStrings.DonConCho, AppStrings.DonConChoMoTa, AppStrings.XemDon, AppStrings.Later)) await AppShell.Main.GoToAsync("topup-history");
            return;
        }

        await dialogs.AlertAsync(AppStrings.ChuaTaoDuocDon, order.UserMessage(AppStrings.BanThuLaiSau));
    }
}
