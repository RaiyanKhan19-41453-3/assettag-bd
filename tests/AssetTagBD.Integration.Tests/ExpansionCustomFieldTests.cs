using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.CustomFields;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionCustomFieldTests : IntegrationTestBase
{
    public ExpansionCustomFieldTests(TestFixture fixture) : base(fixture) { }

    [Fact]
    public async Task RequiredCustomField_ValueIsStoredAndReadBackWithAsset()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"custom-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Custom Fields {suffix}", $"custom-fields-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var key = $"po_{suffix}";
        var field = await Send(new CreateCustomFieldCommand(
            $"PO Number {suffix}", key, CustomFieldType.Text, null, true, true, AssetCategory.Laptop));
        Assert.True(field.IsSuccess, field.Error.Message);
        Assert.True(field.Value!.IsRequired);
        Assert.Equal(key, field.Value.Key);

        var duplicateKey = await Send(new CreateCustomFieldCommand(
            $"Duplicate {suffix}", key, CustomFieldType.Text, null, false, true, AssetCategory.Laptop));
        Assert.True(duplicateKey.IsFailure);
        Assert.Equal("Conflict", duplicateKey.Error.Code);

        var fields = await Send(new GetCustomFieldsQuery(AssetCategory.Laptop, true));
        Assert.Contains(fields.Value!.Items, x => x.Id == field.Value.Id);

        var asset = await Send(new CreateAssetCommand(
            $"CFLD-{suffix}", $"With custom field {suffix}", AssetCategory.Laptop,
            null, DateTime.UtcNow, null,
            new Dictionary<string, string> { [key] = $"PO-{suffix}" }));
        Assert.True(asset.IsSuccess, asset.Error.Message);
        Assert.Equal($"PO-{suffix}", asset.Value!.CustomFieldValues![key]);

        var detail = await Send(new GetAssetByIdQuery(asset.Value.Id));
        Assert.True(detail.IsSuccess, detail.Error.Message);
        Assert.Equal($"PO-{suffix}", detail.Value!.CustomFieldValues![key]);
    }

    [Fact]
    public async Task CreateAsset_WithoutRequiredCustomFieldValue_IsRejected()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"custom-required-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Custom Required {suffix}", $"custom-required-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var key = $"mandatory_{suffix}";
        var field = await Send(new CreateCustomFieldCommand(
            $"Mandatory {suffix}", key, CustomFieldType.Text, null, true, true, AssetCategory.Laptop));
        Assert.True(field.IsSuccess, field.Error.Message);

        var invalid = await Send(new CreateAssetCommand(
            $"REQ-{suffix}", $"Missing value {suffix}", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(invalid.IsFailure,
            "Creating an asset without a value for a required custom field must be rejected.");
        Assert.Equal("BadRequest", invalid.Error.Code);
    }
}
