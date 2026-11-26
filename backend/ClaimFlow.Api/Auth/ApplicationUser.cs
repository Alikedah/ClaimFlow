using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace ClaimFlow.Api.Auth;

public sealed class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public required string DisplayName { get; init; }

    [MaxLength(16)]
    public required string Market { get; init; }
}

public static class ClaimRoles
{
    public const string Claimant = "Claimant";
    public const string Officer = "Officer";
}
