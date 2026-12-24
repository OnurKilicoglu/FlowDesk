using System.ComponentModel.DataAnnotations;

namespace FlowDesk.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required] public string Issuer { get; init; } = "flowdesk";
    [Required] public string Audience { get; init; } = "flowdesk-web";

    /// <summary>HS256 needs at least 256 bits. Supplied through the environment, never committed.</summary>
    [Required, MinLength(32)] public string SigningKey { get; init; } = "";

    [Range(1, 60)] public int AccessTokenMinutes { get; init; } = 15;
    [Range(1, 90)] public int RefreshTokenDays { get; init; } = 14;
}
