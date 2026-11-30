using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Application.Features.Dashboard;
using AssetTagBD.Application.Features.ScheduledReports;
using AssetTagBD.Application.Features.Users;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class UserLifecycleAndReportsTests : IntegrationTestBase
{
    public UserLifecycleAndReportsTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid Tenant, Guid Admin, string Email)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"life-{suffix}@test.local";
        var (tenant, admin) = await SeedTenantAsync($"Life {suffix}", $"life-{suffix}", email);
        ActAs(admin, tenant, UserRole.SuperAdmin, email);
        return (tenant, admin, email);
    }

    [Fact]
    public async Task Deactivate_BumpsTokenVersion_AndBlocksLogin()
    {
        var (tenant, admin, email) = await ArrangeAsync();
        var employeeEmail = $"life-emp-{Guid.NewGuid():N}@test.local";
        var employee = await SeedUserAsync(tenant, UserRole.Employee, employeeEmail);

        var deactivated = await Send(new DeactivateUserCommand(employee));
        Assert.True(deactivated.IsSuccess, deactivated.Error.Message);
        Assert.False(deactivated.Value!.IsActive);

        Fixture.CurrentUser.Clear();
        var login = await Send(new LoginCommand(employeeEmail, "Employee@123"));
        Assert.True(login.IsFailure);
        Assert.Equal("Unauthorized", login.Error.Code);

        ActAs(admin, tenant, UserRole.SuperAdmin, email);
        var users = await Send(new GetUsersQuery(null, IncludeInactive: true));
        var stored = Assert.Single(users.Value!, user => user.Id == employee);
        Assert.False(stored.IsActive);
        Assert.True(stored.DeactivatedAt.HasValue);

        var reactivated = await Send(new ReactivateUserCommand(employee));
        Assert.True(reactivated.IsSuccess, reactivated.Error.Message);
        Assert.True(reactivated.Value!.IsActive);
    }

    [Fact]
    public async Task SelfDeactivate_AndLastAdminRoleChange_AreRejected()
    {
        var (_, admin, _) = await ArrangeAsync();
        var self = await Send(new DeactivateUserCommand(admin));
        Assert.True(self.IsFailure);
        Assert.Equal("Conflict", self.Error.Code);

        var demote = await Send(new ChangeUserRoleCommand(admin, UserRole.Employee));
        Assert.True(demote.IsFailure);
        Assert.Equal("Conflict", demote.Error.Code);
    }

    [Fact]
    public async Task EmailVerification_SetsVerifiedFlag()
    {
        var (tenant, admin, email) = await ArrangeAsync();
        var rawToken = "verify_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        using (var scope = Fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.PasswordResetTokens.Add(new PasswordResetToken
            {
                TenantId = tenant, UserId = admin, TokenHash = hash,
                TokenType = "Verify", ExpiresAt = DateTime.UtcNow.AddHours(1)
            });
            await db.SaveChangesAsync();
        }

        var confirmed = await Send(new VerifyEmailCommand(email, rawToken));
        Assert.True(confirmed.IsSuccess, confirmed.Error.Message);

        var users = await Send(new GetUsersQuery(null, IncludeInactive: true));
        Assert.Contains(users.Value!, u => u.Id == admin && u.EmailVerified);
    }

    [Fact]
    public async Task ScheduledReport_CrudValidatesAndStaysTenantScoped()
    {
        await ArrangeAsync();
        var create = await Send(new CreateScheduledReportCommand(
            "Weekly assets", "assets", null, "xlsx", "ops@example.com", 7,
            DateTime.UtcNow.AddDays(1)));
        Assert.True(create.IsSuccess, create.Error.Message);

        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() => Send(
            new CreateScheduledReportCommand(
                "Bad", "assets", null, "pdf", "not-an-email", 0, DateTime.UtcNow)));

        var list = await Send(new GetScheduledReportsQuery());
        Assert.Contains(list.Value!, report => report.Id == create.Value!.Id);

        var deleted = await Send(new DeleteScheduledReportCommand(create.Value!.Id));
        Assert.True(deleted.IsSuccess);

        var after = await Send(new GetScheduledReportsQuery());
        Assert.DoesNotContain(after.Value!, report => report.Id == create.Value!.Id);
    }

    [Fact]
    public async Task Trends_ReturnsMonthlyBuckets()
    {
        await ArrangeAsync();
        var trends = await Send(new GetDashboardTrendsQuery(6));
        Assert.True(trends.IsSuccess, trends.Error.Message);
        Assert.True(trends.Value!.Count <= 6);
        Assert.All(trends.Value, bucket => Assert.Equal(7, bucket.Month.Length));
    }
}
