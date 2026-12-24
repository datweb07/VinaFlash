using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace VinaFlash.Tests.Integration;

/// <summary>
/// Chạy API như môi trường thật: có giới hạn tần suất, có kiểm tra cấu hình, đứng sau proxy tin cậy.
/// Header X-Test-Connection-Ip giả lập địa chỉ của kết nối TCP (thứ client không tự khai được).
/// </summary>
public class HardenedApiFactory : VinaFlashApiFactory
{
    public const string ConnectionIpHeader = "X-Test-Connection-Ip";

    protected override string EnvironmentName => "Staging";
    protected virtual bool TrustProxy => true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:TrustProxy"] = TrustProxy.ToString()
        }));
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ConnectionIpFilter>());
    }

    private sealed class ConnectionIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(ConnectionIpHeader, out var ip)
                    ? IPAddress.Parse(ip.ToString())
                    : IPAddress.Parse("10.0.0.5");
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

/// <summary>Không đứng sau proxy: mọi header X-Forwarded-For đều là client tự khai nên phải bỏ qua.</summary>
public sealed class DirectApiFactory : HardenedApiFactory
{
    protected override bool TrustProxy => false;
}
