namespace AssetTagBD.API.Models.Requests;

public sealed record UpdateLocationRequest(
    string Name, string? Code, string? Address, Guid? ParentId, bool IsActive);

public sealed record UpdateDepartmentRequest(string Name, string? Code, bool IsActive);

public sealed record UpdateVendorRequest(
    string Name, string? ContactEmail, string? Phone, string? Address);
