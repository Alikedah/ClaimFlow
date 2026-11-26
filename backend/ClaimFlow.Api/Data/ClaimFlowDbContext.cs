using ClaimFlow.Api.Auth;
using ClaimFlow.Api.Claims;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClaimFlow.Api.Data;

public sealed class ClaimFlowDbContext(DbContextOptions<ClaimFlowDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<ClaimRecord> Claims => Set<ClaimRecord>();
    public DbSet<ClaimHistory> ClaimHistory => Set<ClaimHistory>();
    public DbSet<InformationRequest> InformationRequests => Set<InformationRequest>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        var claim = model.Entity<ClaimRecord>();
        claim.HasIndex(x => x.Reference).IsUnique();
        claim.HasIndex(x => new { x.Market, x.Status, x.UpdatedAt });
        claim.HasIndex(x => new { x.ClaimantId, x.UpdatedAt });
        claim.Property(x => x.Version).IsConcurrencyToken();
        claim.Property(x => x.Currency).HasMaxLength(3);
        claim.Property(x => x.UpdatedAt).HasConversion(x => x, x => DateTime.SpecifyKind(x, DateTimeKind.Utc));
        claim.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ClaimantId).OnDelete(DeleteBehavior.Restrict);
        claim.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.OfficerId).OnDelete(DeleteBehavior.Restrict);
        claim.HasMany(x => x.InformationRequests).WithOne().HasForeignKey(x => x.ClaimId);
        claim.ToTable(table => table.HasCheckConstraint("CK_Claims_Amounts",
            "ClaimedAmount > 0 AND EstimatedAmount >= 0 AND ApprovedAmount >= 0 AND SettledAmount >= 0 " +
            "AND (SettledAmount = 0 OR (ApprovedAmount IS NOT NULL AND SettledAmount <= ApprovedAmount))"));
        model.Entity<ClaimHistory>().HasOne<ClaimRecord>().WithMany().HasForeignKey(x => x.ClaimId);
        model.Entity<ClaimHistory>().HasIndex(x => new { x.ClaimId, x.Id });
        model.Entity<ClaimHistory>().Property(x => x.Timestamp)
            .HasConversion(x => x, x => DateTime.SpecifyKind(x, DateTimeKind.Utc));
        model.Entity<InformationRequest>().Property(x => x.RequestedAt)
            .HasConversion(x => x, x => DateTime.SpecifyKind(x, DateTimeKind.Utc));
        model.Entity<InformationRequest>().Property(x => x.RespondedAt)
            .HasConversion(x => x, x => x.HasValue ? DateTime.SpecifyKind(x.Value, DateTimeKind.Utc) : null);
        model.Entity<OutboxMessage>().HasOne<ClaimRecord>().WithMany().HasForeignKey(x => x.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<OutboxMessage>().HasIndex(x => new { x.PublishedAt, x.NextAttemptAt, x.CreatedAt });
    }
}
