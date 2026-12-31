using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Extensions;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresUnrestrictedBehaviorAttribute(RestrictedBehavior behavior) : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public RestrictedBehavior Behavior => behavior;
    public int Order => -100;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (await CheckAsync(context.HttpContext, behavior) is { } error)
        {
            context.Result = error;
            return;
        }
        await next();
    }

    public static async Task<ObjectResult?> CheckAsync(HttpContext http, RestrictedBehavior behavior)
    {
        if (http.User.Identity?.IsAuthenticated != true) return null;
        if (!await http.RequestServices.GetRequiredService<UserRestrictionService>()
            .IsRestrictedAsync(http.User.GetUserId(), behavior, http.RequestAborted)) return null;
        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = UserRestrictionService.ErrorCode,
            Detail = UserRestrictionService.Message
        }) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
