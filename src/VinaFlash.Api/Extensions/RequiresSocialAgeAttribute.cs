using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Extensions;

/// <summary>
/// Chặn tài khoản dưới 16 tuổi gọi endpoint xã hội hoặc gia sư AI (403 kèm lời giải thích để app hiện thẳng cho người dùng).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresSocialAgeAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var guard = http.RequestServices.GetRequiredService<IAgeGuard>();
        if (await guard.IsRestrictedAsync(http.User.GetUserId(), http.RequestAborted))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = AgeGuard.ErrorCode,
                Detail = AgeGuard.Message
            })
            { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }

        await next();
    }
}
