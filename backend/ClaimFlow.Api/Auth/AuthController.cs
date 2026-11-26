using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ClaimFlow.Api.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IOptions<JwtSettings> jwtOptions) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
        {
            return Unauthorized();
        }

        var roles = (await users.GetRolesAsync(user)).ToArray();
        var profile = new UserProfile(user.Id, user.Email!, user.DisplayName, user.Market, roles,
            SupportedMarkets.CurrencyFor(user.Market));
        var claims = new List<Claim> { new("sub", user.Id), new("market", user.Market) };
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var settings = jwtOptions.Value;
        var expiresAt = DateTime.UtcNow.AddMinutes(30);
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience, claims, expires: expiresAt,
            signingCredentials: new SigningCredentials(settings.SecurityKey(), SecurityAlgorithms.HmacSha256));
        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expiresAt, profile);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfile>> Me()
    {
        var id = User.FindFirstValue("sub");
        if (id is null || await users.FindByIdAsync(id) is not { } user)
        {
            return Unauthorized();
        }

        return new UserProfile(user.Id, user.Email!, user.DisplayName, user.Market,
            (await users.GetRolesAsync(user)).ToArray(), SupportedMarkets.CurrencyFor(user.Market));
    }
}

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(256)] string Password);

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt, UserProfile User);

public sealed record UserProfile(string Id, string Email, string DisplayName, string Market, string[] Roles, string? Currency);
