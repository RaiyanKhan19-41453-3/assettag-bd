using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class TenantPlan : BaseEntity
{
    public Guid TenantId { get; set; }
    public string PlanName { get; set; } = "Starter";
    public int MaxUsers { get; set; } = 25;
    public int MaxAssets { get; set; } = 250;
    public decimal MonthlyPriceBdt { get; set; }
    public bool IsActive { get; set; } = true;
}
