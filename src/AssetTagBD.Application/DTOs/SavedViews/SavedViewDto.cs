using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.SavedViews;

public sealed record SavedViewDto(
    Guid Id,
    Guid UserId,
    string Name,
    string FiltersJson,
    bool IsShared)
{
    public static SavedViewDto FromEntity(SavedView view) => new(
        view.Id, view.UserId, view.Name, view.FiltersJson, view.IsShared);
}
