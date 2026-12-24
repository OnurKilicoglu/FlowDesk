using FlowDesk.Application.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FlowDesk.API.Auth;

/// <summary>
/// CSRF protection for endpoints that read or set the refresh cookie. SameSite=Strict does
/// not stop sibling origins (another subdomain, or another port on localhost), so the
/// browser's own Sec-Fetch-Site header is checked as well; scripts cannot forge it.
/// Requests without it do not come from a current browser and carry no ambient cookie.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RejectCrossOriginAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var headers = context.HttpContext.Request.Headers;
        var site = headers["Sec-Fetch-Site"].ToString();
        if (site is "" or "same-origin" or "none")
            return;

        var allowed = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()
            .GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (!allowed.Contains(headers.Origin.ToString(), StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("cross_origin", "Cross-origin requests are not allowed here.");
    }
}
