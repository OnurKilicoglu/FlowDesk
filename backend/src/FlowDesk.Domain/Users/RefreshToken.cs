using FlowDesk.Domain.Common;

namespace FlowDesk.Domain.Users;

/// <summary>
/// One link in a rotation chain. All tokens descending from the same login share a
/// <see cref="FamilyId"/>, so replaying a used token can revoke the whole session.
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken() { }

    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public static RefreshToken StartFamily(Guid userId, string tokenHash, DateTimeOffset now, TimeSpan lifetime) => new()
    {
        UserId = userId,
        FamilyId = Guid.CreateVersion7(),
        TokenHash = tokenHash,
        CreatedAt = now,
        ExpiresAt = now + lifetime
    };

    /// <summary>
    /// Consumes this token and issues its successor. The successor keeps the original
    /// expiry, so a session has an absolute lifetime regardless of how often it refreshes.
    /// </summary>
    public RefreshToken Rotate(string newTokenHash, DateTimeOffset now)
    {
        if (!IsUsable(now))
            throw new DomainException("Refresh token is no longer usable.");

        ConsumedAt = now;
        return new RefreshToken
        {
            UserId = UserId,
            FamilyId = FamilyId,
            TokenHash = newTokenHash,
            CreatedAt = now,
            ExpiresAt = ExpiresAt
        };
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    public bool IsUsable(DateTimeOffset now) =>
        ConsumedAt is null && RevokedAt is null && now < ExpiresAt;
}
