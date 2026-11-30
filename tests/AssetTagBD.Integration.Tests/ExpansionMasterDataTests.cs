using AssetTagBD.Application.Features.MasterData;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionMasterDataTests : IntegrationTestBase
{
    public ExpansionMasterDataTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid TenantId, Guid AdminId, string Email)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"master-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Master {suffix}", $"master-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
        return (tenantId, adminId, email);
    }

    private async Task<(Guid TenantId, Guid AdminId, string Email)> ArrangeOtherTenantAsync(string suffix)
    {
        var email = $"master-other-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Master Other {suffix}", $"master-other-{suffix}", email);
        return (tenantId, adminId, email);
    }

    [Fact]
    public async Task Locations_CrudDuplicateConflictAndCrossTenantNotFound()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenantId, adminId, email) = await ArrangeAsync();

        var created = await Send(new CreateLocationCommand(
            $"HQ {suffix}", "HQ-{suffix}", "1 Main St", null));
        Assert.True(created.IsSuccess, created.Error.Message);
        var id = created.Value!.Id;
        Assert.Equal($"HQ {suffix}", created.Value.Name);

        var duplicate = await Send(new CreateLocationCommand($"HQ {suffix}", null, null, null));
        Assert.True(duplicate.IsFailure);
        Assert.Equal("Conflict", duplicate.Error.Code);

        var updated = await Send(new UpdateLocationCommand(
            id, $"Warehouse {suffix}", "WH-{suffix}", "2 Main St", null, true));
        Assert.True(updated.IsSuccess, updated.Error.Message);
        Assert.Equal($"Warehouse {suffix}", updated.Value!.Name);

        var byId = await Send(new GetLocationByIdQuery(id));
        Assert.True(byId.IsSuccess);
        Assert.Equal("WH-{suffix}", byId.Value!.Code);

        var list = await Send(new GetLocationsQuery(true));
        Assert.Contains(list.Value!.Items, x => x.Id == id);

        var (otherTenant, otherAdmin, otherEmail) = await ArrangeOtherTenantAsync(suffix);
        ActAs(otherAdmin, otherTenant, UserRole.SuperAdmin, otherEmail);
        var crossTenant = await Send(new GetLocationByIdQuery(id));
        Assert.True(crossTenant.IsFailure);
        Assert.Equal("NotFound", crossTenant.Error.Code);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
        var deleted = await Send(new DeleteLocationCommand(id));
        Assert.True(deleted.IsSuccess, deleted.Error.Message);
        var afterDelete = await Send(new GetLocationByIdQuery(id));
        Assert.Equal("NotFound", afterDelete.Error.Code);
    }

    [Fact]
    public async Task Departments_CrudDuplicateConflictAndCrossTenantNotFound()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenantId, adminId, email) = await ArrangeAsync();

        var created = await Send(new CreateDepartmentCommand($"IT {suffix}", "IT-{suffix}"));
        Assert.True(created.IsSuccess, created.Error.Message);
        var id = created.Value!.Id;

        var duplicate = await Send(new CreateDepartmentCommand($"IT {suffix}", null));
        Assert.True(duplicate.IsFailure);
        Assert.Equal("Conflict", duplicate.Error.Code);

        var updated = await Send(new UpdateDepartmentCommand(
            id, $"Engineering {suffix}", "ENG-{suffix}", false));
        Assert.True(updated.IsSuccess, updated.Error.Message);
        Assert.False(updated.Value!.IsActive);

        var activeOnly = await Send(new GetDepartmentsQuery(true));
        Assert.DoesNotContain(activeOnly.Value!.Items, x => x.Id == id);
        var all = await Send(new GetDepartmentsQuery(null));
        Assert.Contains(all.Value!.Items, x => x.Id == id);

        var (otherTenant, otherAdmin, otherEmail) = await ArrangeOtherTenantAsync(suffix);
        ActAs(otherAdmin, otherTenant, UserRole.SuperAdmin, otherEmail);
        var crossTenant = await Send(new GetDepartmentByIdQuery(id));
        Assert.Equal("NotFound", crossTenant.Error.Code);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
        Assert.True((await Send(new DeleteDepartmentCommand(id))).IsSuccess);
        Assert.Equal("NotFound", (await Send(new GetDepartmentByIdQuery(id))).Error.Code);
    }

    [Fact]
    public async Task Vendors_CrudDuplicateConflictAndCrossTenantNotFound()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (tenantId, adminId, email) = await ArrangeAsync();

        var created = await Send(new CreateVendorCommand(
            $"Acme {suffix}", $"ops-{suffix}@vendor.test", "555-0100", "3 Vendor Rd"));
        Assert.True(created.IsSuccess, created.Error.Message);
        var id = created.Value!.Id;

        var duplicate = await Send(new CreateVendorCommand($"Acme {suffix}", null, null, null));
        Assert.True(duplicate.IsFailure);
        Assert.Equal("Conflict", duplicate.Error.Code);

        var updated = await Send(new UpdateVendorCommand(
            id, $"Acme II {suffix}", $"sales-{suffix}@vendor.test", "555-0200", null));
        Assert.True(updated.IsSuccess, updated.Error.Message);
        Assert.Equal($"sales-{suffix}@vendor.test", updated.Value!.ContactEmail);

        var byId = await Send(new GetVendorByIdQuery(id));
        Assert.True(byId.IsSuccess);
        var list = await Send(new GetVendorsQuery());
        Assert.Contains(list.Value!.Items, x => x.Id == id);

        var (otherTenant, otherAdmin, otherEmail) = await ArrangeOtherTenantAsync(suffix);
        ActAs(otherAdmin, otherTenant, UserRole.SuperAdmin, otherEmail);
        var crossTenant = await Send(new GetVendorByIdQuery(id));
        Assert.Equal("NotFound", crossTenant.Error.Code);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
        Assert.True((await Send(new DeleteVendorCommand(id))).IsSuccess);
        Assert.Equal("NotFound", (await Send(new GetVendorByIdQuery(id))).Error.Code);
    }
}
