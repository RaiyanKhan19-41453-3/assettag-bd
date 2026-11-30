namespace AssetTagBD.Application.DTOs.Platform;

public sealed record RetentionPolicyDto(
    Guid Id,
    string EntityType,
    int RetentionDays,
    bool IsActive);

public sealed record TenantPlanDto(
    Guid Id,
    string PlanName,
    int MaxUsers,
    int MaxAssets,
    decimal MonthlyPriceBdt,
    bool IsActive);

public sealed record TenantBrandingDto(
    Guid Id,
    string CompanyName,
    string? LogoDataUrl,
    string PrimaryColor,
    string? EmailFooterHtml);
