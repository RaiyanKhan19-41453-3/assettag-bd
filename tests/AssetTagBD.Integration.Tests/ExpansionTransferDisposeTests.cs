using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.Assignments;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionTransferDisposeTests : IntegrationTestBase
{
    public ExpansionTransferDisposeTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid TenantId, Guid AdminId, Guid FirstId, Guid SecondId, string AdminEmail, string FirstEmail, string SecondEmail)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"td-admin-{suffix}@test.local";
        var firstEmail = $"td-first-{suffix}@test.local";
        var secondEmail = $"td-second-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Transfer Dispose {suffix}", $"transfer-dispose-{suffix}", adminEmail);
        var firstId = await SeedUserAsync(tenantId, UserRole.Employee, firstEmail);
        var secondId = await SeedUserAsync(tenantId, UserRole.Employee, secondEmail);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
        return (tenantId, adminId, firstId, secondId, adminEmail, firstEmail, secondEmail);
    }

    [Fact]
    public async Task Transfer_ClosesOldAssignmentAndLeavesExactlyOneActive()
    {
        var (tenantId, adminId, firstId, secondId, adminEmail, _, secondEmail) = await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(
            null, $"Transferable {tenantId:N}", AssetCategory.Laptop, null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var assign = await Send(new AssignAssetCommand(asset.Value!.Id, firstId, "Initial handover"));
        Assert.True(assign.IsSuccess, assign.Error.Message);

        var transferred = await Send(new TransferAssetCommand(
            asset.Value.Id, secondId, "Transferred", null, DateTime.UtcNow.AddDays(90)));
        Assert.True(transferred.IsSuccess, transferred.Error.Message);
        Assert.Equal(AssetStatus.Assigned, transferred.Value!.Status);

        var detail = await Send(new GetAssetByIdQuery(asset.Value.Id));
        Assert.True(detail.IsSuccess);
        Assert.Equal(secondEmail.Split('@')[0], detail.Value!.CurrentAssigneeName);

        using var scope = Fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var assignments = await db.Assignments
            .Where(a => a.AssetId == asset.Value.Id)
            .ToListAsync();
        Assert.Equal(2, assignments.Count);
        Assert.Single(assignments, a => a.ReturnedDate == null && a.AssignedToUserId == secondId);
        Assert.Single(assignments, a => a.ReturnedDate.HasValue && a.AssignedToUserId == firstId);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
    }

    [Fact]
    public async Task Transfer_OfDisposedAsset_ReturnsConflict()
    {
        var (tenantId, adminId, firstId, secondId, adminEmail, _, _) = await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(
            null, $"Dispose then transfer {tenantId:N}", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);

        var disposed = await Send(new DisposeAssetCommand(asset.Value!.Id, "End of life"));
        Assert.True(disposed.IsSuccess, disposed.Error.Message);
        Assert.Equal(AssetStatus.Disposed, disposed.Value!.Status);
        Assert.NotNull(disposed.Value.DisposedAt);
        Assert.NotNull(disposed.Value.DisposalReason);

        var assign = await Send(new AssignAssetCommand(asset.Value.Id, firstId, null));
        Assert.True(assign.IsFailure);
        Assert.Equal("Conflict", assign.Error.Code);

        var transfer = await Send(new TransferAssetCommand(asset.Value.Id, secondId, null, null, null));
        Assert.True(transfer.IsFailure);
        Assert.Equal("Conflict", transfer.Error.Code);

        var detail = await Send(new GetAssetByIdQuery(asset.Value.Id));
        Assert.True(detail.IsSuccess);
        Assert.Equal(AssetStatus.Disposed, detail.Value!.Status);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
    }

    [Fact]
    public async Task Dispose_WhenAssetIsAssigned_ReturnsConflict()
    {
        var (_, _, firstId, _, _, _, _) = await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(
            null, $"Assigned disposal {Guid.NewGuid():N}", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);
        Assert.True((await Send(new AssignAssetCommand(asset.Value!.Id, firstId, null))).IsSuccess);

        var disposed = await Send(new DisposeAssetCommand(asset.Value.Id, "Still in use"));
        Assert.True(disposed.IsFailure);
        Assert.Equal("Conflict", disposed.Error.Code);
    }
}

[Collection(HttpCollection.Name)]
public sealed class ExpansionDisposeRoleGateTests
{
    private readonly HttpTestFixture _fixture;

    public ExpansionDisposeRoleGateTests(HttpTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ManagerCannotDispose_ButSuperAdminCan_ThroughHttp()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var managerEmail = $"dispose-manager-{suffix}@test.local";

        // Reuse the seeded admin so the signup rate limit is not exhausted.
        var adminToken = await LoginAsync("http-admin@test.local", "Admin@123");

        var invite = await PostJsonAsync("/api/auth/register", new
        {
            fullName = "Dispose Manager",
            email = managerEmail,
            password = "Manager@123",
            role = "ITManager"
        }, adminToken);
        Assert.Equal(HttpStatusCode.OK, invite.StatusCode);

        var created = await PostJsonAsync("/api/assets", new
        {
            name = $"Disposable {suffix}",
            category = "Laptop",
            purchaseDate = "2025-01-01"
        }, adminToken);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using var doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var assetId = doc.RootElement.GetProperty("id").GetString();

        var login = await _fixture.Client.PostAsJsonAsync(
            "/api/auth/login", new { email = managerEmail, password = "Manager@123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var managerToken = (await login.Content.ReadFromJsonAsync<AuthPayload>())!.Token;

        var managerAttempt = await DisposeAsync(assetId!, managerToken);
        Assert.Equal(HttpStatusCode.Forbidden, managerAttempt.StatusCode);

        var adminAttempt = await DisposeAsync(assetId!, adminToken);
        Assert.Equal(HttpStatusCode.OK, adminAttempt.StatusCode);
    }

    private async Task<HttpResponseMessage> PostJsonAsync(string url, object payload, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _fixture.Client.SendAsync(request);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthPayload>())!.Token;
    }

    private async Task<HttpResponseMessage> DisposeAsync(string assetId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/assets/{assetId}/dispose")
        {
            Content = new StringContent("{\"reason\":\"End of life\"}", Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _fixture.Client.SendAsync(request);
    }

    private sealed record AuthPayload(string Token, string RefreshToken);
}
