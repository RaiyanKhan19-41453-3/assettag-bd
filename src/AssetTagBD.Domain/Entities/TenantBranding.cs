using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class TenantBranding : BaseEntity
{
    public Guid TenantId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string? LogoDataUrl { get; set; }
    public string PrimaryColor { get; set; } = "#2563eb";
    public string? EmailFooterHtml { get; set; }
}
