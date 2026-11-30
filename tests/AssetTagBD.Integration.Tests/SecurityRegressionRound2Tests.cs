using System.Web;
using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.Assignments;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Application.Features.Integrations;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Services;

namespace AssetTagBD.Integration.Tests;

[Collection(DatabaseCollection.Name)]
public sealed class SecurityRegressionRound2Tests : IntegrationTestBase
{
    public SecurityRegressionRound2Tests(TestFixture fixture) : base(fixture) { }

    private async Task<(Guid Tenant, Guid Admin, string Email, Guid Employee)> ArrangeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"sec2-{suffix}@test.local";
        var (tenant, admin) = await SeedTenantAsync($"Sec2 {suffix}", $"sec2-{suffix}", email);
        var employee = await SeedUserAsync(tenant, UserRole.Employee, $"sec2-emp-{suffix}@test.local");
        ActAs(admin, tenant, UserRole.SuperAdmin, email);
        return (tenant, admin, email, employee);
    }

    [Fact]
    public async Task TwoFactor_IsEnforcedAtLogin()
    {
        var (_, _, email, _) = await ArrangeAsync();
        var enroll = await Send(new EnrollTwoFactorCommand());
        Assert.True(enroll.IsSuccess, enroll.Error.Message);

        var uri = new Uri(enroll.Value!.ProvisioningUri);
        var secret = HttpUtility.ParseQueryString(uri.Query).Get("secret")!;
        var totp = new TotpService();
        var code = CurrentTotp(secret);

        var verify = await Send(new VerifyTwoFactorCommand(code));
        Assert.True(verify.IsSuccess, verify.Error.Message);
        Assert.True(verify.Value!.TwoFactorEnabled);

        Fixture.CurrentUser.Clear();
        var withoutCode = await Send(new LoginCommand(email, "Admin@123"));
        Assert.True(withoutCode.IsFailure);
        Assert.Contains("two-factor", withoutCode.Error.Message, StringComparison.OrdinalIgnoreCase);

        var withCode = await Send(new LoginCommand(email, "Admin@123", CurrentTotp(secret)));
        Assert.True(withCode.IsSuccess, withCode.Error.Message);
    }

    [Fact]
    public void WebhookUrlValidator_RejectsPrivateAndMetadataHosts()
    {
        Assert.False(WebhookUrlValidator.IsValid("https://127.0.0.1:8080/health/live"));
        Assert.False(WebhookUrlValidator.IsValid("https://169.254.169.254/latest/meta-data/"));
        Assert.False(WebhookUrlValidator.IsValid("https://10.0.0.5/internal"));
        Assert.True(WebhookUrlValidator.IsValid("https://example.com/hook"));
    }

    [Fact]
    public async Task Transfer_RejectsNonEmployeeTarget()
    {
        var (_, admin, _, employee) = await ArrangeAsync();
        var asset = await Send(new CreateAssetCommand(null, "Transfer target", AssetCategory.Laptop,
            null, DateTime.UtcNow, null));
        Assert.True(asset.IsSuccess, asset.Error.Message);
        var assign = await Send(new AssignAssetCommand(asset.Value!.Id, employee, null));
        Assert.True(assign.IsSuccess, assign.Error.Message);

        var transfer = await Send(new TransferAssetCommand(asset.Value.Id, admin, null, null, null));
        Assert.True(transfer.IsFailure);
        Assert.Equal("Conflict", transfer.Error.Code);
    }

    [Fact]
    public async Task VerifyToken_IsNotAcceptedAsPasswordReset()
    {
        var (_, _, email, _) = await ArrangeAsync();
        var reset = await Send(new ResetPasswordCommand(email, "verify_abc", "NewPassword@123"));
        Assert.True(reset.IsFailure);
        Assert.Equal("BadRequest", reset.Error.Code);
    }

    private static string CurrentTotp(string secret)
    {
        var counter = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds / 30;
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        using var hmac = new System.Security.Cryptography.HMACSHA1(Decode(secret));
        var hash = hmac.ComputeHash(bytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) |
                     (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] Decode(string secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var character in secret)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;
            if (bits >= 8)
            {
                result.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }
        return result.ToArray();
    }
}
