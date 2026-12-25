using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Payments;

namespace VinaFlash.Tests.Integration;

/// <summary>API có bật nạp tiền, SePay và hộp thư đều là bản giả trong bộ nhớ. Số tài khoản là số bịa.</summary>
public class PaymentApiFactory : VinaFlashApiFactory
{
    public const string Secret = "whsec_only_for_tests_0123456789";
    public const string Account = "0123456789";

    public FakeSepay Sepay { get; } = new();
    public FakeMailbox Mail { get; } = new();
    protected virtual string Enabled => "true";
    protected virtual string WebhookSecret => Secret;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Payment:Enabled"] = Enabled,
            ["Payment:BankBin"] = "970422",
            ["Payment:BankCode"] = "mb",
            ["Payment:BankName"] = "MB Bank",
            ["Payment:AccountNumber"] = Account,
            ["Payment:AccountName"] = "NGUYEN VAN THU",
            ["Sepay:WebhookSecret"] = WebhookSecret
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ISepayClient>();
            services.AddSingleton<ISepayClient>(Sepay);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Mail);
        });
    }
}

public sealed class PaymentClosedApiFactory : PaymentApiFactory
{
    protected override string Enabled => "false";
}

public sealed class PaymentNoSecretApiFactory : PaymentApiFactory
{
    protected override string WebhookSecret => "";
}

public sealed class FakeSepay : ISepayClient
{
    public List<IncomingTransfer> Rows { get; } = [];
    public bool Broken { get; set; }
    public int Calls { get; private set; }
    public bool IsConfigured => true;

    public Task<IReadOnlyList<IncomingTransfer>> GetIncomingAsync(DateTime sinceUtc, string? contentContains, CancellationToken ct)
    {
        Calls++;
        if (Broken) throw new HttpRequestException("hỏng thử");
        return Task.FromResult<IReadOnlyList<IncomingTransfer>>(Rows.Where(r => contentContains is null || r.Content.Contains(contentContains)).ToList());
    }
}

public sealed class FakeMailbox : IEmailSender
{
    public System.Collections.Concurrent.ConcurrentQueue<string> Subjects { get; } = new();
    public bool OutOfQuota { get; set; }
    public bool IsConfigured => true;

    public Task<bool> SendAsync(string toEmail, string subject, string textBody, CancellationToken ct = default)
    {
        if (!OutOfQuota) Subjects.Enqueue(subject);
        return Task.FromResult(!OutOfQuota);
    }
}

internal static class SepaySimulator
{
    private static int _nextId = 90_000;

    public static int NewId() => Interlocked.Increment(ref _nextId);

    public static string Payload(int id, string content, long amount, string type = "in", string account = PaymentApiFactory.Account, string? code = null, DateTime? at = null) =>
        JsonSerializer.Serialize(new
        {
            id,
            gateway = "MBBank",
            transactionDate = PaymentRules.ToVietnamTime(at ?? DateTime.UtcNow).ToString("yyyy-MM-dd HH:mm:ss"),
            accountNumber = account,
            subAccount = "",
            code,
            content,
            transferType = type,
            description = content,
            transferAmount = amount,
            accumulated = 987_654_321,
            referenceCode = $"FT{id}"
        });

    public static async Task<HttpResponseMessage> SendAsync(this HttpClient client, string payload, string secret = PaymentApiFactory.Secret, long? timestamp = null, string? signature = null)
    {
        byte[] body = Encoding.UTF8.GetBytes(payload);
        long at = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/sepay/webhook") { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json");
        request.Headers.Add("X-SePay-Timestamp", at.ToString());
        if (signature != "") request.Headers.Add("X-SePay-Signature", signature ?? PaymentRules.Sign(body, at, secret));
        return await client.SendAsync(request);
    }

    public static async Task PayAsync(this HttpClient client, string content, long amount, int? id = null) =>
        (await client.SendAsync(Payload(id ?? NewId(), content, amount))).StatusCode.Should().Be(HttpStatusCode.OK);
}

public sealed class PaymentIntegrationTests : IClassFixture<PaymentApiFactory>
{
    private readonly PaymentApiFactory _factory;
    private readonly HttpClient _sepay;

    public PaymentIntegrationTests(PaymentApiFactory factory)
    {
        _factory = factory;
        _sepay = factory.CreateClient();
    }

    private async Task<PaymentOrderDto> OrderAsync(TestAccount account, int price = 19_000, string? key = null)
    {
        var catalog = (await account.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!;
        var response = await account.Client.PostAsJsonAsync("/api/payments/orders",
            new CreatePaymentOrderRequest(catalog.Packages.Single(p => p.PriceVnd == price).Id, key ?? Guid.NewGuid().ToString("N")));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PaymentOrderDto>())!;
    }

    private static async Task<PaymentOrderDto> StateAsync(TestAccount account, PaymentOrderDto order) =>
        (await account.Client.GetFromJsonAsync<PaymentOrderDto>($"/api/payments/orders/{order.Id}"))!;

    private static async Task<int> GemsAsync(TestAccount account) => (await account.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Gems;

    private Task<PaymentEvent> LastEventAsync(string content) =>
        _factory.WithDbAsync(db => db.PaymentEvents.AsNoTracking().Where(e => e.Content.Contains(content)).OrderByDescending(e => e.CreatedAt).FirstAsync());

    [Fact]
    public async Task Catalog_HidesTheAdminTestPackage_AndBiggerPacksAreBetterValue()
    {
        var user = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);

        var catalog = (await user.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!;
        catalog.Enabled.Should().BeTrue();
        catalog.Packages.Select(p => p.PriceVnd).Should().Equal(19_000, 49_000, 99_000);
        catalog.Packages.Select(p => (double)p.PriceVnd / p.Gems).Should().BeInDescendingOrder();

        var forAdmin = (await admin.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!;
        var test = forAdmin.Packages.Single(p => p.PriceVnd == 2_000);
        (await user.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(test.Id, "thu-goi-quan-tri")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ExactPayment_CreditsOnce_AndSendsAReceipt()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        order.Transfer!.QrPayload.Should().Contain(order.Code).And.Contain("540519000");
        order.Transfer.Content.Should().Be(order.Code);

        await _sepay.PayAsync($"{order.Code} chuyen tien", 19_000);

        var paid = await StateAsync(user, order);
        paid.Status.Should().Be(PaymentOrderStatus.Paid);
        paid.Transfer.Should().BeNull();
        (await GemsAsync(user)).Should().Be(order.Gems);
        _factory.Mail.Subjects.Should().ContainSingle(s => s.Contains(order.Code));
        (await LastEventAsync(order.Code)).Should().Match<PaymentEvent>(e => e.Outcome == PaymentEventOutcome.Credited && !e.NeedsAttention);
    }

    [Fact]
    public async Task BankGluesTextAroundTheCode_StillMatches()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        await _sepay.PayAsync($"MBVCB.123VF{order.Code.ToLowerInvariant()}CT tu 0987", 19_000);
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Paid);
    }

    [Fact]
    public async Task Overpaid_CreditsExactlyThePackage_AndAsksForReview()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        await _sepay.PayAsync(order.Code, 25_000);

        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Paid);
        (await GemsAsync(user)).Should().Be(order.Gems);
        (await LastEventAsync(order.Code)).Should().Match<PaymentEvent>(e => e.Outcome == PaymentEventOutcome.Overpaid && e.NeedsAttention);
    }

    [Fact]
    public async Task Underpaid_CreditsNothing_ThenSendingTheRestCompletesTheOrder()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        await _sepay.PayAsync(order.Code, 10_000);

        var partial = await StateAsync(user, order);
        partial.Status.Should().Be(PaymentOrderStatus.Underpaid);
        partial.Transfer!.AmountVnd.Should().Be(9_000);
        (await GemsAsync(user)).Should().Be(0);

        await _sepay.PayAsync(order.Code, 9_000);
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Paid);
        (await GemsAsync(user)).Should().Be(order.Gems);
    }

    [Theory]
    [InlineData(PaymentOrderStatus.Expired)]
    [InlineData(PaymentOrderStatus.Cancelled)]
    public async Task LateButCorrectPayment_IsStillCredited(PaymentOrderStatus closedAs)
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        if (closedAs == PaymentOrderStatus.Cancelled) (await user.Client.PostAsync($"/api/payments/orders/{order.Id}/cancel", null)).EnsureSuccessStatusCode();
        else await _factory.WithDbAsync(db => db.PaymentOrders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1))));
        (await StateAsync(user, order)).Status.Should().Be(closedAs);

        await _sepay.PayAsync(order.Code, 19_000);
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Paid);
        (await GemsAsync(user)).Should().Be(order.Gems);
    }

    [Fact]
    public async Task PayingTwice_CreditsOnce_AndTheSecondGoesToReview()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        await _sepay.PayAsync(order.Code, 19_000);
        await _sepay.PayAsync(order.Code, 19_000);

        (await GemsAsync(user)).Should().Be(order.Gems);
        (await LastEventAsync(order.Code)).Should().Match<PaymentEvent>(e => e.Outcome == PaymentEventOutcome.DuplicatePayment && e.NeedsAttention);
    }

    [Fact]
    public async Task WrongContent_IsNeverGuessed_AndAdminCanAttachItWithAReason()
    {
        var user = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        var order = await OrderAsync(user);
        string note = $"tien an trua {Guid.NewGuid():N}";
        await _sepay.PayAsync(note, 19_000);

        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Pending);
        var waiting = (await admin.Client.GetFromJsonAsync<List<AdminPaymentsController.AdminEventRow>>("/api/admin/payments/events"))!;
        var row = waiting.Single(e => e.Content == note);
        row.Outcome.Should().Be("Unmatched");

        (await admin.Client.PostAsJsonAsync($"/api/admin/payments/events/{row.Id}/attach", new { orderCode = order.Code, reason = "" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await user.Client.PostAsJsonAsync($"/api/admin/payments/events/{row.Id}/attach", new { orderCode = order.Code, reason = "tự gắn cho mình" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await GemsAsync(user)).Should().Be(0);

        (await admin.Client.PostAsJsonAsync($"/api/admin/payments/events/{row.Id}/attach", new { orderCode = order.Code, reason = "khách gửi ảnh chuyển khoản" })).EnsureSuccessStatusCode();
        (await GemsAsync(user)).Should().Be(order.Gems);
        (await admin.Client.PostAsJsonAsync($"/api/admin/payments/events/{row.Id}/attach", new { orderCode = order.Code, reason = "bấm nhầm lần nữa" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GemsAsync(user)).Should().Be(order.Gems);
    }

    [Fact]
    public async Task TwentyIdenticalWebhooksAtOnce_CreditOnce()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        string payload = SepaySimulator.Payload(SepaySimulator.NewId(), order.Code, 19_000);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _factory.CreateClient().SendAsync(payload)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await GemsAsync(user)).Should().Be(order.Gems);
        (await _factory.WithDbAsync(db => db.PaymentEvents.CountAsync(e => e.Content == order.Code))).Should().Be(1);
        (await _factory.WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == user.Id && t.Reason == WalletTransactionReason.TopUp))).Should().Be(1);
    }

    [Fact]
    public async Task TwoDifferentTransfersAtOnce_CreditOnce_AndKeepBothRecords()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _factory.CreateClient().PayAsync(order.Code, 19_000)));

        (await GemsAsync(user)).Should().Be(order.Gems);
        var events = await _factory.WithDbAsync(db => db.PaymentEvents.AsNoTracking().Where(e => e.Content == order.Code).ToListAsync());
        events.Should().HaveCount(6);
        events.Count(e => e.Outcome == PaymentEventOutcome.Credited).Should().Be(1);
        events.Count(e => e.Outcome == PaymentEventOutcome.DuplicatePayment).Should().Be(5);
        (await _factory.WithDbAsync(db => db.PaymentOrders.Where(o => o.Id == order.Id).Select(o => o.ReceivedVnd).SingleAsync())).Should().Be(6 * 19_000);
    }

    [Fact]
    public async Task BadSignatures_AreRejected_AndLeaveNoTrace()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        string payload = SepaySimulator.Payload(SepaySimulator.NewId(), order.Code, 19_000);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string valid = PaymentRules.Sign(Encoding.UTF8.GetBytes(payload), now, PaymentApiFactory.Secret);

        (await _sepay.SendAsync(payload, secret: "khoa_sai_khoa_sai_khoa_sai")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _sepay.SendAsync(payload, signature: "")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _sepay.SendAsync(payload, timestamp: now - 301)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _sepay.SendAsync(payload, timestamp: now + 400)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _sepay.SendAsync(payload.Replace("19000", "99000"), timestamp: now, signature: valid)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Pending);
        (await _factory.WithDbAsync(db => db.PaymentEvents.AnyAsync(e => e.Content == order.Code))).Should().BeFalse();
    }

    [Fact]
    public async Task OutgoingAndForeignAccountTransfers_AreIgnored_AndBalanceIsNeverStored()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        (await _sepay.SendAsync(SepaySimulator.Payload(SepaySimulator.NewId(), order.Code, 19_000, type: "out"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _sepay.SendAsync(SepaySimulator.Payload(SepaySimulator.NewId(), order.Code, 19_000, account: "999888777"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _sepay.SendAsync("{\"id\":1}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Pending);

        typeof(PaymentEvent).GetProperties().Select(p => p.Name).Should().NotContain(n => n.Contains("Accumulated") || n.Contains("Balance"));
    }

    [Fact]
    public async Task SomeoneElsesOrder_LooksLikeItDoesNotExist()
    {
        var owner = await _factory.CreateAccountAsync();
        var stranger = await _factory.CreateAccountAsync();
        var order = await OrderAsync(owner);

        (await stranger.Client.GetAsync($"/api/payments/orders/{order.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.PostAsync($"/api/payments/orders/{order.Id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.GetFromJsonAsync<List<PaymentOrderDto>>("/api/payments/orders"))!.Should().BeEmpty();
        (await _factory.CreateClient().GetAsync("/api/payments/packages")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PriceSentByTheApp_IsIgnored_AndOldOrdersKeepTheirPrice()
    {
        var user = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        (await admin.Client.PostAsJsonAsync("/api/admin/payments/packages",
            new AdminPaymentsController.SavePackageRequest($"t{Guid.NewGuid():N}"[..20], "Gói đổi giá", 30_000, 150, 50, true, true))).EnsureSuccessStatusCode();
        var package = (await admin.Client.GetFromJsonAsync<List<AdminPaymentsController.AdminPackage>>("/api/admin/payments/packages"))!.Single(p => p.Name == "Gói đổi giá");

        var response = await admin.Client.PostAsJsonAsync("/api/payments/orders",
            new { packageId = package.Id, idempotencyKey = Guid.NewGuid().ToString("N"), amountVnd = 1, priceVnd = 1, gems = 99999 });
        var order = (await response.Content.ReadFromJsonAsync<PaymentOrderDto>())!;
        order.AmountVnd.Should().Be(30_000);
        order.Gems.Should().Be(150);

        (await admin.Client.PutAsJsonAsync($"/api/admin/payments/packages/{package.Id}",
            new AdminPaymentsController.SavePackageRequest(package.Code, package.Name, 60_000, 10, 50, false, true))).EnsureSuccessStatusCode();
        await _sepay.PayAsync(order.Code, 30_000);
        (await StateAsync(admin, order)).Should().Match<PaymentOrderDto>(o => o.Status == PaymentOrderStatus.Paid && o.Gems == 150);
        (await user.Client.GetAsync("/api/admin/payments/packages")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RepeatedCreate_ReturnsTheSameOrder_AndOnlyThreeCanWait()
    {
        var user = await _factory.CreateAccountAsync();
        string key = Guid.NewGuid().ToString("N");
        var same = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => OrderAsync(user, key: key)));
        same.Select(o => o.Id).Distinct().Should().ContainSingle();

        var packageId = (await user.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Packages[0].Id;
        var burst = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            user.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(packageId, Guid.NewGuid().ToString("N")))));
        burst.Count(r => r.IsSuccessStatusCode).Should().Be(2);
        burst.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(4);
    }

    [Fact]
    public async Task Under16_CannotTopUp()
    {
        var kid = await _factory.CreateAccountAsync();
        var packageId = (await kid.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Packages[0].Id;
        await _factory.WithDbAsync(async db =>
        {
            await db.UserPrivacyCompliances.Where(c => c.UserId == kid.Id).ExecuteDeleteAsync();
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = kid.Id, BirthYear = DateTime.UtcNow.Year - 12 });
            return await db.SaveChangesAsync();
        });

        (await kid.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Should().Match<TopUpCatalogDto>(c => c.AgeRestricted && c.Packages.Count == 0);
        (await kid.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(packageId, "tre-em-thu-nap")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CheckButton_FindsAMissedTransfer_AndTheLateWebhookAddsNothing()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        int id = SepaySimulator.NewId();
        var at = DateTime.UtcNow;

        // Bấm "Tôi đã chuyển" khi chưa có tiền: không được cộng gì
        (await user.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null)).EnsureSuccessStatusCode();
        (await GemsAsync(user)).Should().Be(0);
        int calls = _factory.Sepay.Calls;
        await user.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null);
        _factory.Sepay.Calls.Should().Be(calls, "bấm liên tục chỉ hỏi SePay một lần mỗi 15 giây");

        // API v2 đặt mã khác hẳn webhook cho cùng một khoản tiền
        _factory.Sepay.Rows.Add(new IncomingTransfer($"v2:{Guid.NewGuid()}", PaymentEventSource.Reconciliation, "MBBank", at, 19_000, null, order.Code, $"FT{id}"));
        await _factory.WithDbAsync(db => db.PaymentOrders.Where(o => o.Id == order.Id).ExecuteUpdateAsync(s => s.SetProperty(o => o.LastCheckedAtUtc, (DateTime?)null)));
        var found = await (await user.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null)).Content.ReadFromJsonAsync<PaymentOrderDto>();
        found!.Status.Should().Be(PaymentOrderStatus.Paid);

        (await _sepay.SendAsync(SepaySimulator.Payload(id, order.Code, 19_000, at: at))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GemsAsync(user)).Should().Be(order.Gems);
        (await _factory.WithDbAsync(db => db.PaymentEvents.CountAsync(e => e.Content == order.Code))).Should().Be(1);
    }

    [Fact]
    public async Task DatabaseFailsHalfway_NothingIsKept_AndTheRetrySucceeds()
    {
        var user = await _factory.CreateAccountAsync();
        var order = await OrderAsync(user);
        string payload = SepaySimulator.Payload(SepaySimulator.NewId(), order.Code, 19_000);

        // Hỏng ngay sau khi đã cộng ví mà chưa chốt giao dịch: chỗ dễ mất tiền hoặc cộng lặp nhất
        using (var broken = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IEconomyService>();
            s.AddScoped<IEconomyService>(p => new BrokenEconomy(ActivatorUtilities.CreateInstance<VinaFlash.Infrastructure.Server.Services.EconomyService>(p)));
        })))
        {
            (await broken.CreateClient().SendAsync(payload)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        }

        (await _factory.WithDbAsync(db => db.PaymentEvents.AnyAsync(e => e.Content == order.Code))).Should().BeFalse();
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Pending);
        (await GemsAsync(user)).Should().Be(0);

        (await _sepay.SendAsync(payload)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GemsAsync(user)).Should().Be(order.Gems);
    }

    [Fact]
    public async Task Refund_TakesBackOnlyWhatIsLeft_AndCannotRunTwice()
    {
        var user = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        var order = await OrderAsync(user);
        await _sepay.PayAsync(order.Code, 19_000);
        (await admin.Client.PostAsJsonAsync("/api/admin/economy/adjust", new { userId = user.Id, currency = CurrencyType.Gem, deltaAmount = -30, reason = "giả lập đã tiêu" })).EnsureSuccessStatusCode();

        var refund = new { reason = "khách xin hoàn", revokeGems = true };
        var response = await admin.Client.PostAsJsonAsync($"/api/admin/payments/orders/{order.Id}/refund", refund);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gemsRevoked").GetInt32().Should().Be(order.Gems - 30);
        (await GemsAsync(user)).Should().Be(0);
        (await StateAsync(user, order)).Status.Should().Be(PaymentOrderStatus.Refunded);
        (await admin.Client.PostAsJsonAsync($"/api/admin/payments/orders/{order.Id}/refund", refund)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Tiền vào thêm cho đơn đã hoàn: không cộng
        await _sepay.PayAsync(order.Code, 19_000);
        (await GemsAsync(user)).Should().Be(0);

        var detail = (await admin.Client.GetFromJsonAsync<AdminPaymentsController.AdminOrderDetail>($"/api/admin/payments/orders/{order.Id}"))!;
        detail.Timeline.Should().HaveCountGreaterThan(3);
        (await _factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.Action == "PAYMENT_ORDER_REFUND" && a.EntityId == order.Id.ToString()))).Should().BeTrue();
    }

    [Fact]
    public async Task AdminScreens_Work_AndReceiptsAreRetriedAfterQuotaReturns()
    {
        var user = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        var order = await OrderAsync(user, 49_000);
        _factory.Mail.OutOfQuota = true;
        try
        {
            await _sepay.PayAsync(order.Code, 49_000);
        }
        finally
        {
            _factory.Mail.OutOfQuota = false;
        }

        (await GemsAsync(user)).Should().Be(order.Gems, "thư không gửi được thì tiền vẫn phải vào ví");
        (await admin.Client.PostAsync("/api/admin/payments/reconcile", null)).EnsureSuccessStatusCode();
        _factory.Mail.Subjects.Should().Contain(s => s.Contains(order.Code));

        var overview = (await admin.Client.GetFromJsonAsync<AdminPaymentsController.PaymentOverview>("/api/admin/payments/overview"))!;
        overview.Today.AmountVnd.Should().BeGreaterThanOrEqualTo(49_000);
        overview.ConfigProblems.Should().BeEmpty();
        overview.LastReconcile.Should().NotBeNull();

        var byEmail = (await admin.Client.GetFromJsonAsync<AdminPaymentsController.AdminOrderPage>($"/api/admin/payments/orders?search={Uri.EscapeDataString(user.Email)}"))!;
        byEmail.Items.Should().ContainSingle(o => o.Code == order.Code);
        string csv = await admin.Client.GetStringAsync($"/api/admin/payments/orders.csv?search={order.Code}");
        csv.Should().Contain(order.Code).And.Contain("49000");
    }

    [Fact]
    public async Task ReturnPage_OnlyPointsBackToTheApp()
    {
        var response = await _factory.CreateClient().GetAsync($"/payment/return/{Guid.NewGuid():N}");
        (await response.Content.ReadAsStringAsync()).Should().Contain("vinaflash://payment?order=");
        (await _factory.CreateClient().GetAsync("/payment/return/<script>")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed class BrokenEconomy(IEconomyService inner) : IEconomyService
    {
        public async Task<VinaFlash.Application.Common.Result<WalletTransactionDto>> CreditAsync(Guid userId, CurrencyType currency, int amount, WalletTransactionReason reason,
            string idempotencyKey, string? referenceId = null, string? note = null, bool enforceDailyCoinCap = true, CancellationToken ct = default)
        {
            await inner.CreditAsync(userId, currency, amount, reason, idempotencyKey, referenceId, note, enforceDailyCoinCap, ct);
            throw new InvalidOperationException("database đứt giữa chừng");
        }

        public Task<VinaFlash.Application.Common.Result<WalletTransactionDto>> DebitAsync(Guid userId, CurrencyType currency, int amount, WalletTransactionReason reason,
            string idempotencyKey, string? referenceId = null, string? note = null, CancellationToken ct = default) =>
            inner.DebitAsync(userId, currency, amount, reason, idempotencyKey, referenceId, note, ct);
        public Task<WalletDto> GetWalletAsync(Guid userId, CancellationToken ct = default) => inner.GetWalletAsync(userId, ct);
        public Task<IReadOnlyList<WalletTransactionDto>> GetRecentTransactionsAsync(Guid userId, int limit = 30, CancellationToken ct = default) => inner.GetRecentTransactionsAsync(userId, limit, ct);
        public Task<IReadOnlyList<ShopItemDto>> GetShopCatalogAsync(Guid userId, CancellationToken ct = default) => inner.GetShopCatalogAsync(userId, ct);
        public Task<IReadOnlyList<InventoryItemDto>> GetInventoryAsync(Guid userId, CancellationToken ct = default) => inner.GetInventoryAsync(userId, ct);
        public Task<VinaFlash.Application.Common.Result<PurchaseShopItemResponse>> PurchaseShopItemAsync(Guid userId, PurchaseShopItemRequest request, CancellationToken ct = default) =>
            inner.PurchaseShopItemAsync(userId, request, ct);
        public Task<EconomyFormulaSettings> GetFormulaSettingsAsync(CancellationToken ct = default) => inner.GetFormulaSettingsAsync(ct);
        public Task<int> GetStreakFreezeCountAsync(Guid userId, CancellationToken ct = default) => inner.GetStreakFreezeCountAsync(userId, ct);
        public Task<bool> TryConsumeStreakFreezeAsync(Guid userId, CancellationToken ct = default) => inner.TryConsumeStreakFreezeAsync(userId, ct);
    }
}

public sealed class PaymentSwitchTests : IClassFixture<PaymentClosedApiFactory>, IClassFixture<PaymentNoSecretApiFactory>, IClassFixture<VinaFlashApiFactory>
{
    private readonly PaymentClosedApiFactory _closed;
    private readonly PaymentNoSecretApiFactory _noSecret;
    private readonly VinaFlashApiFactory _default;

    public PaymentSwitchTests(PaymentClosedApiFactory closed, PaymentNoSecretApiFactory noSecret, VinaFlashApiFactory plain) =>
        (_closed, _noSecret, _default) = (closed, noSecret, plain);

    [Fact]
    public async Task ByDefault_TopUpIsOff()
    {
        var user = await _default.CreateAccountAsync();
        (await user.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Enabled.Should().BeFalse();
        (await user.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(Guid.NewGuid(), "mac-dinh-tat")))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task SwitchedOff_NoNewOrders_ButWaitingOrdersAreStillCredited()
    {
        var user = await _closed.CreateAccountAsync();
        string code = PaymentRules.NewCode();
        await _closed.WithDbAsync(async db =>
        {
            db.PaymentOrders.Add(new PaymentOrder
            {
                Code = code, UserId = user.Id, PackageName = "Túi nhỏ", AmountVnd = 19_000, Gems = 100,
                IdempotencyKey = "truoc-khi-tat", ExpiresAtUtc = DateTime.UtcNow.AddMinutes(5)
            });
            return await db.SaveChangesAsync();
        });

        (await user.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Enabled.Should().BeFalse();
        await _closed.CreateClient().PayAsync(code, 19_000);
        (await user.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Gems.Should().Be(100);
    }

    [Fact]
    public async Task MissingSecret_RejectsEveryWebhook_EvenOneSignedWithAnEmptyKey()
    {
        var response = await _noSecret.CreateClient().SendAsync(SepaySimulator.Payload(1, "VFAAAAAAAAAA", 19_000), secret: "");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
