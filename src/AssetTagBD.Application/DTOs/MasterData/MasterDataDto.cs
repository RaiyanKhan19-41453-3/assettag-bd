using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.MasterData;

public sealed record LocationDto(
    Guid Id,
    string Name,
    string? Code,
    string? Address,
    Guid? ParentId,
    bool IsActive)
{
    public static LocationDto FromEntity(Location entity) =>
        new(entity.Id, entity.Name, entity.Code, entity.Address, entity.ParentId, entity.IsActive);
}

public sealed record DepartmentDto(Guid Id, string Name, string? Code, bool IsActive)
{
    public static DepartmentDto FromEntity(Department entity) =>
        new(entity.Id, entity.Name, entity.Code, entity.IsActive);
}

public sealed record VendorDto(
    Guid Id,
    string Name,
    string? ContactEmail,
    string? Phone,
    string? Address)
{
    public static VendorDto FromEntity(Vendor entity) =>
        new(entity.Id, entity.Name, entity.ContactEmail, entity.Phone, entity.Address);
}
