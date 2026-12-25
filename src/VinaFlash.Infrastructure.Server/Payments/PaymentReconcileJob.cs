using Microsoft.Extensions.Options;
using VinaFlash.Infrastructure.Server.Jobs;

namespace VinaFlash.Infrastructure.Server.Payments;

/// <summary>Tìm khoản tiền mà webhook lỡ (máy chủ đang ngủ), đóng đơn quá hạn và gửi lại biên nhận chưa gửi được.</summary>
public sealed class PaymentReconcileJob : IScheduledJob
{
    public const string JobName = "payment-reconcile";
    private static readonly TimeSpan Window = TimeSpan.FromDays(3);

    private readonly IPaymentService _payments;
    private readonly ISepayClient _sepay;
    private readonly PaymentOptions _options;

    public PaymentReconcileJob(IPaymentService payments, ISepayClient sepay, IOptions<PaymentOptions> options)
    {
        _payments = payments;
        _sepay = sepay;
        _options = options.Value;
    }

    public string Name => JobName;

    public async Task<JobResult> RunAsync(CancellationToken ct)
    {
        if (_options.Problems().Count > 0) return new JobResult(0, 0, "Chưa cấu hình nạp tiền, bỏ qua.");
        int expired = await _payments.ExpireOverdueAsync(ct);
        int receipts = await _payments.SendMissingReceiptsAsync(ct);
        if (!_sepay.IsConfigured) return new JobResult(0, 0, $"Chưa có Sepay__ApiToken nên không đối soát. Đóng {expired} đơn quá hạn, gửi {receipts} biên nhận.");
        var result = await _payments.ReconcileAsync(Window, ct);
        return new JobResult(result.New, 0, $"Xem {result.Seen} khoản, tìm thêm {result.New}, cộng {result.Credited}. Đóng {expired} đơn quá hạn, gửi {receipts} biên nhận.");
    }
}
