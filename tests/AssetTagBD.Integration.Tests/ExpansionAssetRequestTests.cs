using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssetTagBD.Application.Features.AssetRequests;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionAssetRequestTests : IntegrationTestBase
{
    public ExpansionAssetRequestTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid TenantId, Guid ManagerId, Guid EmployeeId, string ManagerEmail, string EmployeeEmail)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"req-admin-{suffix}@test.local";
        var managerEmail = $"req-manager-{suffix}@test.local";
        var employeeEmail = $"req-emp-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"Requests {suffix}", $"requests-{suffix}", adminEmail);
        var managerId = await SeedUserAsync(tenantId, UserRole.ITManager, managerEmail);
        var employeeId = await SeedUserAsync(tenantId, UserRole.Employee, employeeEmail);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
        return (tenantId, managerId, employeeId, managerEmail, employeeEmail);
    }

    [Fact]
    public async Task EmployeeCreatesRequest_ManagerApprovesOrRejects()
    {
        var (tenantId, managerId, employeeId, managerEmail, employeeEmail) = await ArrangeAsync();

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var first = await Send(new CreateAssetRequestCommand(
            AssetCategory.Laptop, $"Need a laptop {employeeEmail}", DateTime.UtcNow.AddDays(30), null));
        Assert.True(first.IsSuccess, first.Error.Message);
        Assert.Equal(AssetRequestStatus.Pending, first.Value!.Status);
        Assert.Equal(employeeId, first.Value.RequestedByUserId);

        var second = await Send(new CreateAssetRequestCommand(
            AssetCategory.Phone, $"Need a phone {employeeEmail}", null, null));
        Assert.True(second.IsSuccess, second.Error.Message);

        ActAs(managerId, tenantId, UserRole.ITManager, managerEmail);
        var approved = await Send(new ApproveAssetRequestCommand(first.Value.Id, "Budget OK"));
        Assert.True(approved.IsSuccess, approved.Error.Message);
        Assert.Equal(AssetRequestStatus.Approved, approved.Value!.Status);
        Assert.Equal(managerId, approved.Value.ReviewedByUserId);
        Assert.NotNull(approved.Value.ReviewedAt);

        var rejected = await Send(new RejectAssetRequestCommand(second.Value!.Id, "Not in budget"));
        Assert.True(rejected.IsSuccess, rejected.Error.Message);
        Assert.Equal(AssetRequestStatus.Rejected, rejected.Value!.Status);

        var doubleDecision = await Send(new ApproveAssetRequestCommand(second.Value.Id, null));
        Assert.True(doubleDecision.IsFailure);
        Assert.Equal("Conflict", doubleDecision.Error.Code);

        var byId = await Send(new GetAssetRequestByIdQuery(first.Value.Id));
        Assert.True(byId.IsSuccess);
        Assert.Equal(AssetRequestStatus.Approved, byId.Value!.Status);

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var employeeView = await Send(new GetAllAssetRequestsQuery());
        Assert.True(employeeView.IsSuccess);
        Assert.True(employeeView.Value!.All(x => x.RequestedByUserId == employeeId));
    }

    [Fact]
    public async Task EmployeeCannotReadAnotherEmployeesRequest()
    {
        var (tenantId, _, employeeId, _, employeeEmail) = await ArrangeAsync();
        var otherEmployeeId = await SeedUserAsync(
            tenantId, UserRole.Employee, employeeEmail.Replace("req-emp", "req-other"));

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var request = await Send(new CreateAssetRequestCommand(
            AssetCategory.Laptop, $"Private request {employeeEmail}", null, null));
        Assert.True(request.IsSuccess, request.Error.Message);

        ActAs(otherEmployeeId, tenantId, UserRole.Employee, employeeEmail.Replace("req-emp", "req-other"));
        var crossUser = await Send(new GetAssetRequestByIdQuery(request.Value!.Id));
        Assert.True(crossUser.IsFailure);
        Assert.Equal("NotFound", crossUser.Error.Code);
    }
}

[Collection(HttpCollection.Name)]
public sealed class ExpansionAssetRequestRoleGateTests
{
    private readonly HttpTestFixture _fixture;

    public ExpansionAssetRequestRoleGateTests(HttpTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Employee_CannotApproveAssetRequest_ThroughHttp()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var employeeEmail = $"req-http-emp-{suffix}@test.local";

        // Reuse the seeded admin so the signup rate limit is not exhausted.
        var adminToken = await LoginAsync("http-admin@test.local", "Admin@123");

        var invite = await PostJsonAsync("/api/auth/register", new
        {
            fullName = "Request Employee",
            email = employeeEmail,
            password = "Employee@123",
            role = "Employee"
        }, adminToken);
        Assert.Equal(HttpStatusCode.OK, invite.StatusCode);

        var employeeToken = await LoginAsync(employeeEmail, "Employee@123");

        var create = await PostJsonAsync("/api/asset-requests", new
        {
            category = "Laptop",
            description = $"Http request {suffix}"
        }, employeeToken);
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var requestId = doc.RootElement.GetProperty("id").GetString();

        var forbidden = await PostWithTokenAsync(
            $"/api/asset-requests/{requestId}/approve", employeeToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var allowed = await PostWithTokenAsync(
            $"/api/asset-requests/{requestId}/approve", adminToken);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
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

    private async Task<HttpResponseMessage> PostWithTokenAsync(string url, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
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

    private sealed record AuthPayload(string Token, string RefreshToken);
}
