using FlowDesk.Domain.Common;

namespace FlowDesk.Domain.Users;

public sealed class User : Entity
{
    public const int EmailMaxLength = 254;
    public const int FullNameMaxLength = 120;

    private User() { }

    /// <summary>Always stored normalized, so a plain unique index is case-insensitive.</summary>
    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    public static User Register(string email, string fullName, DateTimeOffset now) => new()
    {
        Email = Guard.Required(NormalizeEmail(email), EmailMaxLength, "Email"),
        FullName = Guard.Required(fullName, FullNameMaxLength, "Full name"),
        CreatedAt = now
    };

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void Rename(string fullName) =>
        FullName = Guard.Required(fullName, FullNameMaxLength, "Full name");

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;
}
