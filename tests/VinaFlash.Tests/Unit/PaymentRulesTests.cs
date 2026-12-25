using System.Text;
using FluentAssertions;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Payments;

namespace VinaFlash.Tests.Unit;

public sealed class PaymentRulesTests
{
    // Hai chuỗi dưới đọc ra từ ảnh QR do trang tạo mã của SePay (vietqr.app) vẽ, với số tài khoản bịa
    [Theory]
    [InlineData("970422", 19_000, "VF7K2M9QXH4T", "00020101021238540010A00000072701240006970422011001234567890208QRIBFTTA53037045405190005802VN62160812VF7K2M9QXH4T6304B547")]
    [InlineData("970415", 49_000, "SEVQR VF7K2M9QXH4T", "00020101021238540010A00000072701240006970415011001234567890208QRIBFTTA53037045405490005802VN62220818SEVQR VF7K2M9QXH4T6304CF32")]
    public void VietQr_IsByteForByteTheSameAsSepaysOwnCode(string bin, long amount, string content, string expected) =>
        VietQr.Build(bin, "0123456789", amount, content).Should().Be(expected);

    [Fact]
    public void Crc_MatchesTheStandardCheckValue() => VietQr.Crc("123456789").Should().Be("29B1");

    [Fact]
    public void OnlyTheDrawnMovesAreAllowed()
    {
        var allowed = new HashSet<(PaymentOrderStatus, PaymentOrderStatus)>
        {
            (PaymentOrderStatus.Pending, PaymentOrderStatus.Paid), (PaymentOrderStatus.Pending, PaymentOrderStatus.Expired),
            (PaymentOrderStatus.Pending, PaymentOrderStatus.Cancelled), (PaymentOrderStatus.Pending, PaymentOrderStatus.Underpaid),
            (PaymentOrderStatus.Pending, PaymentOrderStatus.NeedsReview),
            (PaymentOrderStatus.Expired, PaymentOrderStatus.Paid), (PaymentOrderStatus.Expired, PaymentOrderStatus.Underpaid), (PaymentOrderStatus.Expired, PaymentOrderStatus.NeedsReview),
            (PaymentOrderStatus.Cancelled, PaymentOrderStatus.Paid), (PaymentOrderStatus.Cancelled, PaymentOrderStatus.Underpaid), (PaymentOrderStatus.Cancelled, PaymentOrderStatus.NeedsReview),
            (PaymentOrderStatus.Underpaid, PaymentOrderStatus.Paid), (PaymentOrderStatus.Underpaid, PaymentOrderStatus.NeedsReview), (PaymentOrderStatus.Underpaid, PaymentOrderStatus.Refunded),
            (PaymentOrderStatus.NeedsReview, PaymentOrderStatus.Paid), (PaymentOrderStatus.NeedsReview, PaymentOrderStatus.Refunded), (PaymentOrderStatus.NeedsReview, PaymentOrderStatus.Cancelled),
            (PaymentOrderStatus.Paid, PaymentOrderStatus.Refunded)
        };
        foreach (var from in Enum.GetValues<PaymentOrderStatus>())
        foreach (var to in Enum.GetValues<PaymentOrderStatus>())
        {
            var order = new PaymentOrder { Status = from };
            var move = () => PaymentRules.Move(order, to, DateTime.UtcNow);
            if (allowed.Contains((from, to))) move.Should().NotThrow();
            else move.Should().Throw<InvalidOperationException>($"{from} không được sang {to}");
        }
    }

    [Fact]
    public void Codes_AvoidLookalikes_AndAreFoundInsideMessyText()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => PaymentRules.NewCode()).ToList();
        codes.Should().OnlyHaveUniqueItems().And.OnlyContain(c => c.Length == 12 && c.StartsWith("VF") && c.Substring(2).IndexOfAny("IO01".ToCharArray()) < 0);
        foreach (string code in codes) PaymentRules.FindCodes(null, $"CT DEN:VF{code}GD 123").Should().Contain(code);
        PaymentRules.FindCodes("", "tien an trua", null).Should().BeEmpty();
    }

    [Fact]
    public void SameMoney_HasOneFingerprint_WhicheverWayItIsReported()
    {
        var at = new DateTime(2026, 12, 25, 3, 4, 5, DateTimeKind.Utc);
        PaymentRules.Fingerprint("ft123 ", 19_000, at, "a").Should().Be(PaymentRules.Fingerprint("FT123", 19_000, at.AddSeconds(3), "nội dung khác"));
        PaymentRules.Fingerprint("", 19_000, at, "VF ABC").Should().Be(PaymentRules.Fingerprint(null, 19_000, at, "vf-abc"));
        PaymentRules.Fingerprint("", 19_000, at, "VF ABC").Should().NotBe(PaymentRules.Fingerprint("", 19_000, at.AddSeconds(1), "VF ABC"));
    }

    [Fact]
    public void Signature_FollowsSepaysFormula()
    {
        // Tính độc lập: python -c "import hmac;print(hmac.new(b'secret_for_test_1',b'1700000000.{\"id\":1}','sha256').hexdigest())"
        byte[] body = Encoding.UTF8.GetBytes("{\"id\":1}");
        const string expected = "sha256=1d3282ed1b93fab54041ef27da6d158235de7ca8f1705ff5db613e2872d2bdf1";
        PaymentRules.Sign(body, 1_700_000_000, "secret_for_test_1").Should().Be(expected);
        var now = DateTime.UnixEpoch.AddSeconds(1_700_000_010);
        PaymentRules.IsSignatureValid(body, "1700000000", expected, "secret_for_test_1", now).Should().BeTrue();
        PaymentRules.IsSignatureValid(body, "1700000000", expected, "", now).Should().BeFalse();
        PaymentRules.IsSignatureValid(body, "abc", expected, "secret_for_test_1", now).Should().BeFalse();
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+84", "'+84")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("Túi, nhỏ", "\"Túi, nhỏ\"")]
    [InlineData(null, "")]
    public void CsvCells_CannotBecomeFormulas(string? raw, string expected) => AdminPaymentsController.CsvCell(raw).Should().Be(expected);

    [Fact]
    public void MissingSettings_AreNamed_WithoutLeakingValues()
    {
        var options = new PaymentOptions { Enabled = true, AccountNumber = "12 34 bí mật" };
        options.CanSell.Should().BeFalse();
        string.Join(";", options.Problems()).Should().Contain("Sepay__WebhookSecret").And.Contain("Payment__BankBin").And.NotContain("bí mật");
    }
}
