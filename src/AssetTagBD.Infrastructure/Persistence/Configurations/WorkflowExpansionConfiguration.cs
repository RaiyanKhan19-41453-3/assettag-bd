using AssetTagBD.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AssetTagBD.Infrastructure.Persistence.Configurations;

public sealed class EscalationPolicyConfiguration : IEntityTypeConfiguration<EscalationPolicy>
{
    public void Configure(EntityTypeBuilder<EscalationPolicy> b)
    {
        b.ToTable("EscalationPolicies");
        b.Property(x => x.Name).IsRequired().HasMaxLength(200);
        b.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        b.HasIndex(x => new { x.TenantId, x.EntityType, x.IsActive });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.EscalateToUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DelegationConfiguration : IEntityTypeConfiguration<Delegation>
{
    public void Configure(EntityTypeBuilder<Delegation> b)
    {
        b.ToTable("Delegations");
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.FromUserId, x.IsActive });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.FromUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ToUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EscalationRecordConfiguration : IEntityTypeConfiguration<EscalationRecord>
{
    public void Configure(EntityTypeBuilder<EscalationRecord> b)
    {
        b.ToTable("EscalationRecords");
        b.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        b.Property(x => x.Level).IsRequired().HasMaxLength(20);
        b.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.Level, x.EscalationPolicyId }).IsUnique();
    }
}

public sealed class HrisSyncRunConfiguration : IEntityTypeConfiguration<HrisSyncRun>
{
    public void Configure(EntityTypeBuilder<HrisSyncRun> b)
    {
        b.ToTable("HrisSyncRuns");
        b.Property(x => x.ErrorsJson).HasMaxLength(4000);
        b.Property(x => x.Status).IsRequired().HasMaxLength(20);
        b.HasIndex(x => new { x.TenantId, x.StartedAt });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.InitiatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WarrantyClaimConfiguration : IEntityTypeConfiguration<WarrantyClaim>
{
    public void Configure(EntityTypeBuilder<WarrantyClaim> b)
    {
        b.ToTable("WarrantyClaims");
        b.Property(x => x.ClaimNumber).IsRequired().HasMaxLength(100);
        b.Property(x => x.Description).IsRequired().HasMaxLength(2000);
        b.Property(x => x.Status).IsRequired().HasMaxLength(20);
        b.Property(x => x.Resolution).HasMaxLength(2000);
        b.Property(x => x.ClaimAmount).HasColumnType("numeric(18,2)");
        b.HasIndex(x => new { x.TenantId, x.AssetId });
        b.HasIndex(x => new { x.TenantId, x.ClaimNumber }).IsUnique();
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RepairRecordConfiguration : IEntityTypeConfiguration<RepairRecord>
{
    public void Configure(EntityTypeBuilder<RepairRecord> b)
    {
        b.ToTable("RepairRecords");
        b.Property(x => x.Description).IsRequired().HasMaxLength(2000);
        b.Property(x => x.Status).IsRequired().HasMaxLength(20);
        b.Property(x => x.Cost).HasColumnType("numeric(18,2)");
        b.HasIndex(x => new { x.TenantId, x.AssetId });
        b.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
    }
}
