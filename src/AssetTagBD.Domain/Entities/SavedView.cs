using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class SavedView : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string FiltersJson { get; set; } = "{}";
    public bool IsShared { get; set; }
}
