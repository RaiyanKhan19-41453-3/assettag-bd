using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.Kiosk;
using AssetTagBD.Application.Features.Platform;
using AssetTagBD.Application.Features.Privacy;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class PlatformFeaturesTests : IntegrationTestBase
{
    public PlatformFeaturesTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid Tenant, Guid Admin, string Email, Guid Employee, string EmployeeEmail)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"plat-{suffix}@test.local";
        var (tenant, admin) = await SeedTenantAsync($"Plat {suffix}", $"plat-{suffix}", email);
        var employeeEmail = $"plat-emp-{suffix}@test.local";
        var employee = await SeedUserAsync(tenant, UserRole.Employee, employeeEmail);
        ActAs(admin, tenant, UserRole.SuperAdmin, email);
        return (tenant, admin, email, employee, employeeEmail);
    }

    [Fact]
    public async Task Kiosk_CheckoutAndReturn_CreatesAndClosesTransaction()
    {
        var (_, _, _, employee, _) = await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(null, "Kiosk laptop", AssetCategory.Laptop,
            $"SN-{Guid.NewGuid():N}", DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var checkout = await Send(new CheckoutKioskAssetCommand(
            asset.Value!.AssetTag, employee, "data:image/png;base64,AAAA", "handed over"));
        Assert.True(checkout.IsSuccess, checkout.Error.Message);
        Assert.Contains(asset.Value.AssetTag, checkout.Value!.PrintableHtml);

        var list = await Send(new GetKioskTransactionsQuery());
        Assert.Contains(list.Value!, x => x.Id == checkout.Value.TransactionId);

        var returned = await Send(new ReturnKioskAssetCommand(checkout.Value.TransactionId));
        Assert.True(returned.IsSuccess, returned.Error.Message);
        Assert.True(returned.Value!.ReturnedAt.HasValue);
    }

    [Fact]
    public async Task BulkAssign_AndDuplicateDetection_Work()
    {
        var (_, _, _, employee, _) = await ArrangeAsync();
        var serial = $"DUP-{Guid.NewGuid():N}";
        var a = await Send(new CreateAssetCommand(null, "A", AssetCategory.Laptop, serial, DateTime.UtcNow, null));
        var b = await Send(new CreateAssetCommand(null, "B", AssetCategory.Laptop, serial, DateTime.UtcNow, null));
        Assert.True(a.IsSuccess && b.IsSuccess);

        var duplicates = await Send(new GetDuplicateAssetsQuery());
        Assert.Contains(duplicates.Value!, group => group.Value == serial && group.Count == 2);

        var bulk = await Send(new BulkAssignAssetsCommand(
            new[] { a.Value!.Id, b.Value!.Id }, employee, DateTime.UtcNow.AddDays(3)));
        Assert.True(bulk.IsSuccess, bulk.Error.Message);
        Assert.Equal(2, bulk.Value!.Succeeded);
    }

    [Fact]
    public async Task PlanBrandingAndRetention_RoundTrip()
    {
        await ArrangeAsync();
        var plan = await Send(new UpdateTenantPlanCommand("Growth", 100, 1000, 5000m, true));
        Assert.True(plan.IsSuccess, plan.Error.Message);
        Assert.Equal(100, plan.Value!.MaxUsers);

        var branding = await Send(new UpdateTenantBrandingCommand("Acme BD", null, "#ff0000", "<p>Thanks</p>"));
        Assert.True(branding.IsSuccess, branding.Error.Message);
        Assert.Equal("#ff0000", branding.Value!.PrimaryColor);

        var policy = await Send(new CreateRetentionPolicyCommand("Notification", 30, true));
        Assert.True(policy.IsSuccess, policy.Error.Message);
        var policies = await Send(new GetRetentionPoliciesQuery());
        Assert.Contains(policies.Value!, x => x.Id == policy.Value!.Id);
    }

    [Fact]
    public async Task Privacy_ExportAndAnonymize_ProtectIdentity()
    {
        var (_, _, email, employee, employeeEmail) = await ArrangeAsync();
        var export = await Send(new ExportUserDataQuery(employeeEmail));
        Assert.True(export.IsSuccess, export.Error.Message);
        Assert.NotNull(export.Value!.Profile);

        var anonymized = await Send(new AnonymizeUserCommand(employee));
        Assert.True(anonymized.IsSuccess, anonymized.Error.Message);
        Assert.StartsWith("anonymized-", anonymized.Value!.Email);
        Assert.False(anonymized.Value.IsActive);
    }
}
