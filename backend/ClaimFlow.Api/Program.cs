using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using ClaimFlow.Api.Auth;
using ClaimFlow.Api.Claims;
using ClaimFlow.Api.Data;
using ClaimFlow.Api.Messaging;
using Confluent.Kafka;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddScoped<ClaimService>();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
if (builder.Configuration["Kafka:BootstrapServers"] is { Length: > 0 } brokers)
{
    builder.Services.AddSingleton<IProducer<string, string>>(_ =>
        new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = brokers,
            EnableIdempotence = true,
            MessageTimeoutMs = 5000
        }).SetErrorHandler((_, _) => { }).Build());
    builder.Services.AddHostedService<OutboxPublisher>();
}
builder.Services.AddDbContext<ClaimFlowDbContext>((services, options) =>
    options.UseSqlite(services.GetRequiredService<IConfiguration>().GetConnectionString("ClaimFlow")
        ?? "Data Source=claimflow.db"));
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    options.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ClaimFlowDbContext>()
    .AddSignInManager();

builder.Services.AddOptions<JwtSettings>()
    .BindConfiguration("Jwt")
    .Validate(settings => settings.HasValidSigningKey(), "Jwt:SigningKey must be a Base64 key of at least 32 bytes.")
    .ValidateOnStart();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, settings) =>
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = settings.Value.ValidationParameters();
    });
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
    new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build());
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddCors();
builder.Services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
    .Configure<IConfiguration, IWebHostEnvironment>((options, configuration, environment) =>
    {
        var origin = configuration["Cors:FrontendOrigin"] ??
            (environment.IsDevelopment() ? "http://localhost:4200" : null);
        options.AddDefaultPolicy(policy =>
        {
            if (!string.IsNullOrWhiteSpace(origin))
            {
                policy.WithOrigins(origin).AllowAnyHeader().WithMethods("GET", "POST");
            }
        });
    });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DemoAccounts.SeedAsync(scope.ServiceProvider, app.Configuration["Demo:Password"]);
}

app.Run();

public partial class Program;
