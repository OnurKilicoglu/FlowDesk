using FlowDesk.Application.Auth;
using FlowDesk.Application.Common;
using FlowDesk.Domain.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Application.Profile;

public sealed record UpdateProfileRequest(string FullName);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator() =>
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength);
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(PasswordRules.MaxLength);
        RuleFor(x => x.NewPassword).StrongPassword()
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must differ from the current one.");
    }
}

public sealed class ProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPasswordService passwords,
    SessionIssuer sessions,
    TimeProvider clock,
    ILogger<ProfileService> logger)
{
    public async Task<UserDto> GetAsync(CancellationToken ct) => UserDto.From(await LoadAsync(ct));

    public async Task<UserDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await LoadAsync(ct);
        user.Rename(request.FullName);
        await db.SaveChangesAsync(ct);
        return UserDto.From(user);
    }

    /// <summary>Changes the password, signs out every device and returns a fresh session for this one.</summary>
    public async Task<AuthSession> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await LoadAsync(ct);
        if (passwords.Verify(user, request.CurrentPassword) == PasswordCheck.Failed)
            throw FieldError.For(nameof(request.CurrentPassword), "Current password is incorrect.");

        user.SetPasswordHash(passwords.Hash(user, request.NewPassword));

        // Tracked updates, so the revocation and the new hash commit in one transaction.
        var now = clock.GetUtcNow();
        var active = await db.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt == null && t.ExpiresAt > now)
            .ToListAsync(ct);
        active.ForEach(t => t.Revoke(now));

        var session = sessions.Start(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} changed their password", user.Id);
        return session;
    }

    private async Task<User> LoadAsync(CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(u => u.Id == currentUser.Id, ct)
        ?? throw new UnauthorizedException("account_not_found", "This account no longer exists.");
}
