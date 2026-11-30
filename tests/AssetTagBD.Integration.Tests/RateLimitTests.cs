using System.Net;
using System.Net.Http.Json;

namespace AssetTagBD.Integration.Tests;

[Collection(HttpCollection.Name)]
public sealed class RateLimitTests
{
    private readonly HttpTestFixture _fixture;

    public RateLimitTests(HttpTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ForgotPassword_IsThrottledAcrossRequests()
    {
        // 5 per hour per client IP, independent of the per-email in-process throttle.
        HttpStatusCode last = default;
        for (var i = 0; i < 6; i++)
        {
            var response = await _fixture.Client.PostAsJsonAsync(
                "/api/auth/forgot-password",
                new { email = $"throttle-{Guid.NewGuid():N}@test.local" });
            last = response.StatusCode;
            if (last == HttpStatusCode.TooManyRequests) break;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }
}
