namespace AssetTagBD.Application.DTOs.Auth;

/// <summary>Enrollment response. The TOTP secret is deliberately never returned.</summary>
public sealed record TwoFactorEnrollmentDto(
    string ProvisioningUri,
    string? QrCodeUri = null,
    string? QrCodeBase64 = null,
    string? ManualEntryKey = null,
    IReadOnlyList<string>? RecoveryCodes = null);
