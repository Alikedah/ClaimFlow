using ClaimFlow.Api.Auth;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClaimFlow.Api.Data;

public sealed class ClaimFlowDbContext(DbContextOptions<ClaimFlowDbContext> options)
    : IdentityDbContext<ApplicationUser>(options);
