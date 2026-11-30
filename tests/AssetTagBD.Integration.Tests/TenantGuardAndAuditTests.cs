using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class TenantGuardAndAuditTests : IntegrationTestBase
{
    public TenantGuardAndAuditTests(TestFixture fixture) : base(fixture) { }

    private static string Tag(string suffix) => $"GUARD-{suffix}";

    [Fact]
    public async Task CrossTenantWrite_IsRejectedInsteadOfWritingInvisibleRow()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenantA, adminA) = await SeedTenantAsync($"Guard A {suffix}", $"guard-a-{suffix}", $"a-{suffix}@test.local");
        var (tenantB, _) = await SeedTenantAsync($"Guard B {suffix}", $"guard-b-{suffix}", $"b-{suffix}@test.local");
        ActAs(adminA, tenantA, UserRole.SuperAdmin, $"a-{suffix}@test.local");

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Assets.Add(new Asset
        {
            AssetTag = Tag(suffix), Name = "Cross tenant", Category = AssetCategory.Other,
            PurchaseDate = DateTime.UtcNow, TenantId = tenantB
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("Cross-tenant write", exception.Message);
    }

    [Fact]
    public async Task MissingTenantId_IsStampedWithCurrentTenant()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenant, admin) = await SeedTenantAsync($"Stamp {suffix}", $"stamp-{suffix}", $"s-{suffix}@test.local");
        ActAs(admin, tenant, UserRole.SuperAdmin, $"s-{suffix}@test.local");

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Assets.Add(new Asset
        {
            AssetTag = Tag(suffix), Name = "Stamped", Category = AssetCategory.Other,
            PurchaseDate = DateTime.UtcNow, TenantId = Guid.Empty
        });
        await db.SaveChangesAsync();

        var saved = await db.Assets.IgnoreQueryFilters().SingleAsync(a => a.AssetTag == Tag(suffix));
        Assert.Equal(tenant, saved.TenantId);
    }

    [Fact]
    public async Task SoftDeletedTag_CanBeReissued()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenant, admin) = await SeedTenantAsync($"Reuse {suffix}", $"reuse-{suffix}", $"r-{suffix}@test.local");
        ActAs(admin, tenant, UserRole.SuperAdmin, $"r-{suffix}@test.local");

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = new Asset
        {
            AssetTag = Tag(suffix), Name = "Old", Category = AssetCategory.Other,
            PurchaseDate = DateTime.UtcNow, TenantId = tenant
        };
        db.Assets.Add(first);
        await db.SaveChangesAsync();
        first.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        db.Assets.Add(new Asset
        {
            AssetTag = Tag(suffix), Name = "New", Category = AssetCategory.Other,
            PurchaseDate = DateTime.UtcNow, TenantId = tenant
        });
        await db.SaveChangesAsync();

        Assert.Equal(1, await db.Assets.CountAsync(a => a.AssetTag == Tag(suffix)));
        Assert.Equal(2, await db.Assets.IgnoreQueryFilters().CountAsync(a => a.AssetTag == Tag(suffix)));
    }

    [Fact]
    public async Task AuditEntries_CannotBeUpdatedOrDeleted()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenant, admin) = await SeedTenantAsync($"Audit {suffix}", $"audit-{suffix}", $"audit-{suffix}@test.local");
        ActAs(admin, tenant, UserRole.SuperAdmin, $"audit-{suffix}@test.local");

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = new AuditEntry
        {
            TenantId = tenant, Actor = "test", Action = "CreateAsset",
            EntityType = "Asset", OccurredAt = DateTime.UtcNow
        };
        db.AuditEntries.Add(entry);
        await db.SaveChangesAsync();

        entry.Details = "tampered";
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
