using FlowDesk.Application.Auth;
using FlowDesk.Domain.Users;
using FlowDesk.Infrastructure.Auth;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FlowDesk.UnitTests;

public sealed class AuthTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly User User = User.Register("ada@example.com", "Ada Demo", Now);

    private static readonly TokenService Tokens = new(
        Options.Create(new JwtOptions { SigningKey = new string('k', 32), AccessTokenMinutes = 15 }),
        new FakeTimeProvider(Now));

    [Fact]
    public void Access_token_carries_only_the_user_id_and_expires()
    {
        var token = Tokens.CreateAccessToken(User);
        var jwt = new JsonWebToken(token.Value);

        Assert.Equal(User.Id.ToString(), jwt.Subject);
        Assert.Equal(Now.AddMinutes(15), token.ExpiresAt);
        Assert.Equal(Now.AddMinutes(15).UtcDateTime, jwt.ValidTo);
        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains('@'));
    }

    [Fact]
    public void Refresh_tokens_are_unique_and_stored_as_a_different_value()
    {
        var token = Tokens.GenerateRefreshToken();

        Assert.NotEqual(token, Tokens.GenerateRefreshToken());
        Assert.NotEqual(token, Tokens.HashRefreshToken(token));
        Assert.Equal(Tokens.HashRefreshToken(token), Tokens.HashRefreshToken(token));
    }

    [Fact]
    public void Password_hash_is_salted_and_verifies_only_the_right_password()
    {
        var service = new PasswordService();
        var hash = service.Hash(User, "correct horse battery");
        User.SetPasswordHash(hash);

        Assert.NotEqual(hash, service.Hash(User, "correct horse battery"));
        Assert.Equal(PasswordCheck.Success, service.Verify(User, "correct horse battery"));
        Assert.Equal(PasswordCheck.Failed, service.Verify(User, "wrong"));
        Assert.Equal(PasswordCheck.Failed, service.Verify(null, "correct horse battery"));
    }

    [Theory]
    [InlineData("ada@example.com", "Ada", "long-enough-pw", true)]
    [InlineData("not-an-email", "Ada", "long-enough-pw", false)]
    [InlineData("ada@example.com", " ", "long-enough-pw", false)]
    [InlineData("ada@example.com", "Ada", "too-short", false)]
    [InlineData(null, null, null, false)]
    public void Registration_input_is_validated(string? email, string? name, string? password, bool valid) =>
        Assert.Equal(valid, new RegisterRequestValidator()
            .Validate(new RegisterRequest(email!, name!, password!)).IsValid);
}
