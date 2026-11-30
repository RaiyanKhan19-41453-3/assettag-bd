using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.Features.Assets;

public sealed class AssetLookups
{
    private readonly ILocationRepository _locations;
    private readonly IDepartmentRepository _departments;
    private readonly IVendorRepository _vendors;

    public AssetLookups(
        ILocationRepository locations,
        IDepartmentRepository departments,
        IVendorRepository vendors)
    {
        _locations = locations;
        _departments = departments;
        _vendors = vendors;
    }

    public async Task<(string? VendorName, string? LocationName, string? DepartmentName)> GetNamesAsync(
        Asset asset, CancellationToken cancellationToken)
    {
        var vendor = asset.VendorId.HasValue
            ? await _vendors.GetByIdAsync(asset.VendorId.Value, cancellationToken)
            : null;
        var location = asset.LocationId.HasValue
            ? await _locations.GetByIdAsync(asset.LocationId.Value, cancellationToken)
            : null;
        var department = asset.DepartmentId.HasValue
            ? await _departments.GetByIdAsync(asset.DepartmentId.Value, cancellationToken)
            : null;
        return (vendor?.Name, location?.Name, department?.Name);
    }
}
