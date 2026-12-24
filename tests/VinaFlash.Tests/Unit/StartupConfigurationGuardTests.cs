using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using VinaFlash.Api.Startup;

namespace VinaFlash.Tests.Unit;

public sealed class StartupConfigurationGuardTests
{
    private const string GoodConnection = "Host=db;Database=vf;Username=u;Password=p";
    private const string GoodSecret = "k9f3Zq7LmX2vB8nR4tYw6HsD1cGe5JpA";

    private static IReadOnlyList<string> Check(string? connection, string? jwt, bool production = true, string? job = null) =>
        StartupConfigurationGuard.FindErrors(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection,
            ["Jwt:SecretKey"] = jwt,
            ["Jobs:Secret"] = job
        }).Build(), production);

    [Fact]
    public void ValidConfiguration_HasNoErrors() => Check(GoodConnection, GoodSecret).Should().BeEmpty();

    [Theory]
    [InlineData(null, GoodSecret, "ConnectionStrings__DefaultConnection")]
    [InlineData("Host=x;Password=CHANGE_ME_IN_USER_SECRETS", GoodSecret, "ConnectionStrings__DefaultConnection")]
    [InlineData(GoodConnection, null, "Jwt__SecretKey")]
    [InlineData(GoodConnection, "quá-ngắn", "Jwt__SecretKey")]
    [InlineData(GoodConnection, "REPLACE_WITH_RANDOM_SECRET_AT_LEAST_32_CHARS", "Jwt__SecretKey")]
    public void MissingOrSampleValue_IsReportedByVariableName(string? connection, string? jwt, string variable) =>
        Check(connection, jwt).Should().ContainSingle().Which.Should().Contain(variable);

    [Fact]
    public void SampleJwtSecret_IsAllowedOnDeveloperMachine() =>
        Check(GoodConnection, "ChangeThis_DevSecretKey_AtLeast32CharactersLong!", production: false).Should().BeEmpty();

    [Fact]
    public void ShortJobSecret_IsRejected() =>
        Check(GoodConnection, GoodSecret, job: "ngan").Should().ContainSingle().Which.Should().Contain("Jobs__Secret");

    [Fact]
    public void Errors_NeverContainTheSecretItself() =>
        Check(GoodConnection, "bi-mat-ngan").Should().ContainSingle().Which.Should().NotContain("bi-mat-ngan");

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    public void IpKey_GroupsIpv6BySubnet(string first, string second, bool same) =>
        (Key(first) == Key(second)).Should().Be(same);

    private static string Key(string ip)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return RateLimitingSetup.GetIpKey(http);
    }
}
