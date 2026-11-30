using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.AuditCampaigns;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionAuditCampaignTests : IntegrationTestBase
{
    public ExpansionAuditCampaignTests(TestFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Campaign_Lifecycle_CountsAreIdempotent_AndCrossTenantReadIsNotFound()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"campaign-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Campaign {suffix}", $"campaign-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var created = await Send(new CreateAuditCampaignCommand($"Audit {suffix}", null, "Quarterly count"));
        Assert.True(created.IsSuccess, created.Error.Message);
        Assert.Equal(AuditCampaignStatus.Draft, created.Value!.Status);
        var id = created.Value.Id;

        var started = await Send(new StartAuditCampaignCommand(id));
        Assert.True(started.IsSuccess, started.Error.Message);
        Assert.Equal(AuditCampaignStatus.InProgress, started.Value!.Status);

        var secondStart = await Send(new StartAuditCampaignCommand(id));
        Assert.True(secondStart.IsFailure);
        Assert.Equal("Conflict", secondStart.Error.Code);

        var tag = $"AUD-{suffix}";
        var asset = await Send(new CreateAssetCommand(
            tag, $"Counted {suffix}", AssetCategory.Laptop, null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var firstCount = await Send(new RecordAuditCountCommand(
            id, tag, AuditItemStatus.Found, "Present"));
        Assert.True(firstCount.IsSuccess, firstCount.Error.Message);

        var secondCount = await Send(new RecordAuditCountCommand(
            id, tag.ToLowerInvariant(), AuditItemStatus.Found, "Recounted"));
        Assert.True(secondCount.IsSuccess, secondCount.Error.Message);
        Assert.Equal(firstCount.Value!.Id, secondCount.Value!.Id);

        var detail = await Send(new GetAuditCampaignByIdQuery(id));
        Assert.True(detail.IsSuccess, detail.Error.Message);
        Assert.Single(detail.Value!.Items);
        Assert.Equal(1, detail.Value.Campaign.TotalItems);
        Assert.Equal(1, detail.Value.Campaign.CountedItems);
        Assert.Equal(0, detail.Value.Campaign.MissingItems);

        var completed = await Send(new CompleteAuditCampaignCommand(id));
        Assert.True(completed.IsSuccess, completed.Error.Message);
        Assert.Equal(AuditCampaignStatus.Completed, completed.Value!.Status);
        Assert.NotNull(completed.Value.CompletedAt);

        var otherEmail = $"campaign-other-{suffix}@test.local";
        var (otherTenant, otherAdmin) = await SeedTenantAsync(
            $"Campaign Other {suffix}", $"campaign-other-{suffix}", otherEmail);
        ActAs(otherAdmin, otherTenant, UserRole.SuperAdmin, otherEmail);
        var crossTenant = await Send(new GetAuditCampaignByIdQuery(id));
        Assert.True(crossTenant.IsFailure);
        Assert.Equal("NotFound", crossTenant.Error.Code);
    }

    [Fact]
    public async Task Count_OnDraftCampaign_IsRejectedWithConflict()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"draft-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Draft {suffix}", $"draft-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var campaign = await Send(new CreateAuditCampaignCommand($"Draft {suffix}"));
        Assert.True(campaign.IsSuccess, campaign.Error.Message);

        var asset = await Send(new CreateAssetCommand(
            $"DRAFT-{suffix}", $"Draft asset {suffix}", AssetCategory.Other,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var count = await Send(new RecordAuditCountCommand(
            campaign.Value!.Id, asset.Value!.AssetTag, AuditItemStatus.Found, null));
        Assert.True(count.IsFailure);
        Assert.Equal("Conflict", count.Error.Code);
    }
}
