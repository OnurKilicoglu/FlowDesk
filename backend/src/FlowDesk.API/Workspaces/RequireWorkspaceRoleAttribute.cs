using FlowDesk.Application.Common;
using FlowDesk.Application.Workspaces;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FlowDesk.API.Workspaces;

/// <summary>
/// Resolves the tenant from the <c>workspaceId</c> route value, verifies membership and
/// enforces a minimum role before the action runs. An endpoint that forgets this attribute
/// has no tenant and therefore sees no tenant data.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireWorkspaceRoleAttribute(WorkspaceRole minimum) : Attribute, IAsyncAuthorizationFilter
{
    public const string RouteKey = "workspaceId";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.GetRouteValue(RouteKey)?.ToString(), out var workspaceId))
            throw new InvalidOperationException($"The route needs a '{RouteKey}' parameter.");

        await http.RequestServices.GetRequiredService<WorkspaceService>().EnterAsync(workspaceId, http.RequestAborted);
        if (http.RequestServices.GetRequiredService<ITenantContext>().RequireRole() < minimum)
            throw new ForbiddenException("forbidden", "Your role does not allow this.");
    }
}
