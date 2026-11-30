using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Services;

namespace AssetTagBD.Integration.Tests;

/// <summary>Pure unit tests — no database required.</summary>
public sealed class InfrastructureServiceTests
{
    [Fact]
    public void Totp_ProducesAUrlSafeSecretAndProvisioningUri()
    {
        var totp = new TotpService();
        var secret = totp.GenerateSecret();
        Assert.Equal(32, secret.Length);
        Assert.All(secret, c => Assert.Contains(c, "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"));
        Assert.Contains("otpauth://totp/", totp.BuildProvisioningUri("user@test.local", secret));
    }

    [Fact]
    public void Totp_AcceptsACurrentCodeAndRejectsGarbage()
    {
        var totp = new TotpService();
        var secret = totp.GenerateSecret();
        var counter = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds / 30;
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        using var hmac = new HMACSHA1(DecodeBase32(secret));
        var hash = hmac.ComputeHash(bytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) |
                     (hash[offset + 2] << 8) | hash[offset + 3];
        var code = (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

        Assert.True(totp.Verify(secret, code));
        Assert.False(totp.Verify(secret, "not-a-code"));
        Assert.False(totp.Verify(secret, "0000000"));
    }

    [Fact]
    public void ReportWriter_EscapesCsvAndWritesXlsx()
    {
        var writer = new ReportWriter();
        var table = new ReportTable("Assets",
            new[] { "Name", "Notes" },
            new[] { new[] { "Dell, Latitude", "said \"hello\"" } });

        var csv = Encoding.UTF8.GetString(writer.ToCsv(table));
        Assert.Contains("\"Dell, Latitude\"", csv);
        Assert.Contains("\"said \"\"hello\"\"\"", csv);

        var xlsx = writer.ToXlsx(table);
        Assert.Equal((byte)'P', xlsx[0]);
        Assert.Equal((byte)'K', xlsx[1]);
    }

    [Fact]
    public void WebhookSigner_MatchesIndependentHmacSha256()
    {
        var payload = "{\"event\":\"AssetCreated\"}";
        var secret = "signing-secret";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        Assert.Equal(expected, new WebhookSigner().Sign(payload, secret));
    }

    private static byte[] DecodeBase32(string secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new List<byte>();
        var buffer = 0;
        var bits = 0;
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
