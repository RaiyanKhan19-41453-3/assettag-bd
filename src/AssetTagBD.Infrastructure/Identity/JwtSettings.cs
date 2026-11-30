namespace AssetTagBD.Infrastructure.Identity;

/// <summary>Bound from the "Jwt" section of appsettings / environment variables.</summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Secret { get; set; } = string.Empty;

    public string Issuer { get; set; } = "AssetTagBD";

    public string Audience { get; set; } = "AssetTagBD";

    public int ExpiryMinutes { get; set; } = 480;

    /// <summary>kid written into issued JWTs. Default "v1" keeps existing tokens valid.</summary>
    public string KeyId { get; set; } = "v1";

    /// <summary>Optional retired signing key, accepted only for tokens carrying PreviousKeyId.</summary>
    public string? PreviousSecret { get; set; }

    public string PreviousKeyId { get; set; } = "v0";
}
