using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Jobs;
using VinaFlash.Infrastructure.Server.Payments;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Doanh thu, đơn nạp, giao dịch chưa khớp và gói nạp. Thao tác nào đụng tới tiền cũng cần lý do và được ghi nhật ký.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/payments")]
public sealed class AdminPaymentsController : ControllerBase
{
    private const int MinReason = 5;

    private readonly AppDbContext _db;
    private readonly IPaymentService _payments;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly PaymentOptions _options;

    public AdminPaymentsController(AppDbContext db, IPaymentService payments, IAuditLogService audit, IDateTimeProvider clock, IOptions<PaymentOptions> options)
    {
        _db = db;
        _payments = payments;
        _audit = audit;
        _clock = clock;
        _options = options.Value;
    }

    public sealed record PeriodRevenue(long AmountVnd, int Orders);
    public sealed record PackageRevenue(string Name, long AmountVnd, int Orders);
    public sealed record ReconcileInfo(DateTime StartedAtUtc, string Status, string? Summary, string? Error);
    public sealed record PaymentOverview(bool Enabled, IReadOnlyList<string> ConfigProblems, bool CanReconcile, PeriodRevenue Today, PeriodRevenue Week,
        PeriodRevenue Month, IReadOnlyList<PackageRevenue> ByPackage, double SuccessRate, int NeedsAttention, int MissedWebhooks, string? Warning, ReconcileInfo? LastReconcile,
        PeriodRevenue GemsMonth, PeriodRevenue ProMonth, PeriodRevenue MaxMonth, string? WarningCode);

    [HttpGet("overview")]
    [ProducesResponseType(typeof(PaymentOverview), StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        await _payments.ExpireOverdueAsync(ct);
        var now = _clock.UtcNow;
        var today = PaymentRules.ToVietnamTime(now).Date;
        var dayStart = PaymentRules.FromVietnamTime(today);
        var weekStart = PaymentRules.FromVietnamTime(today.AddDays(-(((int)today.DayOfWeek + 6) % 7)));
        var monthStart = PaymentRules.FromVietnamTime(new DateTime(today.Year, today.Month, 1));
        var earliest = weekStart < monthStart ? weekStart : monthStart;

        // Doanh thu tính theo giá đơn đã trả, không tính đơn đã hoàn tiền
        var paid = await _db.PaymentOrders.AsNoTracking()
            .Where(o => o.Status == PaymentOrderStatus.Paid && o.PaidAtUtc >= earliest)
            .Select(o => new { o.PackageName, o.AmountVnd, At = o.PaidAtUtc!.Value, o.Kind, o.Tier }).ToListAsync(ct);
        PeriodRevenue Since(DateTime start) => new(paid.Where(p => p.At >= start).Sum(p => (long)p.AmountVnd), paid.Count(p => p.At >= start));
        PeriodRevenue OfKind(ProductKind kind, PlanTier tier)
        {
            var rows = paid.Where(p => p.At >= monthStart && p.Kind == kind && p.Tier == tier).ToList();
            return new PeriodRevenue(rows.Sum(p => (long)p.AmountVnd), rows.Count);
        }


        var closed = await _db.PaymentOrders.AsNoTracking()
            .Where(o => o.CreatedAt >= monthStart && o.Status != PaymentOrderStatus.Pending)
            .GroupBy(o => o.Status == PaymentOrderStatus.Paid || o.Status == PaymentOrderStatus.Refunded)
            .Select(g => new { Success = g.Key, Count = g.Count() }).ToListAsync(ct);
        int all = closed.Sum(c => c.Count);

        // Khoản tiền chỉ thấy nhờ đối soát nghĩa là webhook đã không tới
        var weekAgo = now.AddDays(-7);
        var sources = await _db.PaymentEvents.AsNoTracking().Where(e => e.CreatedAt >= weekAgo)
            .GroupBy(e => e.Source).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int missed = sources.Where(s => s.Key == PaymentEventSource.Reconciliation).Sum(s => s.Count);
        int heard = sources.Where(s => s.Key == PaymentEventSource.Webhook).Sum(s => s.Count);
        string? warning = missed > 0 && heard == 0
            ? "7 ngày qua có tiền vào nhưng không webhook nào tới. Kiểm tra webhook trong SePay còn bật và đúng địa chỉ."
            : missed > heard && missed >= 3 ? "Quá nửa số khoản tiền trong 7 ngày qua phải nhờ đối soát mới thấy. Kiểm tra nhật ký gửi webhook trong SePay." : null;

        var last = await _db.JobRuns.AsNoTracking().Where(j => j.JobName == PaymentReconcileJob.JobName)
            .OrderByDescending(j => j.StartedAtUtc)
            .Select(j => new ReconcileInfo(j.StartedAtUtc, j.Status.ToString(), j.Summary, j.Error)).FirstOrDefaultAsync(ct);

        return Ok(new PaymentOverview(
            _options.Enabled, _options.Problems(), !string.IsNullOrWhiteSpace(_options.Sepay.ApiToken),
            Since(dayStart), Since(weekStart), Since(monthStart),
            paid.Where(p => p.At >= monthStart).GroupBy(p => p.PackageName)
                .Select(g => new PackageRevenue(g.Key, g.Sum(p => (long)p.AmountVnd), g.Count())).OrderByDescending(p => p.AmountVnd).ToList(),
            all == 0 ? 0 : Math.Round((double)closed.Where(c => c.Success).Sum(c => c.Count) / all, 3),
            await _db.PaymentEvents.CountAsync(e => e.NeedsAttention, ct) + await _db.PaymentOrders.CountAsync(o => o.Status == PaymentOrderStatus.NeedsReview, ct),
            missed, warning, last,
            OfKind(ProductKind.Gems, PlanTier.Free), OfKind(ProductKind.Plan, PlanTier.Pro), OfKind(ProductKind.Plan, PlanTier.Max),
            warning is null ? null : heard == 0 ? "silent" : "often"));
    }

    public sealed record AdminOrderRow(Guid Id, string Code, Guid UserId, string? Email, string PackageName, int AmountVnd, long ReceivedVnd, int Gems,
        string Status, DateTime CreatedAtUtc, DateTime? PaidAtUtc, DateTime? RefundedAtUtc, int GemsRevoked, string? AdminNote,
        ProductKind Kind, PlanTier Tier, int DurationDays);
    public sealed record AdminOrderPage(IReadOnlyList<AdminOrderRow> Items, int Total, int Page, int PageSize);

    [HttpGet("orders")]
    [ProducesResponseType(typeof(AdminOrderPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> Orders([FromQuery] PaymentOrderStatus? status, [FromQuery] string? search, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        const int size = 30;
        page = Math.Max(1, page);
        await _payments.ExpireOverdueAsync(ct);
        var query = Rows(status, search);
        int total = await query.CountAsync(ct);
        return Ok(new AdminOrderPage(await query.Skip((page - 1) * size).Take(size).ToListAsync(ct), total, page, size));
    }

    private IQueryable<AdminOrderRow> Rows(PaymentOrderStatus? status, string? search, Guid? id = null)
    {
        var orders = _db.PaymentOrders.AsNoTracking();
        if (id is { } one) orders = orders.Where(o => o.Id == one);
        if (status is { } wanted) orders = orders.Where(o => o.Status == wanted);
        var rows = from o in orders
                   join u in _db.Users.AsNoTracking() on o.UserId equals u.Id into users
                   from u in users.DefaultIfEmpty()
                   select new { o, Email = u == null ? null : u.Email, Normal = u == null ? null : u.NormalizedEmail };
        if (search?.Trim().ToUpperInvariant() is { Length: > 0 } text) rows = rows.Where(r => r.o.Code.Contains(text) || (r.Normal != null && r.Normal.Contains(text)));
        return rows.OrderByDescending(r => r.o.CreatedAt).Select(r => new AdminOrderRow(r.o.Id, r.o.Code, r.o.UserId, r.Email, r.o.PackageName, r.o.AmountVnd, r.o.ReceivedVnd, r.o.Gems,
            r.o.Status.ToString(), r.o.CreatedAt, r.o.PaidAtUtc, r.o.RefundedAtUtc, r.o.GemsRevoked, r.o.AdminNote, r.o.Kind, r.o.Tier, r.o.DurationDays));
    }

    /// <param name="Code">created, moneyIn, gemsAdded, planOpened; null khi là một dòng nhật ký, lúc đó Title là mã thao tác.</param>
    public sealed record TimelineEntry(DateTime AtUtc, string Title, string? Detail, string? Code = null, long? AmountVnd = null, string? Outcome = null);
    public sealed record AdminOrderDetail(AdminOrderRow Order, int CurrentGems, IReadOnlyList<TimelineEntry> Timeline);

    [HttpGet("orders/{id:guid}")]
    [ProducesResponseType(typeof(AdminOrderDetail), StatusCodes.Status200OK)]
    public async Task<IActionResult> Order(Guid id, CancellationToken ct)
    {
        var row = await Rows(null, null, id).FirstOrDefaultAsync(ct);
        if (row is null) return NotFound();

        var timeline = new List<TimelineEntry> { new(row.CreatedAtUtc, "Tạo đơn", $"{row.PackageName}, {Money(row.AmountVnd)}", "created", row.AmountVnd) };
        var events = await _db.PaymentEvents.AsNoTracking().Where(e => e.OrderId == id).ToListAsync(ct);
        timeline.AddRange(events.Select(e => new TimelineEntry(e.TransferredAtUtc, $"Tiền vào {Money(e.AmountVnd)}",
            $"{OutcomeText(e.Outcome)}. {(e.Source == PaymentEventSource.Webhook ? "Webhook" : "Đối soát")}, {e.Gateway}. {e.ResolutionNote}".Trim(),
            "moneyIn", e.AmountVnd, e.Outcome.ToString())));
        if (row.PaidAtUtc is { } paidAt) timeline.Add(new(paidAt, row.Kind == ProductKind.Plan ? $"Mở {row.PackageName}, {row.DurationDays} ngày" : $"Cộng {row.Gems} kim cương", null,
            row.Kind == ProductKind.Plan ? "planOpened" : "gemsAdded"));
        string key = id.ToString();
        timeline.AddRange(await _db.AuditLogs.AsNoTracking().Where(a => a.EntityType == "PaymentOrder" && a.EntityId == key)
            .Select(a => new TimelineEntry(a.CreatedAt, a.Action, a.MetadataJson, null, null, null)).ToListAsync(ct));
        int gems = await _db.Wallets.AsNoTracking().Where(w => w.UserId == row.UserId).Select(w => w.Gems).FirstOrDefaultAsync(ct);
        return Ok(new AdminOrderDetail(row, gems, timeline.OrderBy(t => t.AtUtc).ToList()));
    }

    public sealed record AdminEventRow(Guid Id, DateTime TransferredAtUtc, long AmountVnd, string Content, string Gateway, string ReferenceCode,
        string Outcome, string OutcomeText, string? OrderCode, string? Note);

    [HttpGet("events")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminEventRow>), StatusCodes.Status200OK)]
    public async Task<IActionResult> WaitingEvents(CancellationToken ct)
    {
        var rows = await _db.PaymentEvents.AsNoTracking().Include(e => e.Order).Where(e => e.NeedsAttention)
            .OrderByDescending(e => e.TransferredAtUtc).Take(200).ToListAsync(ct);
        return Ok(rows.Select(e => new AdminEventRow(e.Id, e.TransferredAtUtc, e.AmountVnd, e.Content, e.Gateway, e.ReferenceCode,
            e.Outcome.ToString(), OutcomeText(e.Outcome), e.Order?.Code, e.ResolutionNote)).ToList());
    }

    public sealed record ReasonRequest(string Reason);
    public sealed record AttachEventRequest(string OrderCode, string Reason);
    public sealed record RefundRequest(string Reason, bool RevokeGems);

    [HttpPost("events/{id:guid}/attach")]
    public async Task<IActionResult> Attach(Guid id, [FromBody] AttachEventRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var result = await _payments.AttachEventAsync(id, request.OrderCode ?? "", request.Reason, ct);
        if (!result.IsSuccess) return Failure(result.ErrorCode, result.ErrorMessage);
        await AuditAsync("PAYMENT_EVENT_ATTACH", "PaymentEvent", id, new { request.OrderCode, request.Reason, credited = result.Value }, ct);
        return Ok(new { credited = result.Value });
    }

    [HttpPost("events/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var entry = await _db.PaymentEvents.FirstOrDefaultAsync(e => e.Id == id && e.NeedsAttention, ct);
        if (entry is null) return NotFound();
        var now = _clock.UtcNow;
        entry.NeedsAttention = false;
        entry.ResolvedAtUtc = now;
        entry.ResolutionNote = Cut(request.Reason.Trim());
        entry.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);
        await AuditAsync("PAYMENT_EVENT_RESOLVE", "PaymentEvent", id, new { request.Reason }, ct);
        return NoContent();
    }

    [HttpPost("orders/{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var result = await _payments.ApproveAsync(id, request.Reason, ct);
        if (!result.IsSuccess) return Failure(result.ErrorCode, result.ErrorMessage);
        await AuditAsync("PAYMENT_ORDER_APPROVE", "PaymentOrder", id, new { request.Reason }, ct);
        return NoContent();
    }

    /// <summary>Chỉ ghi nhận: việc chuyển trả tiền do chủ tài khoản tự làm ở ngân hàng.</summary>
    [HttpPost("orders/{id:guid}/refund")]
    public async Task<IActionResult> Refund(Guid id, [FromBody] RefundRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var result = await _payments.RefundAsync(id, request.RevokeGems, request.Reason, ct);
        if (!result.IsSuccess) return Failure(result.ErrorCode, result.ErrorMessage);
        await AuditAsync("PAYMENT_ORDER_REFUND", "PaymentOrder", id, new { request.Reason, request.RevokeGems, gemsRevoked = result.Value }, ct);
        return Ok(new { gemsRevoked = result.Value });
    }

    [HttpPost("reconcile")]
    public async Task<IActionResult> Reconcile([FromServices] IJobRunner runner, CancellationToken ct)
    {
        var outcome = await runner.RunAsync(PaymentReconcileJob.JobName, ct);
        if (outcome.Run is not { } run) return Failure("JOB_ALREADY_RUNNING", "Đối soát đang chạy, chờ một lát nhé.");
        await AuditAsync("PAYMENT_RECONCILE", "JobRun", run.Id, new { run.Summary }, ct);
        return Ok(new ReconcileInfo(run.StartedAtUtc, run.Status.ToString(), run.Summary, run.Error));
    }

    public sealed record AdminPackage(Guid Id, string Code, string Name, int PriceVnd, int Gems, int SortOrder, bool IsActive, bool AdminOnly,
        ProductKind Kind, PlanTier Tier, int DurationDays);
    public sealed record SavePackageRequest(string Code, string Name, int PriceVnd, int Gems, int SortOrder, bool IsActive, bool AdminOnly,
        ProductKind Kind = ProductKind.Gems, PlanTier Tier = PlanTier.Free, int DurationDays = 0);

    [HttpGet("packages")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminPackage>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Packages(CancellationToken ct) => Ok(await _db.TopUpPackages.AsNoTracking()
        .OrderBy(p => p.SortOrder).ThenBy(p => p.PriceVnd)
        .Select(p => new AdminPackage(p.Id, p.Code, p.Name, p.PriceVnd, p.Gems, p.SortOrder, p.IsActive, p.AdminOnly, p.Kind, p.Tier, p.DurationDays)).ToListAsync(ct));

    [HttpPost("packages")]
    public Task<IActionResult> CreatePackage([FromBody] SavePackageRequest request, CancellationToken ct) => SavePackageAsync(null, request, ct);

    [HttpPut("packages/{id:guid}")]
    public Task<IActionResult> UpdatePackage(Guid id, [FromBody] SavePackageRequest request, CancellationToken ct) => SavePackageAsync(id, request, ct);

    private async Task<IActionResult> SavePackageAsync(Guid? id, SavePackageRequest request, CancellationToken ct)
    {
        string code = request.Code?.Trim() ?? "", name = request.Name?.Trim() ?? "";
        if (code.Length is 0 or > 40 || name.Length is 0 or > 80) return Failure("INVALID_PACKAGE", "Mã và tên gói không được trống hoặc quá dài.", StatusCodes.Status400BadRequest);
        if (request.PriceVnd is < 1_000 or > 10_000_000) return Failure("INVALID_PACKAGE", "Giá phải từ 1.000 đến 10.000.000 đồng.", StatusCodes.Status400BadRequest);
        bool plan = request.Kind == ProductKind.Plan;
        if (!plan && request.Gems is < 1 or > 100_000) return Failure("INVALID_PACKAGE", "Kim cương phải từ 1 đến 100.000.", StatusCodes.Status400BadRequest);
        if (plan && (request.Tier is not (PlanTier.Pro or PlanTier.Max) || request.DurationDays is < 1 or > 3650))
        {
            return Failure("INVALID_PACKAGE", "Gói phải là Pro hoặc Max, thời hạn từ 1 đến 3650 ngày.", StatusCodes.Status400BadRequest);
        }

        if (await _db.TopUpPackages.IgnoreQueryFilters().AnyAsync(p => p.Code == code && p.Id != id, ct)) return Failure("PACKAGE_CODE_TAKEN", "Mã gói này đã có.");
        var now = _clock.UtcNow;
        var package = id is null ? new TopUpPackage { CreatedAt = now } : await _db.TopUpPackages.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (package is null) return NotFound();
        if (id is not null && package.Kind != request.Kind) return Failure("INVALID_PACKAGE", "Không đổi được loại hàng của gói đã có. Hãy tạo gói mới.", StatusCodes.Status400BadRequest);
        var before = new { package.Name, package.PriceVnd, package.Gems, package.IsActive, package.AdminOnly };
        (package.Code, package.Name, package.PriceVnd, package.Gems) = (code, name, request.PriceVnd, plan ? 0 : request.Gems);
        (package.Kind, package.Tier, package.DurationDays) = (request.Kind, plan ? request.Tier : PlanTier.Free, plan ? request.DurationDays : 0);
        (package.SortOrder, package.IsActive, package.AdminOnly) = (request.SortOrder, request.IsActive, request.AdminOnly);
        package.MarkUpdated(now);
        if (id is null) _db.TopUpPackages.Add(package);
        await _db.SaveChangesAsync(ct);
        await AuditAsync(id is null ? "TOPUP_PACKAGE_CREATE" : "TOPUP_PACKAGE_UPDATE", "TopUpPackage", package.Id, new { before = id is null ? null : before, after = request }, ct);
        return Ok(new AdminPackage(package.Id, package.Code, package.Name, package.PriceVnd, package.Gems, package.SortOrder, package.IsActive, package.AdminOnly, package.Kind, package.Tier, package.DurationDays));
    }

    [HttpGet("orders.csv")]
    public async Task<IActionResult> Export([FromQuery] PaymentOrderStatus? status, [FromQuery] string? search, CancellationToken ct)
    {
        var rows = await Rows(status, search).Take(10_000).ToListAsync(ct);
        var csv = new StringBuilder("Mã đơn,Email,Gói,Giá,Đã nhận,Kim cương,Trạng thái,Tạo lúc,Trả lúc,Hoàn lúc,Thu hồi,Ghi chú\r\n");
        foreach (var o in rows)
        {
            csv.AppendJoin(',', new[]
            {
                o.Code, o.Email, o.PackageName, Number(o.AmountVnd), Number(o.ReceivedVnd), Number(o.Gems), o.Status,
                Time(o.CreatedAtUtc), Time(o.PaidAtUtc), Time(o.RefundedAtUtc), Number(o.GemsRevoked), o.AdminNote
            }.Select(CsvCell)).Append("\r\n");
        }

        await AuditAsync("PAYMENT_EXPORT", "PaymentOrder", null, new { status, rows = rows.Count }, ct);
        // Dấu BOM để Excel đọc đúng tiếng Việt
        return File([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())], "text/csv; charset=utf-8", $"don-nap-{PaymentRules.ToVietnamTime(_clock.UtcNow):yyyyMMdd}.csv");

        static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
        static string? Time(DateTime? utc) => utc is { } at ? PaymentRules.ToVietnamTime(at).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Ô bắt đầu bằng = + - @ hoặc tab bị Excel coi là công thức, nên thêm dấu nháy đơn phía trước.</summary>
    public static string CsvCell(string? value)
    {
        string text = value ?? "";
        if (text.Length > 0 && "=+-@\t\r\n".Contains(text[0])) text = "'" + text;
        return text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    private static string Cut(string text) => text.Length <= 300 ? text : text[..300];

    private static string Money(long vnd) => $"{vnd.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"))} đ";

    private static string OutcomeText(PaymentEventOutcome outcome) => outcome switch
    {
        PaymentEventOutcome.Credited => "Đủ tiền, đã cộng",
        PaymentEventOutcome.Overpaid => "Chuyển thừa, đã cộng đúng gói",
        PaymentEventOutcome.Underpaid => "Chuyển thiếu, chưa cộng",
        PaymentEventOutcome.DuplicatePayment => "Đơn đã đóng, không cộng thêm",
        PaymentEventOutcome.Unmatched => "Không khớp đơn nào",
        _ => "Cần xem lại"
    };

    private ObjectResult? MissingReason(string? reason) => reason?.Trim().Length >= MinReason
        ? null
        : Failure("REASON_REQUIRED", $"Bắt buộc nhập lý do, tối thiểu {MinReason} ký tự.", StatusCodes.Status400BadRequest);

    private ObjectResult Failure(string? code, string? message, int status = StatusCodes.Status409Conflict) => Problem(title: code, detail: message, statusCode: status);

    private Task AuditAsync(string action, string type, Guid? id, object data, CancellationToken ct) =>
        _audit.RecordAsync(User.GetUserId(), action, type, id?.ToString(), data, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
}
