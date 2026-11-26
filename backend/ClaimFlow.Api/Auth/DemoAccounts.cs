using Microsoft.AspNetCore.Identity;

namespace ClaimFlow.Api.Auth;

internal static class DemoAccounts
{
    public static async Task SeedAsync(IServiceProvider services, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Set Demo:Password before enabling demo accounts.");
        }

        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var role in new[] { ClaimRoles.Claimant, ClaimRoles.Officer })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roles.CreateAsync(new IdentityRole(role)));
            }
        }

        var accounts = new (string Email, string DisplayName, string Market, string Role)[]
        {
            ("claimant@example.test", "Demo Claimant", "MY", ClaimRoles.Claimant),
            ("claimant-other@example.test", "Demo Second Claimant", "MY", ClaimRoles.Claimant),
            ("claimant-sg@example.test", "Demo Singapore Claimant", "SG", ClaimRoles.Claimant),
            ("officer@example.test", "Demo Officer", "MY", ClaimRoles.Officer),
            ("officer-other@example.test", "Demo Second Officer", "MY", ClaimRoles.Officer),
            ("officer-sg@example.test", "Demo Singapore Officer", "SG", ClaimRoles.Officer)
        };

        foreach (var account in accounts)
        {
            var user = await users.FindByEmailAsync(account.Email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = account.Email,
                    Email = account.Email,
                    DisplayName = account.DisplayName,
                    Market = account.Market
                };
                EnsureSucceeded(await users.CreateAsync(user, password));
            }

            if (!await users.IsInRoleAsync(user, account.Role))
            {
                EnsureSucceeded(await users.AddToRoleAsync(user, account.Role));
            }
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Unable to seed demo accounts ({string.Join(", ", result.Errors.Select(error => error.Code))}).");
        }
    }
}
