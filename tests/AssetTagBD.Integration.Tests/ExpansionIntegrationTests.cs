using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Application.Features.Integrations;
using AssetTagBD.Application.Features.SavedViews;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class ExpansionIntegrationTests : IntegrationTestBase
{
    public ExpansionIntegrationTests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid TenantId, Guid AdminId, string AdminEmail)> ArrangeAsync(string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{prefix}-{suffix}@test.local";
        var (tenantId, adminId) = await SeedTenantAsync(
            $"{prefix} {suffix}", $"{prefix}-{suffix}", email);
        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
        return (tenantId, adminId, email);
    }

    [Fact]
    public async Task IssueApiKey_ReturnsRawKeyOnce_AndStoresOnlyItsHash()
    {
        var (tenantId, adminId, email) = await ArrangeAsync("apikey");

        var issued = await Send(new IssueApiKeyCommand($"integration-{tenantId:N}"));
        Assert.True(issued.IsSuccess, issued.Error.Message);
        var rawKey = issued.Value!.Key;
        Assert.StartsWith("atbd_", rawKey);

        var expectedHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(rawKey))).ToLowerInvariant();
        using (var scope = Fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.ApiKeys.SingleAsync(x => x.Id == issued.Value.Id);
            Assert.Equal(expectedHash, stored.KeyHash);
            Assert.NotEqual(rawKey, stored.KeyHash);
            Assert.Equal(rawKey[5..13], stored.Prefix);
        }

        var listed = await Send(new GetApiKeysQuery());
        Assert.True(listed.IsSuccess);
        var summary = listed.Value!.Single(x => x.Id == issued.Value.Id);
        Assert.Equal(issued.Value.Prefix, summary.Prefix);
        Assert.Null(summary.RevokedAt);

        var revoked = await Send(new RevokeApiKeyCommand(issued.Value.Id));
        Assert.True(revoked.IsSuccess, revoked.Error.Message);
        var afterRevoke = await Send(new GetApiKeysQuery());
        Assert.NotNull(afterRevoke.Value!.Single(x => x.Id == issued.Value.Id).RevokedAt);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
    }

    [Fact]
    public async Task SavedViews_CreateListDelete_AndEnforceOwnership()
    {
        var (tenantId, adminId, adminEmail) = await ArrangeAsync("views");
        var employeeEmail = $"views-emp-{tenantId:N}@test.local";
        var employeeId = await SeedUserAsync(tenantId, UserRole.Employee, employeeEmail);

        var created = await Send(new CreateSavedViewCommand(
            $"My laptop view {tenantId:N}", "{\"status\":\"Available\"}"));
        Assert.True(created.IsSuccess, created.Error.Message);
        var id = created.Value!.Id;

        var list = await Send(new GetSavedViewsQuery());
        Assert.True(list.IsSuccess);
        Assert.Contains(list.Value!, x => x.Id == id);

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var crossUserDelete = await Send(new DeleteSavedViewCommand(id));
        Assert.True(crossUserDelete.IsFailure);
        Assert.Equal("NotFound", crossUserDelete.Error.Code);
        var employeeViews = await Send(new GetSavedViewsQuery());
        Assert.DoesNotContain(employeeViews.Value!, x => x.Id == id);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
        var shared = await Send(new CreateSavedViewCommand(
            $"Shared view {tenantId:N}", "{}", true));
        Assert.True(shared.IsSuccess, shared.Error.Message);

        ActAs(employeeId, tenantId, UserRole.Employee, employeeEmail);
        var withShared = await Send(new GetSavedViewsQuery());
        Assert.Contains(withShared.Value!, x => x.Id == shared.Value!.Id);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, adminEmail);
        var deleted = await Send(new DeleteSavedViewCommand(id));
        Assert.True(deleted.IsSuccess, deleted.Error.Message);
        var secondDelete = await Send(new DeleteSavedViewCommand(id));
        Assert.Equal("NotFound", secondDelete.Error.Code);
    }

    [Fact]
    public async Task TwoFactor_EnrollRejectsInvalidCode_AndEnablesWithValidCode()
    {
        var (tenantId, adminId, email) = await ArrangeAsync("totp");

        var enroll = await Send(new EnrollTwoFactorCommand());
        Assert.True(enroll.IsSuccess, enroll.Error.Message);
        Assert.StartsWith("otpauth://totp/", enroll.Value!.ProvisioningUri);
        var secret = ExtractSecret(enroll.Value.ProvisioningUri);

        using var scope = Fixture.Services.CreateScope();
        var totpService = scope.ServiceProvider.GetRequiredService<ITotpService>();
        var validCode = ComputeTotp(secret, CurrentCounter());
        Assert.True(totpService.Verify(secret, validCode));

        var badCode = validCode == "000000" ? "111111" : "000000";
        var invalid = await Send(new VerifyTwoFactorCommand(badCode));
        Assert.True(invalid.IsFailure);
        Assert.Equal("BadRequest", invalid.Error.Code);

        var verified = await Send(new VerifyTwoFactorCommand(validCode));
        Assert.True(verified.IsSuccess, verified.Error.Message);
        Assert.True(verified.Value!.TwoFactorEnabled);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(x => x.Id == adminId);
        Assert.True(user.TwoFactorEnabled);
        Assert.Equal(secret, user.TwoFactorSecret);

        var disabled = await Send(new DisableTwoFactorCommand(validCode));
        Assert.True(disabled.IsSuccess, disabled.Error.Message);
        Assert.False(disabled.Value!.TwoFactorEnabled);

        ActAs(adminId, tenantId, UserRole.SuperAdmin, email);
    }

    private static string ExtractSecret(string provisioningUri)
    {
        var query = provisioningUri.Split('?', 2)[1];
        return query.Split('&')
            .Select(part => part.Split('=', 2))
            .First(pair => pair[0] == "secret")[1];
    }

    private static long CurrentCounter() =>
        (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds / 30;

    private static string ComputeTotp(string secret, long counter)
    {
        var key = DecodeBase32(secret);
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(bytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) |
                     (hash[offset + 1] << 16) |
                     (hash[offset + 2] << 8) |
                     hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] DecodeBase32(string secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new List<byte>();
        var buffer = 0;
        var bits = 0;
        foreach (var raw in secret.ToUpperInvariant())
        {
            if (raw == '=') break;
            var index = alphabet.IndexOf(raw);
            if (index < 0) continue;
            buffer = ((buffer << 5) | index) & 0xFFFFFF;
            bits += 5;
            if (bits < 8) continue;
            result.Add((byte)((buffer >> (bits - 8)) & 0xFF));
            bits -= 8;
        }
        return result.ToArray();
    }
}
