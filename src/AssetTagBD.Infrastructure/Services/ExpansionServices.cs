using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using ClosedXML.Excel;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AssetTagBD.Infrastructure.Services;

/// <summary>Ambient tenant for background work; flows across await boundaries.</summary>
public sealed class TenantOverride : ITenantOverride
{
    private static readonly AsyncLocal<Guid?> Current = new();
    public Guid? TenantId => Current.Value;
    public void Set(Guid? tenantId) => Current.Value = tenantId;
}

public sealed class ReportWriter : IReportWriter
{
    public byte[] ToXlsx(ReportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(ClosedXML.Excel.XLHelper.CreateSafeSheetName(table.SheetName));
        for (var column = 0; column < table.Headers.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = table.Headers[column];
        }
        sheet.Row(1).Style.Font.Bold = true;
        for (var row = 0; row < table.Rows.Count; row++)
        {
            for (var column = 0; column < table.Rows[row].Count; column++)
            {
                var cell = sheet.Cell(row + 2, column + 1);
                cell.Value = Sanitize(table.Rows[row][column]);
            }
        }
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public byte[] ToCsv(ReportTable table)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', table.Headers.Select(Escape)));
        foreach (var row in table.Rows)
        {
            builder.AppendLine(string.Join(',', row.Select(Escape)));
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    /// <summary>Prevents spreadsheet formula injection in both CSV and XLSX.</summary>
    private static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var first = value[0];
        return first is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
            ? "'" + value
            : value;
    }

    private static string Escape(string? value)
    {
        var sanitized = Sanitize(value);
        if (sanitized.Length == 0) return string.Empty;
        var needsQuotes = sanitized.Contains(',') || sanitized.Contains('"') ||
                          sanitized.Contains('\n') || sanitized.Contains('\r');
        var escaped = sanitized.Replace("\"", "\"\"");
        return needsQuotes ? $"\"{escaped}\"" : escaped;
    }
}

/// <summary>RFC 6238 TOTP with a ±1 step window for clock drift.</summary>
public sealed class TotpService : ITotpService
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        var result = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bits += 8;
            while (bits >= 5)
            {
                result.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) result.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return result.ToString();
    }

    public string BuildProvisioningUri(string email, string secret)
    {
        var label = Uri.EscapeDataString($"AssetTag BD:{email}");
        return $"otpauth://totp/{label}?secret={secret}&issuer=AssetTagBD&algorithm=SHA1&digits=6&period=30";
    }

    public bool Verify(string secret, string code)
    {
        if (string.IsNullOrWhiteSpace(secret) || code.Length != 6 ||
            !code.All(char.IsDigit)) return false;

        var counter = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds / 30;
        for (var offset = -1; offset <= 1; offset++)
        {
            var expected = Compute(secret, counter + offset);
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(code)))
            {
                return true;
            }
        }
        return false;
    }

    private static string Compute(string secret, long counter)
    {
        var key = Decode(secret);
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(bytes);
        var index = hash[^1] & 0x0F;
        var binary = ((hash[index] & 0x7F) << 24) |
                     (hash[index + 1] << 16) |
                     (hash[index + 2] << 8) |
                     hash[index + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] Decode(string secret)
    {
        var result = new List<byte>();
        var buffer = 0;
        var bits = 0;
        foreach (var character in secret.Trim().ToUpperInvariant())
        {
            var value = Alphabet.IndexOf(character);
            if (value < 0) continue;
            buffer = (buffer << 5) | value;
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

public sealed class WebhookSigner : IWebhookSigner
{
    public string Sign(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}

/// <summary>Writes an outbox row into the caller's DbContext so it commits atomically
/// with the command. The worker delivers it later, with retries.</summary>
public sealed class OutboxWriter : IOutboxWriter
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public OutboxWriter(AppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task EnqueueAsync(string eventType, object payload, CancellationToken cancellationToken = default)
    {
        await _db.OutboxMessages.AddAsync(new OutboxMessage
        {
            TenantId = _currentUser.TenantId ?? Guid.Empty,
            EventType = eventType,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(payload),
            OccurredAt = DateTime.UtcNow
        }, cancellationToken);
    }
}
