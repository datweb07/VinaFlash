namespace VinaFlash.Application.Notifications;

public static class NotificationExtensions
{
    /// <summary>
    /// Thông báo là việc phụ: hỏng thì không được làm hỏng việc chính (gửi quà, kết bạn...).
    /// Chỉ gọi SAU khi việc chính đã lưu xong.
    /// </summary>
    public static async Task TryDispatchAsync(this INotificationService notifications, NotificationDispatchRequest request, CancellationToken ct = default)
    {
        try
        {
            await notifications.DispatchAsync(request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning("Không ghi được thông báo {0}: {1}", request.Category, ex.GetBaseException().Message);
        }
    }
}
