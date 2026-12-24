using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Gửi thư qua HTTP API của Brevo (Render gói miễn phí chặn SMTP). Không ghi log địa chỉ hay nội dung.</summary>
public sealed class BrevoEmailSender : IEmailSender
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly IConfiguration _configuration;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(IConfiguration configuration, ILogger<BrevoEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    private string? ApiKey => _configuration["Email:BrevoApiKey"]?.Trim();
    private string? From => _configuration["Email:FromAddress"]?.Trim();

    public bool IsConfigured => !string.IsNullOrEmpty(ApiKey) && !string.IsNullOrEmpty(From);

    public async Task<bool> SendAsync(string toEmail, string subject, string textBody, CancellationToken ct = default)
    {
        if (!IsConfigured) return false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            request.Headers.Add("api-key", ApiKey);
            request.Content = JsonContent.Create(new
            {
                sender = new { email = From, name = _configuration["Email:FromName"] ?? "VinaFlash" },
                to = new[] { new { email = toEmail } },
                subject,
                textContent = textBody
            });
            using var response = await Http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) _logger.LogWarning("Brevo từ chối gửi thư: HTTP {Status}.", (int)response.StatusCode);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không gửi được thư.");
            return false;
        }
    }
}
