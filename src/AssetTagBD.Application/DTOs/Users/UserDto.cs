using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.Users;

public sealed record UserDto(
    Guid Id,
    string FullName,
    string Email,
    UserRole Role,
    string? Department,
    Guid? DepartmentId = null,
    bool TwoFactorEnabled = false,
    bool IsActive = true,
    bool EmailVerified = false,
    DateTime? DeactivatedAt = null)
{
    public static UserDto FromEntity(User user) =>
        new(user.Id, user.FullName, user.Email, user.Role, user.Department,
            user.DepartmentId, user.TwoFactorEnabled, user.IsActive,
            user.EmailVerified, user.DeactivatedAt);
}
