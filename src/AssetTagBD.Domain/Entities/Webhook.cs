using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class Webhook : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string SecretHash { get; set; } = string.Empty;
    public string EventsCsv { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
