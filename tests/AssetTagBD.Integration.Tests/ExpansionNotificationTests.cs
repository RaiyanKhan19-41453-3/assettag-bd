using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Features.Notifications;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionNotificationTests : IntegrationTestBase
{
    public ExpansionNotificationTests(TestFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Notifications_ListUnreadCountMarkRead_AndIsolateBetweenUsers()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"notif-admin-{suffix}@test.local";
        var employeeEmail = $"notif-emp-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Notifications {suffix}", $"notifications-{suffix}", adminEmail);
        var employeeId = await SeedUserAsync(tenantId, UserRole.Employee, employeeEmail);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);

        var adminNotification = new Notification
        {
            TenantId = tenantId,
            UserId = adminId,
            Title = $"Admin alert {suffix}",
            Body = "For the admin only",
            Type = NotificationType.System,
            CreatedAt = DateTime.UtcNow
        };
        var employeeNotification = new Notification
        {
            TenantId = tenantId,
            UserId = employeeId,
            Title = $"Employee alert {suffix}",
            Body = "For the employee only",
            Type = NotificationType.Request,
            CreatedAt = DateTime.UtcNow
        };
        var tenantWide = new Notification
        {
            TenantId = tenantId,
            UserId = null,
            Title = $"Tenant alert {suffix}",
            Body = "For everyone",
            Type = NotificationType.System,
            CreatedAt = DateTime.UtcNow
        };

        using (var scope = Fixture.Services.CreateScope())
        {
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await notifications.AddRangeAsync([adminNotification, employeeNotification, tenantWide]);
            await unitOfWork.SaveChangesAsync();
        }

        var list = await Send(new GetNotificationsQuery(1, 20));
        Assert.True(list.IsSuccess, list.Error.Message);
        Assert.Contains(list.Value!.Items, x => x.Id == adminNotification.Id);
        Assert.Contains(list.Value.Items, x => x.Id == tenantWide.Id);
        Assert.DoesNotContain(list.Value.Items, x => x.Id == employeeNotification.Id);

        var unread = await Send(new GetUnreadNotificationCountQuery());
        Assert.True(unread.IsSuccess);
        Assert.Equal(2, unread.Value!.UnreadCount);

        var marked = await Send(new MarkNotificationReadCommand(adminNotification.Id));
        Assert.True(marked.IsSuccess, marked.Error.Message);
        Assert.True(marked.Value);

        var afterMark = await Send(new GetUnreadNotificationCountQuery());
        Assert.Equal(1, afterMark.Value!.UnreadCount);

        var again = await Send(new MarkNotificationReadCommand(adminNotification.Id));
        Assert.True(again.IsFailure);
        Assert.Equal("NotFound", again.Error.Code);

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var crossUser = await Send(new MarkNotificationReadCommand(adminNotification.Id));
        Assert.True(crossUser.IsFailure);
        Assert.Equal("NotFound", crossUser.Error.Code);

        var employeeList = await Send(new GetNotificationsQuery(1, 20));
        Assert.Contains(employeeList.Value!.Items, x => x.Id == employeeNotification.Id);
        Assert.DoesNotContain(employeeList.Value.Items, x => x.Id == adminNotification.Id);

        var allRead = await Send(new MarkAllNotificationsReadCommand());
        Assert.True(allRead.IsSuccess, allRead.Error.Message);
        Assert.Equal(2, allRead.Value);
        Assert.Equal(0, (await Send(new GetUnreadNotificationCountQuery())).Value!.UnreadCount);
    }
}
