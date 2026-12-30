using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Infrastructure.Server.Payments;

public enum TransferResult { Recorded, AlreadySeen }

public sealed record ReconcileResult(int Seen, int New, int Credited);

public interface IPaymentService
{
    Task<TopUpCatalogDto> GetCatalogAsync(Guid userId, bool isAdmin, CancellationToken ct);
    Task<Result<PaymentOrderDto>> CreateOrderAsync(Guid userId, bool isAdmin, CreatePaymentOrderRequest request, string returnBase, CancellationToken ct);
    Task<Result<PaymentOrderDto>> GetOrderAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct);
    Task<IReadOnlyList<PaymentOrderDto>> GetHistoryAsync(Guid userId, string returnBase, CancellationToken ct);
    Task<Result<PaymentOrderDto>> CancelAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct);

    /// <summary>"Tôi đã chuyển": chỉ hỏi lại SePay, không bao giờ tự coi là đã trả.</summary>
    Task<Result<PaymentOrderDto>> CheckAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct);

    /// <summary>Đường duy nhất ghi nhận tiền vào, webhook và đối soát dùng chung.</summary>
    Task<TransferResult> RecordTransferAsync(IncomingTransfer transfer, CancellationToken ct);
    Task<ReconcileResult> ReconcileAsync(TimeSpan window, CancellationToken ct);
    Task<int> ExpireOverdueAsync(CancellationToken ct);
    Task<int> SendMissingReceiptsAsync(CancellationToken ct);

    Task<Result<bool>> AttachEventAsync(Guid eventId, string orderCode, string reason, CancellationToken ct);
    Task<Result<bool>> ApproveAsync(Guid orderId, string reason, CancellationToken ct);
    Task<Result<int>> RefundAsync(Guid orderId, bool revokeGems, string reason, CancellationToken ct);
}

public sealed class PaymentService : IPaymentService
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(15);
    private const int MaxTries = 4;

    private readonly AppDbContext _db;
    private readonly IEconomyService _economy;
    private readonly IAgeGuard _age;
    private readonly ISepayClient _sepay;
    private readonly IEmailSender _email;
    private readonly IDateTimeProvider _clock;
    private readonly PaymentOptions _options;
    private readonly IPlanService _plans;
    private readonly IFeatureService _features;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(AppDbContext db, IEconomyService economy, IAgeGuard age, ISepayClient sepay, IEmailSender email,
        IDateTimeProvider clock, IOptions<PaymentOptions> options, ILogger<PaymentService> logger, IPlanService plans, IFeatureService features)
    {
        _db = db;
        _economy = economy;
        _age = age;
        _sepay = sepay;
        _email = email;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
        _plans = plans;
        _features = features;
    }

    public async Task<TopUpCatalogDto> GetCatalogAsync(Guid userId, bool isAdmin, CancellationToken ct)
    {
        string? support = string.IsNullOrWhiteSpace(_options.SupportContact) ? null : _options.SupportContact.Trim();
        if (!_options.CanSell || !await _features.IsOnAsync(FeatureCodes.TopUp, userId, ct)) return new TopUpCatalogDto(false, false, support, []);
        if (await _age.IsRestrictedAsync(userId, ct)) return new TopUpCatalogDto(true, true, support, []);

        var packages = await _db.TopUpPackages.AsNoTracking()
            .Where(p => p.Kind == ProductKind.Gems && p.IsActive && (isAdmin || !p.AdminOnly))
            .OrderBy(p => p.SortOrder).ThenBy(p => p.PriceVnd)
            .Select(p => new TopUpPackageDto(p.Id, p.Name, p.PriceVnd, p.Gems))
            .ToListAsync(ct);
        return new TopUpCatalogDto(true, false, support, packages);
    }

    public async Task<Result<PaymentOrderDto>> CreateOrderAsync(Guid userId, bool isAdmin, CreatePaymentOrderRequest request, string returnBase, CancellationToken ct)
    {
        if (!_options.CanSell) return Fail("PAYMENT_DISABLED", "Thanh toán đang tạm đóng. Bạn quay lại sau nhé.");
        if (await _age.IsRestrictedAsync(userId, ct)) return Fail(AgeGuard.ErrorCode, "Bạn chưa đủ 16 tuổi nên chưa mua được. Hãy nhờ bố mẹ hoặc người giám hộ giúp nhé.");

        string key = request.IdempotencyKey.Trim();
        var package = await _db.TopUpPackages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PackageId && p.IsActive && (isAdmin || !p.AdminOnly), ct);
        if (package is { Kind: ProductKind.Plan } && !(await _plans.IsSellableAsync(package.Tier, ct) && await _plans.IsForAsync(userId, package.Tier, ct))) package = null;

        string selling = package is { Kind: ProductKind.Plan } ? FeatureCodes.Plans : FeatureCodes.TopUp;
        bool paused = !await _features.IsOnAsync(selling, userId, ct);

        for (int attempt = 1; ; attempt++)
        {
            _db.ChangeTracker.Clear();
            var existing = await _db.PaymentOrders.AsNoTracking().FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == key, ct);
            if (existing is not null) return Ok(existing, returnBase);
            // Đơn đã tạo ở trên vẫn mở lại được; chỉ đơn mới bị dừng
            if (paused) return Fail(FeatureService.ErrorCode, FeatureService.OffMessage(selling));
            if (package is null) return Fail("PACKAGE_NOT_FOUND", "Gói này không còn bán. Bạn chọn gói khác nhé.");

            try
            {
                return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    _db.ChangeTracker.Clear();
                    await using var tx = await _db.Database.BeginTransactionAsync(ct);
                    // Khóa dòng tài khoản để hai yêu cầu cùng lúc không cùng lọt qua giới hạn số đơn chờ
                    await LockAsync("\"AspNetUsers\"", userId, ct);
                    var now = _clock.UtcNow;
                    int waiting = await _db.PaymentOrders.CountAsync(o => o.UserId == userId && o.Status == PaymentOrderStatus.Pending && o.ExpiresAtUtc > now, ct);
                    if (waiting >= PaymentRules.MaxPendingOrders)
                    {
                        return Fail("TOO_MANY_PENDING", "Bạn đang có 3 đơn chờ chuyển tiền. Hoàn tất hoặc hủy bớt một đơn rồi tạo đơn mới nhé.");
                    }

                    var order = new PaymentOrder
                    {
                        Code = PaymentRules.NewCode(),
                        UserId = userId,
                        PackageId = package.Id,
                        PackageName = package.Name,
                        AmountVnd = package.PriceVnd,
                        Gems = package.Gems,
                        Kind = package.Kind,
                        Tier = package.Tier,
                        DurationDays = package.DurationDays,
                        Status = PaymentOrderStatus.Pending,
                        ExpiresAtUtc = now + PaymentRules.OrderLifetime,
                        IdempotencyKey = key,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.PaymentOrders.Add(order);
                    await _db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    return Ok(order, returnBase);
                });
            }
            catch (DbUpdateException) when (attempt < MaxTries)
            {
                // Trùng khóa chống lặp hoặc trùng mã đơn: vòng sau trả đơn đã có, hoặc sinh mã khác
            }
        }
    }

    public async Task<Result<PaymentOrderDto>> GetOrderAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct)
    {
        var order = await FindMineAsync(userId, orderId, ct);
        if (order is null) return NotFound();
        if (IsOverdue(order))
        {
            await ExpireOverdueAsync(ct);
            order = (await FindMineAsync(userId, orderId, ct))!;
        }

        return Ok(order, returnBase);
    }

    public async Task<IReadOnlyList<PaymentOrderDto>> GetHistoryAsync(Guid userId, string returnBase, CancellationToken ct)
    {
        await ExpireOverdueAsync(ct);
        var orders = await _db.PaymentOrders.AsNoTracking().Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).Take(50).ToListAsync(ct);
        return orders.Select(o => ToDto(o, returnBase)).ToList();
    }

    public async Task<Result<PaymentOrderDto>> CancelAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct)
    {
        if (await FindMineAsync(userId, orderId, ct) is null) return NotFound();
        return await InLockedOrderAsync(orderId, async order =>
        {
            if (order.Status != PaymentOrderStatus.Pending) return Fail("ORDER_CLOSED", "Đơn này không còn chờ chuyển tiền nên không hủy được.");
            PaymentRules.Move(order, PaymentOrderStatus.Cancelled, _clock.UtcNow);
            await _db.SaveChangesAsync(ct);
            return Ok(order, returnBase);
        }, ct);
    }

    public async Task<Result<PaymentOrderDto>> CheckAsync(Guid userId, Guid orderId, string returnBase, CancellationToken ct)
    {
        var order = await FindMineAsync(userId, orderId, ct);
        if (order is null) return NotFound();
        if (order.Status is PaymentOrderStatus.Paid or PaymentOrderStatus.Refunded) return Ok(order, returnBase);

        var now = _clock.UtcNow;
        if (_sepay.IsConfigured)
        {
            // Chỉ yêu cầu nào giành được lượt mới hỏi SePay, bấm liên tục cũng chỉ hỏi một lần mỗi 15 giây
            var before = now - CheckEvery;
            int won = await _db.PaymentOrders.Where(o => o.Id == orderId && (o.LastCheckedAtUtc == null || o.LastCheckedAtUtc < before))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.LastCheckedAtUtc, now), ct);
            if (won == 1)
            {
                try
                {
                    foreach (var transfer in await _sepay.GetIncomingAsync(order.CreatedAt.AddMinutes(-5), order.Code, ct))
                    {
                        await RecordTransferAsync(transfer, ct);
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
                {
                    _logger.LogWarning("Chưa hỏi được SePay cho đơn {OrderId}: {Reason}", orderId, ex.GetType().Name);
                }
            }
        }

        return await GetOrderAsync(userId, orderId, returnBase, ct);
    }

    public async Task<TransferResult> RecordTransferAsync(IncomingTransfer transfer, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                var (result, paid) = await _db.Database.CreateExecutionStrategy().ExecuteAsync(() => RecordOnceAsync(transfer, ct));
                if (paid is { } orderId) await TrySendReceiptAsync(orderId, ct);
                return result;
            }
            catch (DbUpdateException) when (attempt < MaxTries)
            {
                // Một yêu cầu khác vừa ghi cùng khoản tiền hoặc vừa đổi ví: chạy lại từ đầu, lần này sẽ thấy dòng đã có
                await Task.Delay(Random.Shared.Next(20, 120), ct);
            }
        }
    }

    private async Task<(TransferResult Result, Guid? Paid)> RecordOnceAsync(IncomingTransfer transfer, CancellationToken ct)
    {
        _db.ChangeTracker.Clear();
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        string fingerprint = transfer.Fingerprint;
        if (await _db.PaymentEvents.IgnoreQueryFilters().AnyAsync(e => e.SepayId == transfer.SepayId || e.Fingerprint == fingerprint, ct))
        {
            return (TransferResult.AlreadySeen, null);
        }

        var now = _clock.UtcNow;
        var entry = new PaymentEvent
        {
            SepayId = Cut(transfer.SepayId, 80),
            Fingerprint = fingerprint,
            Source = transfer.Source,
            Gateway = Cut(transfer.Gateway, 60),
            TransferredAtUtc = transfer.TransferredAtUtc,
            AmountVnd = transfer.AmountVnd,
            Content = Cut(transfer.Content, 500),
            ReferenceCode = Cut(transfer.ReferenceCode, 120),
            CreatedAt = now,
            UpdatedAt = now
        };

        // Ghi khoản tiền trước: hai yêu cầu giống nhau tới cùng lúc thì chỉ một bên qua được khóa duy nhất
        entry.Outcome = PaymentEventOutcome.Unmatched;
        entry.NeedsAttention = true;
        _db.PaymentEvents.Add(entry);
        await _db.SaveChangesAsync(ct);

        var codes = PaymentRules.FindCodes(transfer.Code, transfer.Content);
        var matches = codes.Count == 0 ? [] : await _db.PaymentOrders.AsNoTracking().Where(o => codes.Contains(o.Code)).Select(o => o.Id).Take(2).ToListAsync(ct);
        bool paid = false;
        if (matches.Count == 1)
        {
            await LockAsync("payment_orders", matches[0], ct);
            var order = await _db.PaymentOrders.SingleAsync(o => o.Id == matches[0], ct);
            paid = await ApplyAsync(entry, order, now, ct);
            await _db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        _logger.LogInformation("Nhận khoản tiền {EventId} từ {Source}: {Outcome}.", entry.Id, entry.Source, entry.Outcome);
        return (TransferResult.Recorded, paid ? matches[0] : null);
    }

    /// <summary>Gắn khoản tiền vào đơn đã khóa. Trả về true khi đơn vừa được trả đủ.</summary>
    private async Task<bool> ApplyAsync(PaymentEvent entry, PaymentOrder order, DateTime now, CancellationToken ct)
    {
        entry.OrderId = order.Id;
        order.ReceivedVnd += entry.AmountVnd;
        order.MarkUpdated(now);

        if (order.Status is PaymentOrderStatus.Paid or PaymentOrderStatus.Refunded)
        {
            entry.Outcome = PaymentEventOutcome.DuplicatePayment;
            entry.NeedsAttention = true;
            return false;
        }

        if (order.Status == PaymentOrderStatus.NeedsReview)
        {
            entry.Outcome = PaymentEventOutcome.NeedsReview;
            entry.NeedsAttention = true;
            return false;
        }

        if (order.ReceivedVnd < order.AmountVnd)
        {
            entry.Outcome = PaymentEventOutcome.Underpaid;
            entry.NeedsAttention = false; // người dùng tự chuyển thêm được; không thì họ bấm nhờ hỗ trợ
            if (order.Status != PaymentOrderStatus.Underpaid) PaymentRules.Move(order, PaymentOrderStatus.Underpaid, now);
            return false;
        }

        if (!await CreditAsync(order, now, ct))
        {
            PaymentRules.Move(order, PaymentOrderStatus.NeedsReview, now);
            entry.Outcome = PaymentEventOutcome.NeedsReview;
            entry.NeedsAttention = true;
            return false;
        }

        bool extra = order.ReceivedVnd > order.AmountVnd;
        entry.Outcome = extra ? PaymentEventOutcome.Overpaid : PaymentEventOutcome.Credited;
        entry.NeedsAttention = extra;
        if (extra) entry.ResolutionNote = $"Thừa {order.ReceivedVnd - order.AmountVnd} đồng so với đơn.";
        return true;
    }

    /// <summary>Giao đúng món của đơn: kim cương hoặc thời gian dùng gói. Khóa chống lặp theo đơn nên gọi lại bao nhiêu lần cũng chỉ cộng một lần.</summary>
    private async Task<bool> CreditAsync(PaymentOrder order, DateTime now, CancellationToken ct)
    {
        bool exists = await _db.Users.AnyAsync(u => u.Id == order.UserId, ct)
            && !await _db.UserPrivacyCompliances.AnyAsync(c => c.UserId == order.UserId && c.AnonymizedAtUtc != null, ct);
        if (!exists) return false;

        if (order.Kind == ProductKind.Plan)
        {
            await _plans.ApplyOrderAsync(order, now, ct);
            PaymentRules.Move(order, PaymentOrderStatus.Paid, now);
            order.PaidAtUtc = now;
            return true;
        }

        var credit = await _economy.CreditAsync(order.UserId, CurrencyType.Gem, order.Gems, WalletTransactionReason.TopUp,
            $"topup:{order.Id:N}", order.Id.ToString(), "Nạp kim cương", enforceDailyCoinCap: false, ct: ct);
        if (!credit.IsSuccess) return false;
        PaymentRules.Move(order, PaymentOrderStatus.Paid, now);
        order.PaidAtUtc = now;
        return true;
    }

    public async Task<ReconcileResult> ReconcileAsync(TimeSpan window, CancellationToken ct)
    {
        var transfers = await _sepay.GetIncomingAsync(_clock.UtcNow - window, null, ct);
        int added = 0, credited = 0;
        foreach (var transfer in transfers)
        {
            if (await RecordTransferAsync(transfer, ct) == TransferResult.AlreadySeen) continue;
            added++;
            if (await _db.PaymentEvents.AsNoTracking().AnyAsync(e => e.SepayId == transfer.SepayId &&
                (e.Outcome == PaymentEventOutcome.Credited || e.Outcome == PaymentEventOutcome.Overpaid), ct)) credited++;
        }

        return new ReconcileResult(transfers.Count, added, credited);
    }

    public Task<int> ExpireOverdueAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        return _db.PaymentOrders.Where(o => o.Status == PaymentOrderStatus.Pending && o.ExpiresAtUtc <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, PaymentOrderStatus.Expired).SetProperty(o => o.UpdatedAt, now), ct);
    }

    // --- Quản trị ---

    public async Task<Result<bool>> AttachEventAsync(Guid eventId, string orderCode, string reason, CancellationToken ct)
    {
        string code = orderCode.Trim().ToUpperInvariant();
        var orderId = await _db.PaymentOrders.AsNoTracking().Where(o => o.Code == code).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(ct);
        if (orderId is null) return Result<bool>.Failure("ORDER_NOT_FOUND", "Không có đơn nào mang mã này.");

        bool paid = false;
        var result = await InLockedOrderAsync(orderId.Value, async order =>
        {
            var entry = await _db.PaymentEvents.FirstOrDefaultAsync(e => e.Id == eventId, ct);
            if (entry is null) return Result<bool>.Failure("EVENT_NOT_FOUND", "Không tìm thấy giao dịch.");
            if (entry.OrderId is not null) return Result<bool>.Failure("EVENT_ATTACHED", "Giao dịch này đã gắn với một đơn.");
            var now = _clock.UtcNow;
            paid = await ApplyAsync(entry, order, now, ct);
            entry.ResolutionNote = Cut($"Gắn tay: {reason.Trim()} {entry.ResolutionNote}".Trim(), 300);
            if (!entry.NeedsAttention) entry.ResolvedAtUtc = now;
            entry.MarkUpdated(now);
            await _db.SaveChangesAsync(ct);
            return Result<bool>.Success(paid);
        }, ct);
        if (paid) await TrySendReceiptAsync(orderId.Value, ct);
        return result;
    }

    public async Task<Result<bool>> ApproveAsync(Guid orderId, string reason, CancellationToken ct)
    {
        var result = await InLockedOrderAsync(orderId, async order =>
        {
            if (!PaymentRules.CanMove(order.Status, PaymentOrderStatus.Paid)) return Result<bool>.Failure("ORDER_CLOSED", "Đơn này đã trả hoặc đã hoàn tiền.");
            if (!await CreditAsync(order, _clock.UtcNow, ct)) return Result<bool>.Failure("CREDIT_FAILED", "Không cộng được vì tài khoản không còn tồn tại.");
            order.AdminNote = Cut(reason.Trim(), 300);
            await _db.SaveChangesAsync(ct);
            return Result<bool>.Success(true);
        }, ct);
        if (result.IsSuccess) await TrySendReceiptAsync(orderId, ct);
        return result;
    }

    public Task<Result<int>> RefundAsync(Guid orderId, bool revokeGems, string reason, CancellationToken ct) =>
        InLockedOrderAsync(orderId, async order =>
        {
            if (!PaymentRules.CanMove(order.Status, PaymentOrderStatus.Refunded)) return Result<int>.Failure("ORDER_CLOSED", "Chỉ hoàn được đơn đã nhận tiền và chưa hoàn.");
            var now = _clock.UtcNow;
            bool credited = order.Status == PaymentOrderStatus.Paid;
            if (credited && revokeGems && order.Kind == ProductKind.Plan)
            {
                double unused = await _plans.RevokeOrderAsync(order, now, ct);
                reason = $"{reason.Trim()} (thu hồi {unused:P0} thời gian chưa dùng)";
            }
            else if (credited && revokeGems)
            {
                // Đã tiêu bớt thì chỉ thu hồi phần còn lại, ví không bao giờ âm
                int left = await _db.Wallets.Where(w => w.UserId == order.UserId).Select(w => w.Gems).FirstOrDefaultAsync(ct);
                int take = Math.Min(left, order.Gems);
                if (take > 0)
                {
                    var debit = await _economy.DebitAsync(order.UserId, CurrencyType.Gem, take, WalletTransactionReason.TopUpRefund,
                        $"topup_refund:{order.Id:N}", order.Id.ToString(), "Thu hồi khi hoàn tiền", ct);
                    if (!debit.IsSuccess) return Result<int>.Failure(debit.ErrorCode!, debit.ErrorMessage!);
                    order.GemsRevoked = take;
                }
            }

            PaymentRules.Move(order, PaymentOrderStatus.Refunded, now);
            order.RefundedAtUtc = now;
            order.AdminNote = Cut(reason.Trim(), 300);
            await _db.SaveChangesAsync(ct);
            return Result<int>.Success(order.GemsRevoked);
        }, ct);

    // --- Biên nhận ---

    /// <summary>Thư hỏng hoặc hết hạn mức ngày thì để trống mốc gửi, việc định kỳ sẽ gửi lại trong 3 ngày.</summary>
    public async Task<int> SendMissingReceiptsAsync(CancellationToken ct)
    {
        if (!_email.IsConfigured) return 0;
        var since = _clock.UtcNow.AddDays(-3);
        var ids = await _db.PaymentOrders.AsNoTracking()
            .Where(o => o.Status == PaymentOrderStatus.Paid && o.ReceiptSentAtUtc == null && o.PaidAtUtc > since)
            .OrderBy(o => o.PaidAtUtc).Select(o => o.Id).Take(50).ToListAsync(ct);
        int sent = 0;
        foreach (var id in ids)
        {
            if (!await TrySendReceiptAsync(id, ct)) break;
            sent++;
        }

        return sent;
    }

    private async Task<bool> TrySendReceiptAsync(Guid orderId, CancellationToken ct)
    {
        if (!_email.IsConfigured) return false;
        try
        {
            var order = await _db.PaymentOrders.AsNoTracking().FirstAsync(o => o.Id == orderId, ct);
            string? address = await _db.Users.AsNoTracking().Where(u => u.Id == order.UserId).Select(u => u.Email).FirstOrDefaultAsync(ct);
            if (address is null) return false;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(8)); // SePay chờ phản hồi webhook tối đa 30 giây
            var vietnam = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
            string received = order.Kind == ProductKind.Plan
                ? $"Thời gian dùng: {order.DurationDays} ngày, trả trước, không tự động gia hạn"
                : $"Kim cương nhận được: {order.Gems}";
            string body = $"""
                Cảm ơn bạn đã ủng hộ VinaFlash!

                Mã đơn: {order.Code}
                Gói: {order.PackageName}
                Số tiền: {order.AmountVnd.ToString("N0", vietnam)} đ
                {received}
                Thời gian: {PaymentRules.ToVietnamTime(order.PaidAtUtc ?? order.UpdatedAt):HH:mm dd/MM/yyyy} (giờ Việt Nam)

                Nếu có gì chưa đúng, mở VinaFlash, vào Lịch sử nạp và bấm "Tôi cần hỗ trợ".
                """;
            if (!await _email.SendAsync(address, $"Biên nhận {(order.Kind == ProductKind.Plan ? $"gói {order.PackageName}" : "nạp kim cương")} {order.Code}", body, limit.Token)) return false;
            var now = _clock.UtcNow;
            await _db.PaymentOrders.Where(o => o.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.ReceiptSentAtUtc, now), ct);
            return true;
        }
        catch (Exception ex)
        {
            // Tiền đã vào ví rồi, thư hỏng không được làm webhook báo lỗi
            _logger.LogWarning("Chưa gửi được biên nhận đơn {OrderId}: {Reason}", orderId, ex.GetType().Name);
            return false;
        }
    }

    // --- Dùng chung ---

    private async Task<Result<T>> InLockedOrderAsync<T>(Guid orderId, Func<PaymentOrder, Task<Result<T>>> action, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    _db.ChangeTracker.Clear();
                    await using var tx = await _db.Database.BeginTransactionAsync(ct);
                    await LockAsync("payment_orders", orderId, ct);
                    var order = await _db.PaymentOrders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
                    if (order is null) return Result<T>.Failure("ORDER_NOT_FOUND", "Không tìm thấy đơn nạp.");
                    var result = await action(order);
                    if (result.IsSuccess) await tx.CommitAsync(ct);
                    return result;
                });
            }
            catch (DbUpdateException) when (attempt < MaxTries)
            {
                await Task.Delay(Random.Shared.Next(20, 120), ct);
            }
        }
    }

    /// <summary>Khóa dòng tới hết giao dịch. SQLite (chỉ dùng khi test) đã khóa cả file lúc mở giao dịch.</summary>
    private Task LockAsync(string table, Guid id, CancellationToken ct) => _db.Database.IsNpgsql()
#pragma warning disable EF1002 // tên bảng là hằng số trong code, mã đi qua tham số
        ? _db.Database.ExecuteSqlRawAsync($"SELECT 1 FROM {table} WHERE \"Id\" = {{0}} FOR UPDATE", [id], ct)
#pragma warning restore EF1002
        : Task.CompletedTask;

    private Task<PaymentOrder?> FindMineAsync(Guid userId, Guid orderId, CancellationToken ct) =>
        _db.PaymentOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct);

    private bool IsOverdue(PaymentOrder order) => order.Status == PaymentOrderStatus.Pending && order.ExpiresAtUtc <= _clock.UtcNow;

    private static Result<PaymentOrderDto> Fail(string code, string message) => Result<PaymentOrderDto>.Failure(code, message);

    private static Result<PaymentOrderDto> NotFound() => Fail("ORDER_NOT_FOUND", "Không tìm thấy đơn nạp.");

    private Result<PaymentOrderDto> Ok(PaymentOrder order, string returnBase) => Result<PaymentOrderDto>.Success(ToDto(order, returnBase));

    private PaymentOrderDto ToDto(PaymentOrder o, string returnBase)
    {
        int left = o.Status == PaymentOrderStatus.Pending ? Math.Max(0, (int)(o.ExpiresAtUtc - _clock.UtcNow).TotalSeconds) : 0;
        long due = o.AmountVnd - o.ReceivedVnd;
        bool open = o.Status is PaymentOrderStatus.Pending or PaymentOrderStatus.Underpaid;
        PaymentTransferDto? transfer = null;
        if (open && due > 0 && _options.Problems().Count == 0)
        {
            string content = _options.TransferContent(o.Code);
            transfer = new PaymentTransferDto(
                VietQr.Build(_options.BankBin.Trim(), _options.AccountNumber.Trim(), due, content),
                _options.BankName.Trim(), _options.BankCode.Trim().ToLowerInvariant(), _options.AccountNumber.Trim(), _options.AccountName.Trim(),
                due, content, $"{returnBase}/payment/return/{o.Id:N}");
        }

        return new PaymentOrderDto(o.Id, o.Code, o.PackageName, o.AmountVnd, o.Gems, o.Status, o.ReceivedVnd, o.CreatedAt, o.ExpiresAtUtc, o.PaidAtUtc, left, transfer, o.Kind, o.Tier, o.DurationDays);
    }

    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];
}
