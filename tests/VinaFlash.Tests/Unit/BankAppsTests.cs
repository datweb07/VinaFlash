using FluentAssertions;
using VinaFlash.Application.Payments;

namespace VinaFlash.Tests.Unit;

public sealed class BankAppsTests
{
    private static IReadOnlyList<BankApp> Bundled()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "VinaFlash.sln"))) dir = dir.Parent;
        return BankApps.Parse(File.ReadAllText(Path.Combine(dir.FullName, "src", "VinaFlash.Mobile", "Resources", "Raw", "bank-apps.json")));
    }

    [Fact]
    public void BundledList_IsUsable()
    {
        var apps = Bundled();
        apps.Should().HaveCountGreaterThan(30).And.OnlyContain(a => a.Logo!.StartsWith("https://"));
        apps.Where(a => a.Autofill).Select(a => a.Id).Should().BeEquivalentTo("icb", "bidv", "ocb", "acb", "mb");
    }

    [Fact]
    public void Search_IgnoresAccents_AndPutsRecentBanksFirst()
    {
        var apps = Bundled();
        BankApps.Search(apps, "ngoai thuong", []).Should().ContainSingle(a => a.Id == "vcb");
        BankApps.Search(apps, "Đầu tư", []).Should().Contain(a => a.Id == "bidv");
        BankApps.Search(apps, null, ["tcb", "vcb"]).Take(3).Select(a => a.Id).Should().Equal("tcb", "vcb", "icb");
        BankApps.Search(apps, "khong co ngan hang nay", []).Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>")]
    [InlineData("{\"apps\":5}")]
    [InlineData("{\"apps\":[{\"appId\":\"\"}]}")]
    public void BrokenLists_AreEmpty_SoTheBundledOneIsUsed(string json) => BankApps.Parse(json).Should().BeEmpty();

    [Fact]
    public void PayLink_EscapesEveryValue()
    {
        var transfer = new PaymentTransferDto("qr", "MB Bank", "mb", "0123456789", "NGUYEN VAN THU", 19_000, "SEVQR VFABC", "https://x.vn/payment/return/1?a=b&c=d");
        BankApps.PayLink("vcb", transfer).Should().Be(
            "https://dl.vietqr.io/pay?app=vcb&ba=0123456789%40mb&am=19000&tn=SEVQR%20VFABC&bn=NGUYEN%20VAN%20THU&url=https%3A%2F%2Fx.vn%2Fpayment%2Freturn%2F1%3Fa%3Db%26c%3Dd");
    }

    [Fact]
    public void Money_ReadsLikeVietnamese() => Vnd.Format(19_000).Should().Be("19.000 đ");
}
