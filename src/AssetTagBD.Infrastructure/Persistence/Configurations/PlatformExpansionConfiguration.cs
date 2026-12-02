using AssetTagBD.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AssetTagBD.Infrastructure.Persistence.Configurations;

public sealed class KioskTransactionConfiguration : IEntityTypeConfiguration<KioskTransaction>
{
    public void Configure(EntityTypeBuilder<KioskTransaction> b)
    {
        b.ToTable("KioskTransactions");
        b.Property(x => x.PhotoDataUrl).HasMaxLength(4_000_000);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();
        b.HasIndex(x => new { x.TenantId, x.AssetId, x.ReturnedAt });
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.OperatorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Assignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.TenantId, x.AssignmentId });
    }
}

public sealed class RetentionPolicyConfiguration : IEntityTypeConfiguration<RetentionPolicy>
{
    public void Configure(EntityTypeBuilder<RetentionPolicy> b)
    {
        b.ToTable("RetentionPolicies");
        b.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        b.HasIndex(x => new { x.TenantId, x.EntityType }).IsUnique();
    }
}

public sealed class TenantPlanConfiguration : IEntityTypeConfiguration<TenantPlan>
{
    public void Configure(EntityTypeBuilder<TenantPlan> b)
    {
        b.ToTable("TenantPlans");
        b.Property(x => x.PlanName).IsRequired().HasMaxLength(100);
        b.Property(x => x.MonthlyPriceBdt).HasColumnType("numeric(18,2)");
        b.HasIndex(x => x.TenantId).IsUnique();
    }
}

public sealed class TenantBrandingConfiguration : IEntityTypeConfiguration<TenantBranding>
{
    public void Configure(EntityTypeBuilder<TenantBranding> b)
    {
        b.ToTable("TenantBrandings");
        b.Property(x => x.CompanyName).IsRequired().HasMaxLength(200);
        b.Property(x => x.LogoDataUrl).HasMaxLength(4_000_000);
        b.Property(x => x.PrimaryColor).IsRequired().HasMaxLength(20);
        b.Property(x => x.EmailFooterHtml).HasMaxLength(4000);
        b.HasIndex(x => x.TenantId).IsUnique();
    }
}
