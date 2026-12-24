using Microsoft.AspNetCore.Authorization;

namespace ShiftSwap.Api.Auth;

public sealed class ManagerRequirement : IAuthorizationRequirement
{
    public const string Policy = "Manager";
}

public sealed class ManagerRequirementHandler(CurrentEmployee current, IHttpContextAccessor http)
    : AuthorizationHandler<ManagerRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ManagerRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true) return;
        if ((await current.GetAsync(http.HttpContext!.RequestAborted)).IsManager)
            context.Succeed(requirement);
    }
}
