using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Api.Extensions;

/// <summary>
/// Chặn endpoint khi trang Tính năng đang tắt chức năng này với người gọi. Trả 403 chứ không 5xx,
/// vì app thay mọi lỗi 5xx bằng một câu chung và coi là mạng chập chờn.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresFeatureAttribute(string code) : Attribute, IAsyncActionFilter
{
    public string Code => code;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        Guid? userId = http.User.Identity?.IsAuthenticated == true ? http.User.GetUserId() : null;
        if (!await http.RequestServices.GetRequiredService<IFeatureService>().IsOnAsync(code, userId, http.RequestAborted))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = FeatureService.ErrorCode,
                Detail = FeatureService.OffMessage(code)
            })
            { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }

        await next();
    }
}
