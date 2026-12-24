using FlowDesk.Application.Common;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FlowDesk.API.Common;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new UnauthorizedException("unauthenticated", "Authentication is required.");
}
