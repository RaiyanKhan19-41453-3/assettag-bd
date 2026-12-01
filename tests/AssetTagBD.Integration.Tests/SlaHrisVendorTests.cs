using AssetTagBD.Application.DTOs.Hris;
using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Application.Features.Escalations;
using AssetTagBD.Application.Features.Hris;
using AssetTagBD.Application.Features.VendorServices;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class SlaHrisVendorTests : IntegrationTestBase
{
    public SlaHrisVendorTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid Tenant, Guid Admin, string Email)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"sla-{suffix}@test.local";
        var (tenant, admin) = await SeedTenantAsync($"Sla {suffix}", $"sla-{suffix}", email);
        ActAs(admin, tenant, UserRole.SuperAdmin, email);
        return (tenant, admin, email);
    }

    [Fact]
    public async Task EscalationPolicy_AndDelegation_CrudWorks()
    {
        var (_, admin, _) = await ArrangeAsync();
        var policy = await Send(new CreateEscalationPolicyCommand(
            "Maintenance SLA", "Maintenance", 24, 72, admin));
        Assert.True(policy.IsSuccess, policy.Error.Message);

        var delegateEmail = $"delegate-{Guid.NewGuid():N}@test.local";
        var delegateUser = await Send(new RegisterCommand(
            "Delegate User", delegateEmail, "Employee@123", UserRole.Employee, "HR"));
        Assert.True(delegateUser.IsSuccess, delegateUser.Error.Message);

        var delegation = await Send(new CreateDelegationCommand(
            admin, delegateUser.Value!.Id, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddHours(1), "testing"));
        Assert.True(delegation.IsSuccess, delegation.Error.Message);

        var policies = await Send(new GetEscalationPoliciesQuery());
        Assert.Contains(policies.Value!, x => x.Id == policy.Value!.Id);
        var delegations = await Send(new GetDelegationsQuery());
        Assert.Contains(delegations.Value!, x => x.Id == delegation.Value!.Id);

        Assert.True((await Send(new DeleteDelegationCommand(delegation.Value!.Id))).IsSuccess);
        Assert.True((await Send(new DeleteEscalationPolicyCommand(policy.Value!.Id))).IsSuccess);
    }

    [Fact]
    public async Task HrisSync_UpsertsUsersAndRejectsSuperAdminRole()
    {
        await ArrangeAsync();
        var result = await Send(new HrisSyncCommand(new[]
        {
            new HrisSyncUserInput($"hris-{Guid.NewGuid():N}@test.local", "HRIS Hire", "Employee", "Platform", true)
        }));
        Assert.True(result.IsSuccess, result.Error.Message);
        Assert.Equal(1, result.Value!.Created);
        Assert.Equal("Completed", result.Value.Status);

        var again = await Send(new HrisSyncCommand(new[]
        {
            new HrisSyncUserInput($"hris-{Guid.NewGuid():N}@test.local", "Admin Wannabe", "SuperAdmin", null, true)
        }));
        Assert.True(again.IsSuccess);
        Assert.Equal(1, again.Value!.Skipped);

        var runs = await Send(new GetHrisSyncRunsQuery());
        Assert.Equal(2, runs.Value!.Count);
    }

    [Fact]
    public async Task WarrantyClaim_AndRepair_CrudWorks()
    {
        await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(null, "Service asset", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);
        var assetId = asset.Value!.Id;

        var claim = await Send(new CreateWarrantyClaimCommand(
            assetId, null, $"CLM-{Guid.NewGuid():N}", DateTime.UtcNow, "Dead on arrival",
            "Open", 500m, null, null));
        Assert.True(claim.IsSuccess, claim.Error.Message);

        var repair = await Send(new CreateRepairRecordCommand(
            assetId, null, "Send for repair", DateTime.UtcNow, null, null, "InRepair"));
        Assert.True(repair.IsSuccess, repair.Error.Message);

        var claims = await Send(new GetWarrantyClaimsQuery(assetId));
        Assert.Contains(claims.Value!, x => x.Id == claim.Value!.Id);
        var repairs = await Send(new GetRepairRecordsQuery(assetId));
        Assert.Contains(repairs.Value!, x => x.Id == repair.Value!.Id);

        Assert.True((await Send(new DeleteRepairRecordCommand(assetId, repair.Value!.Id))).IsSuccess);
        Assert.True((await Send(new DeleteWarrantyClaimCommand(assetId, claim.Value!.Id))).IsSuccess);
    }
}
