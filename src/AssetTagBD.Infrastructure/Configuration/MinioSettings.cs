namespace AssetTagBD.Infrastructure.Configuration;

/// <summary>S3-compatible object storage settings. The secret is read through
/// SecretReader so it can be supplied as a mounted file in production.</summary>
public sealed class MinioSettings
{
    public const string SectionName = "Minio";

    public string Endpoint { get; set; } = "http://minio:9000";
    public string AccessKey { get; set; } = "minioadmin";
    public string SecretKey { get; set; } = "minioadmin";
    public string Bucket { get; set; } = "assettagbd";
    public bool UseSsl { get; set; }

    /// <summary>Public base URL used to generate pre-signed download URLs.</summary>
    public string? PublicEndpoint { get; set; }
}
