using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Application.Diagnostics;

namespace VinaFlash.Api.Middleware;

/// <summary>
/// Xử lý ngoại lệ toàn cục theo chuẩn IExceptionHandler + RFC 7807 ProblemDetails.
/// Không bao giờ lộ stack trace ở môi trường Production và luôn đính kèm TraceId để tra cứu log.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;
    private readonly ErrorReporter _errors;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment environment,
        ErrorReporter errors)
    {
        _logger = logger;
        _environment = environment;
        _errors = errors;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "CONCURRENT_UPDATE"),
            Microsoft.EntityFrameworkCore.DbUpdateException e when e.Entries.Any(entry => entry.Entity is VinaFlash.Domain.Entities.UserInventoryItem) &&
                (e.InnerException is Npgsql.PostgresException { SqlState: "23505" } ||
                 e.InnerException?.Message.Contains("UNIQUE constraint failed: user_inventory_items.", StringComparison.Ordinal) == true)
                => (StatusCodes.Status409Conflict, "CONCURRENT_UPDATE"),
            Microsoft.EntityFrameworkCore.DbUpdateException e when e.Entries.Any(entry => entry.Entity is VinaFlash.Domain.Entities.UserAvatar or VinaFlash.Domain.Entities.UserProfileCustomization) &&
                (e.InnerException is Npgsql.PostgresException { SqlState: "23505" } ||
                 e.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true)
                => (StatusCodes.Status409Conflict, "CONCURRENT_UPDATE"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ArgumentOutOfRangeException or ArgumentException => (StatusCodes.Status400BadRequest, "Bad Request"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            OperationCanceledException => (499, "Client Closed Request"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };

        if (statusCode >= 500)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path} (TraceId: {TraceId})",
                httpContext.Request.Method,
                httpContext.Request.Path,
                httpContext.TraceIdentifier);

            if (_errors.IsConfigured)
            {
                // Mẫu đường dẫn, không phải đường dẫn thật: mã người dùng hay mã đơn không được lọt ra ngoài
                string route = (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unknown";
                _ = _errors.SendAsync(_errors.Describe(exception, $"{httpContext.Request.Method} {route}"));
            }
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Handled domain/request exception ({StatusCode}) for {Method} {Path}",
                statusCode,
                httpContext.Request.Method,
                httpContext.Request.Path);
        }

        var detail = title == "CONCURRENT_UPDATE"
            ? "Dữ liệu vừa thay đổi. Vui lòng tải lại trước khi thử lại."
            : statusCode >= 500 && !_environment.IsDevelopment()
                ? "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau."
                : exception.Message;

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
