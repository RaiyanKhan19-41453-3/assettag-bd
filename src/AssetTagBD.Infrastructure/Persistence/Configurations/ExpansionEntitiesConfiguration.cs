using AssetTagBD.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AssetTagBD.Infrastructure.Persistence.Configurations;

public sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("Locations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Code).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.HasIndex(x => x.TenantId);
        builder.HasOne<Location>().WithMany().HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Code).HasMaxLength(50);
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

public sealed class VendorConfiguration : IEntityTypeConfiguration<Vendor>
{
    public void Configure(EntityTypeBuilder<Vendor> builder)
    {
        builder.ToTable("Vendors");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ContactEmail).HasMaxLength(256);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

public sealed class CustomFieldDefinitionConfiguration : IEntityTypeConfiguration<CustomFieldDefinition>
{
    public void Configure(EntityTypeBuilder<CustomFieldDefinition> builder)
    {
        builder.ToTable("CustomFieldDefinitions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Key).IsRequired().HasMaxLength(100);
        builder.Property(x => x.OptionsJson).HasMaxLength(4000);
        builder.HasIndex(x => new { x.TenantId, x.Key }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

public sealed class AssetCustomFieldValueConfiguration : IEntityTypeConfiguration<AssetCustomFieldValue>
{
    public void Configure(EntityTypeBuilder<AssetCustomFieldValue> builder)
    {
        builder.ToTable("AssetCustomFieldValues");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Value).HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.AssetId, x.DefinitionId }).IsUnique();
        builder.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CustomFieldDefinition>().WithMany().HasForeignKey(x => x.DefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AssetFileConfiguration : IEntityTypeConfiguration<AssetFile>
{
    public void Configure(EntityTypeBuilder<AssetFile> builder)
    {
        builder.ToTable("AssetFiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ObjectKey).IsRequired().HasMaxLength(512);
        builder.HasIndex(x => x.ObjectKey).IsUnique();
        // Legacy column, retained only for the one-time upload migrator.
        builder.Property(x => x.Content).IsRequired(false);
        builder.Property(x => x.Kind).IsRequired().HasMaxLength(50);
        builder.HasIndex(x => new { x.TenantId, x.AssetId });
        builder.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditCampaignConfiguration : IEntityTypeConfiguration<AuditCampaign>
{
    public void Configure(EntityTypeBuilder<AuditCampaign> builder)
    {
        builder.ToTable("AuditCampaigns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Status });
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditCampaignItemConfiguration : IEntityTypeConfiguration<AuditCampaignItem>
{
    public void Configure(EntityTypeBuilder<AuditCampaignItem> builder)
    {
        builder.ToTable("AuditCampaignItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasIndex(x => new { x.CampaignId, x.AssetId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.Status });
        builder.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.HasOne<AuditCampaign>().WithMany().HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CountedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Body).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.EntityType).HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.UserId, x.IsRead });
        builder.HasIndex(x => new { x.TenantId, x.Type, x.EntityType, x.EntityId })
            .IsUnique()
            .HasFilter("\"EntityId\" IS NOT NULL");
        builder.HasIndex(x => x.CreatedAt);
    }
}

public sealed class AssetRequestConfiguration : IEntityTypeConfiguration<AssetRequest>
{
    public void Configure(EntityTypeBuilder<AssetRequest> builder)
    {
        builder.ToTable("AssetRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.DecisionNotes).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.Status });
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MaintenanceScheduleConfiguration : IEntityTypeConfiguration<MaintenanceSchedule>
{
    public void Configure(EntityTypeBuilder<MaintenanceSchedule> builder)
    {
        builder.ToTable("MaintenanceSchedules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.HasIndex(x => new { x.TenantId, x.IsActive, x.NextDueDate });
        builder.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("ApiKeys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.Prefix).IsRequired().HasMaxLength(20);
        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.RevokedAt });
    }
}

public sealed class WebhookConfiguration : IEntityTypeConfiguration<Webhook>
{
    public void Configure(EntityTypeBuilder<Webhook> builder)
    {
        builder.ToTable("Webhooks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Url).IsRequired().HasMaxLength(2048);
        builder.Property(x => x.SecretHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.EventsCsv).IsRequired().HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> builder)
    {
        builder.ToTable("WebhookDeliveries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.PayloadJson).IsRequired().HasMaxLength(4000);
        builder.HasIndex(x => new { x.TenantId, x.WebhookId, x.AttemptedAt });
        builder.HasIndex(x => new { x.OutboxMessageId, x.WebhookId }).IsUnique();
        builder.HasOne<Webhook>().WithMany().HasForeignKey(x => x.WebhookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SavedViewConfiguration : IEntityTypeConfiguration<SavedView>
{
    public void Configure(EntityTypeBuilder<SavedView> builder)
    {
        builder.ToTable("SavedViews");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.FiltersJson).IsRequired().HasMaxLength(4000);
        builder.HasIndex(x => new { x.UserId, x.Name }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).IsRequired().HasMaxLength(200);
        builder.Property(x => x.PayloadJson).IsRequired().HasMaxLength(8000);
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.HasIndex(x => new { x.ProcessedAt, x.OccurredAt });
        builder.HasIndex(x => x.TenantId);
    }
}
