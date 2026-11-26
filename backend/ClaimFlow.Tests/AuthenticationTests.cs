using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using ClaimFlow.Api.Auth;
using ClaimFlow.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace ClaimFlow.Tests;

public sealed class AuthenticationTests : IClassFixture<AuthenticationApiFixture>
{
    private readonly AuthenticationApiFixture api;

    public AuthenticationTests(AuthenticationApiFixture api) => this.api = api;

    [Fact]
    public async Task CleanMigrationAndSyntheticLoginAllowProtectedProfile()
    {
        using var client = api.CreateHttpsClient();
        using var login = await client.PostAsJsonAsync("api/v1/auth/login",
            new LoginRequest("claimant@example.test", api.Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = Assert.IsType<LoginResponse>(await login.Content.ReadFromJsonAsync<LoginResponse>());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await client.GetAsync("api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = Assert.IsType<UserProfile>(await response.Content.ReadFromJsonAsync<UserProfile>());
        Assert.Equal(token.User.Id, profile.Id);
        Assert.Equal("MY", profile.Market);
        Assert.Equal([ClaimRoles.Claimant], profile.Roles);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("expired")]
    public async Task ProtectedProfileRejectsMissingOrInvalidToken(string failure)
    {
        using var client = api.CreateHttpsClient();
        if (failure != "missing")
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                failure == "malformed" ? "invalid-token" : await api.CreateInvalidTokenAsync(failure));
        }

        using var response = await client.GetAsync("api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginRejectsIncorrectPassword()
    {
        using var client = api.CreateHttpsClient();
        using var response = await client.PostAsJsonAsync("api/v1/auth/login",
            new LoginRequest("officer@example.test", api.Password + "wrong"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("https://other.example.test", false)]
    public async Task CorsPreflightAllowsOnlyConfiguredOrigin(string origin, bool allowed)
    {
        using var client = api.CreateHttpsClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "api/v1/claims");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var response = await client.SendAsync(request);
        var hasOrigin = response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins);
        Assert.Equal(allowed, hasOrigin);
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(origins!));
        }
    }
}

public sealed class AuthenticationApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly Dictionary<string, string> tokens = [];
    private readonly byte[] signingKey = RandomNumberGenerator.GetBytes(32);
    private readonly string database = Path.Combine(Path.GetTempPath(), $"claimflow-auth-{Guid.NewGuid():N}.db");
    public string Password { get; } = $"A1!{Guid.NewGuid():N}";
    private string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = database,
        Pooling = false
    }.ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseEnvironment("Development")
            .ConfigureLogging(logging => logging.ClearProviders().AddConsole())
            .ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:ClaimFlow"] = ConnectionString,
                ["Jwt:SigningKey"] = Convert.ToBase64String(signingKey),
                ["Jwt:Issuer"] = "ClaimFlow",
                ["Jwt:Audience"] = "ClaimFlow.Api",
                ["Demo:Enabled"] = "true",
                ["Demo:Password"] = Password
            }));

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ClaimFlowDbContext>().UseSqlite(ConnectionString).Options;
        await using var db = new ClaimFlowDbContext(options);
        Assert.NotEmpty(await db.Database.GetPendingMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        File.Delete(database);
    }

    public HttpClient CreateHttpsClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<HttpClient> SignInAsync(string email)
    {
        var client = CreateHttpsClient();
        if (!tokens.TryGetValue(email, out var token))
        {
            using var response = await client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest(email, Password));
            response.EnsureSuccessStatusCode();
            var login = Assert.IsType<LoginResponse>(await response.Content.ReadFromJsonAsync<LoginResponse>());
            token = login.AccessToken;
            tokens.Add(email, token);
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<string> CreateInvalidTokenAsync(string failure)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimFlowDbContext>();
        var subject = await db.Users.Where(user => user.Email == "claimant@example.test")
            .Select(user => user.Id).SingleAsync();
        var token = new JwtSecurityToken(
            failure == "issuer" ? "OtherIssuer" : "ClaimFlow",
            failure == "audience" ? "OtherAudience" : "ClaimFlow.Api",
            [new Claim("sub", subject)],
            expires: DateTime.UtcNow.AddMinutes(failure == "expired" ? -5 : 5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(failure == "signature" ? RandomNumberGenerator.GetBytes(32) : signingKey),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
