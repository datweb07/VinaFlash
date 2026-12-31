using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VinaFlash.Application.Common;
using VinaFlash.Application.Diagnostics;
using VinaFlash.Infrastructure.Server.Services;
using VinaFlash.Infrastructure.Server.Storage;

namespace VinaFlash.Tests.Unit;

public sealed class OptionalServicesTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value)).Build();

    private sealed class Stub(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Sent { get; private set; }
        public Uri? Url { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri;
            Sent = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    [Fact]
    public void Cloudinary_SignsLikeTheirDocumentation() =>
        // Ví dụ có sẵn trong tài liệu của Cloudinary
        CloudinaryStorageService.Sign([new("timestamp", "1315060510")], "abcd").Should().Be("a21ad0f63beb4de2e5575204b79ab90bffb02c10");

    [Fact]
    public async Task Cloudinary_Uploads_WithoutLeakingTheSecret()
    {
        var stub = new Stub("""{"secure_url":"https://res.cloudinary.com/demo/image/upload/v1/media/a.png"}""");
        var service = new CloudinaryStorageService(new HttpClient(stub), Options.Create(new CloudinaryOptions { CloudName = "demo", ApiKey = "key123", ApiSecret = "secret-value" }));

        string url = await service.UploadAsync("media/a.png", "image/png", new MemoryStream([1, 2, 3]), CancellationToken.None);

        url.Should().Be("https://res.cloudinary.com/demo/image/upload/f_auto,q_auto,c_limit,w_1200/v1/media/a.png");
        stub.Url!.AbsolutePath.Should().Be("/v1_1/demo/image/upload");
        stub.Sent.Should().Contain("key123").And.Contain("signature").And.NotContain("secret-value");
    }

    [Fact]
    public void MediaProvider_PicksWhatIsConfigured()
    {
        (string, string)[] cloudinary = [("Cloudinary:CloudName", "a"), ("Cloudinary:ApiKey", "b"), ("Cloudinary:ApiSecret", "c")];
        (string, string)[] r2 = [("R2:AccountId", "a"), ("R2:AccessKeyId", "b"), ("R2:SecretAccessKey", "c"), ("R2:BucketName", "d")];

        MediaProvider.UsesCloudinary(Config()).Should().BeFalse();
        MediaProvider.UsesCloudinary(Config(cloudinary)).Should().BeTrue();
        MediaProvider.UsesCloudinary(Config([.. cloudinary, .. r2])).Should().BeFalse("R2 được ưu tiên khi không chọn");
        MediaProvider.UsesCloudinary(Config([.. cloudinary, .. r2, ("Media:Provider", "cloudinary")])).Should().BeTrue();
        MediaProvider.UsesCloudinary(Config([.. cloudinary, ("Media:Provider", "R2")])).Should().BeFalse();
    }

    [Fact]
    public async Task Turnstile_IsOffWithoutAKey_AndStrictWithOne()
    {
        TurnstileHumanCheck Check(string? secret, string body) =>
            new(new HttpClient(new Stub(body)), secret is null ? Config() : Config(("Turnstile:SecretKey", secret)), NullLogger<TurnstileHumanCheck>.Instance);

        (await Check(null, "").PassesAsync(null)).Should().BeTrue();
        (await Check("k", """{"success":true}""").PassesAsync("token")).Should().BeTrue();
        (await Check("k", """{"success":true}""").PassesAsync("")).Should().BeFalse();
        (await Check("k", """{"success":false,"error-codes":["timeout-or-duplicate"]}""").PassesAsync("token")).Should().BeFalse();
        (await Check("k", "<html>").PassesAsync("token")).Should().BeFalse("không xác nhận được thì không cho qua");
    }

    [Fact]
    public void ErrorReports_CarryNoPersonalData()
    {
        var reporter = new ErrorReporter("https://abc@o1.ingest.sentry.io/42", "app@1", "test", "api");
        var error = new InvalidOperationException("Key (Email)=(lan@example.com) 'I go to bed' token eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9 tài khoản 0123456789 ở C:\\Users\\Lan Nguyễn\\AppData\\Local\\vinaflash.db3");

        string envelope = reporter.Describe(error, "GET /api/users/{id}");

        reporter.IsConfigured.Should().BeTrue();
        envelope.Should().NotContain("lan@example.com").And.NotContain("go to bed").And.NotContain("eyJhbGci").And.NotContain("0123456789").And.NotContain("Lan Nguy").And.NotContain("Users");
        envelope.TrimEnd('\n').Split('\n').Should().HaveCount(3).And.OnlyContain(line => System.Text.Json.Nodes.JsonNode.Parse(line) != null);
    }

    [Fact]
    public async Task ErrorReports_MayGoToAReceiverOnThisMachine()
    {
        using var listener = new System.Net.HttpListener();
        listener.Prefixes.Add("http://localhost:18977/");
        listener.Start();
        var reporter = new ErrorReporter("http://abc@localhost:18977/42", "app@1", "test", "windows");
        var arrived = listener.GetContextAsync();
        var sending = reporter.SendAsync(reporter.Describe(new InvalidOperationException("hỏng"), "domain"));

        // Chỉ xét báo cáo có tới đúng nơi: máy đang bận thì bên gửi có thể thôi chờ trước khi được trả lời
        var request = await arrived.WaitAsync(TimeSpan.FromSeconds(30));
        request.Request.Url!.AbsolutePath.Should().Be("/api/42/envelope/");
        request.Response.Close();
        await sending;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("không phải địa chỉ")]
    [InlineData("http://abc@o1.ingest.sentry.io/42")]
    public async Task ErrorReports_AreOff_WithoutAValidAddress(string? dsn)
    {
        var reporter = new ErrorReporter(dsn, "app@1", "test", "api");
        reporter.IsConfigured.Should().BeFalse();
        (await reporter.SendAsync("x")).Should().BeFalse();
    }

    [Theory]
    [InlineData("v1.10.0", "1.9.3", true)]
    [InlineData("1.2.0", "1.2", false)]
    [InlineData("1.2.0", "1.2.0", false)]
    [InlineData("1.1.9", "1.2.0", false)]
    [InlineData("2", "1.9.9", true)]
    [InlineData("1.3.0-beta", "1.2.0", false)]
    [InlineData(null, "1.2.0", false)]
    [InlineData("", "1.2.0", false)]
    public void NewVersion_ComparesNumbers(string? candidate, string current, bool newer) => AppVersion.IsNewer(candidate, current).Should().Be(newer);

    [Fact]
    public void BlankVariables_KeepTheDefaults()
    {
        // Render và tệp .env mẫu để trống biến tùy chọn: chuỗi rỗng không được xóa mất giá trị mặc định
        Config(("AiTutor:Model", "")).GetSection("AiTutor").Get<AiTutorOptions>()!.Model.Should().Be("gemini-3.6-flash");
        Config(("Sepay:ApiUrl", " ")).GetSection("Sepay").Get<VinaFlash.Infrastructure.Server.Payments.SepayOptions>()!.ApiUrl.Should().StartWith("https://userapi.sepay.vn");
    }

    [Fact]
    public void Catalog_ReportsNamesOnly()
    {
        var payment = ServiceCatalog.Optional.Single(s => s.Key == "payment");
        ServiceCatalog.Missing(payment, Config(("Payment:Enabled", "false"), ("Payment:BankBin", "970422"))).Should().Contain("Payment__Enabled").And.NotContain("Payment__BankBin");
        ServiceCatalog.Optional.Should().OnlyContain(s => ServiceCatalog.Missing(s, Config()).Count == s.Variables.Length);
    }
}

/// <summary>Biến môi trường trong code, tệp mẫu, render.yaml, workflow và tài liệu phải cùng một danh sách.</summary>
public sealed partial class EnvironmentDocumentationTests
{
    // Không phải cấu hình của dự án: nền tảng tự đặt, hoặc chỉ dùng khi chạy test, thử hiệu ứng ở máy
    private static readonly string[] NotOurs = ["NODE_ENV", "RENDER", "GITHUB_TOKEN"];

    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "VinaFlash.sln"))) dir = dir.Parent;
        return dir.FullName;
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path]));

    private static IEnumerable<string> Files(string folder, params string[] extensions) =>
        Directory.EnumerateFiles(Path.Combine(Root, folder), "*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f)) && !f.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin" or "node_modules" or ".next" or "Migrations"));

    /// <summary>Mỗi biến có một tiêu đề riêng trong tài liệu: ### `TEN_BIEN`</summary>
    private static HashSet<string> Documented() =>
        DocumentedName().Matches(Read("docs", "BIEN_MOI_TRUONG.md")).SelectMany(m => QuotedName().Matches(m.Value)).Select(m => m.Groups[1].Value).ToHashSet();

    private static HashSet<string> Used()
    {
        var names = new HashSet<string>();
        foreach (var file in Files("src/VinaFlash.Api", ".cs").Concat(Files("src/VinaFlash.Infrastructure.Server", ".cs")))
        {
            string code = File.ReadAllText(file);
            foreach (Match m in ConfigurationKey().Matches(code)) names.Add(m.Groups[1].Value.Replace(":", "__"));
            foreach (Match m in EnvironmentName().Matches(code)) names.Add(m.Groups[1].Value);
        }
        foreach (var file in Files("web/admin/src", ".ts", ".tsx"))
            foreach (Match m in WebVariable().Matches(File.ReadAllText(file))) names.Add(m.Groups[1].Value);
        foreach (var file in Files(".github/workflows", ".yml"))
            foreach (Match m in WorkflowVariable().Matches(File.ReadAllText(file))) names.Add(m.Groups[1].Value);
        foreach (Match m in RenderVariable().Matches(Read("render.yaml"))) names.Add(m.Groups[1].Value);
        foreach (Match m in SampleVariable().Matches(Read(".env.example") + "\n" + Read("web", "admin", ".env.example"))) names.Add(m.Groups[1].Value);
        names.ExceptWith(NotOurs);
        return names.Select(n => n == "Cors__AllowedOrigins" || n.StartsWith("Cors__AllowedOrigins__", StringComparison.Ordinal) ? "Cors__AllowedOrigins__0" : n).ToHashSet();
    }

    [Fact]
    public void EveryVariable_IsDocumented() => Used().Except(Documented()).Should().BeEmpty("mỗi biến cần một mục trong docs/BIEN_MOI_TRUONG.md");

    [Fact]
    public void EveryDocumentedVariable_IsStillUsed() => Documented().Except(Used()).Should().BeEmpty("biến không còn ai đọc thì bỏ khỏi tài liệu");

    [Fact]
    public void RenderBlueprint_ListsEveryServerVariableInTheSample()
    {
        string render = Read("render.yaml");
        SampleVariable().Matches(Read(".env.example")).Select(m => m.Groups[1].Value).Where(n => n.Contains("__") && n != "Cors__AllowedOrigins__1")
            .Where(n => !render.Contains($"key: {n}\n") && !render.Contains($"key: {n}\r\n")).Should().BeEmpty();
    }

    [GeneratedRegex(@"^### .+$", RegexOptions.Multiline)]
    private static partial Regex DocumentedName();

    [GeneratedRegex(@"`([A-Za-z][A-Za-z0-9_]+)`")]
    private static partial Regex QuotedName();

    [GeneratedRegex("\"((?:Cloudinary|Cors|Database|Email|Fcm|ForwardedHeaders|Google|Jobs|Jwt|Media|Sentry|Swagger|Turnstile|Web|Payment|Sepay|R2|AiTutor):[A-Za-z0-9]+)\"")]
    private static partial Regex ConfigurationKey();

    [GeneratedRegex(@"\b((?:Payment|Sepay|R2|Cloudinary|Jwt|Jobs|Email|Fcm|Google|Turnstile|Sentry|AiTutor|Web|ConnectionStrings)__[A-Za-z0-9]+)\b")]
    private static partial Regex EnvironmentName();

    [GeneratedRegex(@"process\.env\.([A-Z_]+)")]
    private static partial Regex WebVariable();

    [GeneratedRegex(@"(?:secrets|vars)\.([A-Z0-9_]+)")]
    private static partial Regex WorkflowVariable();

    [GeneratedRegex(@"key: ([A-Za-z0-9_]+)")]
    private static partial Regex RenderVariable();

    [GeneratedRegex(@"^([A-Za-z][A-Za-z0-9_]+)=", RegexOptions.Multiline)]
    private static partial Regex SampleVariable();
}
