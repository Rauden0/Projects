using BusinessLayer.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BookHub.Extension;

/// <summary>Lets through only administrators, recognised by the user token in the X-JWT header.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class AdminOnlyAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var caller = await context.HttpContext.RequestServices.GetRequiredService<ICurrentUserService>().GetAsync();
        if (caller is null)
            context.Result = new UnauthorizedObjectResult("A valid X-JWT header is required.");
        else if (!IsAllowed(caller, context))
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }

    protected virtual bool IsAllowed(CurrentUser caller, AuthorizationFilterContext context) => caller.IsAdmin;
}

/// <summary>Lets through administrators and the user whose id is in the route.</summary>
public class SelfOrAdminAttribute : AdminOnlyAttribute
{
    protected override bool IsAllowed(CurrentUser caller, AuthorizationFilterContext context) =>
        int.TryParse(context.RouteData.Values["id"]?.ToString(), out var id) && caller.CanAccess(id);
}
