using FlowDesk.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Common;

/// <summary>
/// The persistence port. EF Core's DbSet already is a repository and DbContext a unit
/// of work, so no further repository layer is stacked on top.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// The workspace the current request operates on. Null until server-side membership
/// checks have resolved it; tenant data is unreachable while it is null.
/// </summary>
public interface ITenantContext
{
    Guid? WorkspaceId { get; }
}

public interface ICurrentUser
{
    Guid Id { get; }
}
