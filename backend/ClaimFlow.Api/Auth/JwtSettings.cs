using Microsoft.IdentityModel.Tokens;

namespace ClaimFlow.Api.Auth;

public sealed class JwtSettings
{
    public string Issuer { get; init; } = "ClaimFlow";
    public string Audience { get; init; } = "ClaimFlow.Api";
    public string SigningKey { get; init; } = "";

    internal bool HasValidSigningKey()
    {
        Span<byte> decoded = stackalloc byte[128];
        return Convert.TryFromBase64String(SigningKey, decoded, out var bytesWritten)
            && bytesWritten >= 32;
    }

    internal SymmetricSecurityKey SecurityKey() => new(Convert.FromBase64String(SigningKey));

    internal TokenValidationParameters ValidationParameters() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = SecurityKey(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.Zero,
        NameClaimType = "sub",
        RoleClaimType = "role"
    };
}
