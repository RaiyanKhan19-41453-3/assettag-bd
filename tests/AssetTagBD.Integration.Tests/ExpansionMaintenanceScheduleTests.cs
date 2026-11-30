using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.MaintenanceSchedules;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionMaintenanceScheduleTests : IntegrationTestBase
{
    public ExpansionMaintenanceScheduleTests(TestFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Schedule_CreateThenGenerate_CreatesTicketWithDueDate_AndIsIdempotent()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"schedule-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Schedules {suffix}", $"schedules-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var asset = await Send(new CreateAssetCommand(
            $"SCH-{suffix}", $"Scheduled {suffix}", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var rawDue = DateTime.UtcNow.AddDays(1);
        var due = new DateTime(rawDue.Year, rawDue.Month, rawDue.Day,
            rawDue.Hour, rawDue.Minute, rawDue.Second, DateTimeKind.Utc);
        var created = await Send(new CreateMaintenanceScheduleCommand(
            asset.Value!.Id, $"Annual check {suffix}", 30, due));
        Assert.True(created.IsSuccess, created.Error.Message);
        var scheduleId = created.Value!.Id;
        Assert.Equal(due, created.Value.NextDueDate);

        var schedules = await Send(new GetMaintenanceSchedulesQuery(asset.Value.Id));
        Assert.True(schedules.IsSuccess);
        Assert.Contains(schedules.Value!, x => x.Id == scheduleId);

        var first = await Send(new GenerateMaintenanceTicketCommand(scheduleId));
        Assert.True(first.IsSuccess, first.Error.Message);
        Assert.Equal(MaintenanceStatus.Reported, first.Value!.Status);
        Assert.Equal(scheduleId, first.Value.ScheduleId);
        Assert.Equal(created.Value.NextDueDate, first.Value.DueDate);
        Assert.Equal(asset.Value.AssetTag, first.Value.AssetTag);

        var afterFirst = await Send(new GetMaintenanceSchedulesQuery(asset.Value.Id));
        var stored = afterFirst.Value!.Single(x => x.Id == scheduleId);
        Assert.NotNull(stored.LastGeneratedAt);
        Assert.Equal(created.Value.NextDueDate.AddDays(30), stored.NextDueDate);

        var assetAfter = await Send(new GetAssetByIdQuery(asset.Value.Id));
        Assert.Equal(AssetStatus.UnderMaintenance, assetAfter.Value!.Status);

        var second = await Send(new GenerateMaintenanceTicketCommand(scheduleId));
        Assert.True(second.IsSuccess, second.Error.Message);
        Assert.Equal(first.Value.Id, second.Value!.Id);

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.MaintenanceLogs.CountAsync(x => x.AssetId == asset.Value.Id));
    }

    [Fact]
    public async Task Generate_ForMissingSchedule_ReturnsNotFound()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"schedule-missing-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Schedules Missing {suffix}", $"schedules-missing-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);

        var missing = await Send(new GenerateMaintenanceTicketCommand(Guid.NewGuid()));
        Assert.True(missing.IsFailure);
        Assert.Equal("NotFound", missing.Error.Code);
    }
}
