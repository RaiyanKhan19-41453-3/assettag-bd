using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AssetTagBD.Integration.Tests;

[Collection(HttpCollection.Name)]
public sealed class ExpansionHttpTests
{
    private readonly HttpTestFixture _fixture;

    public ExpansionHttpTests(HttpTestFixture fixture) => _fixture = fixture;

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthPayload>())!.Token;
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

    private static HttpRequestMessage Request(
        HttpMethod method, string url, string? token = null, string? apiKey = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
        return request;
    }

    [Fact]
    public async Task Reports_XlsxAndCsv_ReturnNonEmptyFiles_AndEmployeeGets403()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginAsync("http-admin@test.local", "Admin@123");

        using (var create = Request(HttpMethod.Post, "/api/assets", adminToken))
        {
            create.Content = JsonContent.Create(new
            {
                name = $"Report asset {suffix}",
                category = "Laptop",
                purchaseDate = "2025-01-01"
            });
            var created = await _fixture.Client.SendAsync(create);
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        }

        using (var xlsxRequest = Request(HttpMethod.Get, "/api/reports/assets?format=xlsx", adminToken))
        {
            var xlsx = await _fixture.Client.SendAsync(xlsxRequest);
            Assert.Equal(HttpStatusCode.OK, xlsx.StatusCode);
            Assert.Equal(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                xlsx.Content.Headers.ContentType?.MediaType);
            var bytes = await xlsx.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 0);
            Assert.Equal((byte)'P', bytes[0]);
            Assert.Equal((byte)'K', bytes[1]);
        }

        using (var csvRequest = Request(HttpMethod.Get, "/api/reports/assets?format=csv", adminToken))
        {
            var csv = await _fixture.Client.SendAsync(csvRequest);
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            var body = await csv.Content.ReadAsStringAsync();
            Assert.Contains("Asset Tag", body);
            Assert.Contains(suffix, body);
        }

        using (var auditRequest = Request(HttpMethod.Get, "/api/reports/audit?format=csv", adminToken))
        {
            var audit = await _fixture.Client.SendAsync(auditRequest);
            Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
            Assert.Equal("text/csv", audit.Content.Headers.ContentType?.MediaType);
            Assert.False(string.IsNullOrWhiteSpace(await audit.Content.ReadAsStringAsync()));
        }

        var employeeEmail = $"report-emp-{suffix}@test.local";
        var invite = await PostJsonAsync("/api/auth/register", new
        {
            fullName = "Report Employee",
            email = employeeEmail,
            password = "Employee@123",
            role = "Employee"
        }, adminToken);
        Assert.Equal(HttpStatusCode.OK, invite.StatusCode);
        var employeeToken = await LoginAsync(employeeEmail, "Employee@123");

        using var forbiddenRequest = Request(
            HttpMethod.Get, "/api/reports/assets?format=csv", employeeToken);
        var forbidden = await _fixture.Client.SendAsync(forbiddenRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task ApiKey_AuthenticatesAssetsCall_AndIsRejectedAfterRevoke()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminToken = await LoginAsync("http-admin@test.local", "Admin@123");

        var issue = await PostJsonAsync(
            "/api/api-keys", new { name = $"ci-{suffix}" }, adminToken);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        using var issued = JsonDocument.Parse(await issue.Content.ReadAsStringAsync());
        var key = issued.RootElement.GetProperty("key").GetString()!;
        var id = issued.RootElement.GetProperty("id").GetString()!;
        Assert.StartsWith("atbd_", key);

        using (var listRequest = Request(HttpMethod.Get, "/api/api-keys", adminToken))
        {
            var list = await _fixture.Client.SendAsync(listRequest);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            var body = await list.Content.ReadAsStringAsync();
            Assert.DoesNotContain(key, body);
        }

        using (var authenticated = Request(HttpMethod.Get, "/api/assets", apiKey: key))
        {
            var ok = await _fixture.Client.SendAsync(authenticated);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using (var invalid = Request(HttpMethod.Get, "/api/assets", apiKey: $"atbd_invalid_{suffix}"))
        {
            var unauthorized = await _fixture.Client.SendAsync(invalid);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        }

        using (var revoke = Request(HttpMethod.Delete, $"/api/api-keys/{id}", adminToken))
        {
            var revoked = await _fixture.Client.SendAsync(revoke);
            Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        }

        using (var afterRevoke = Request(HttpMethod.Get, "/api/assets", apiKey: key))
        {
            var unauthorized = await _fixture.Client.SendAsync(afterRevoke);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        }
    }

    private sealed record AuthPayload(string Token, string RefreshToken);
}
