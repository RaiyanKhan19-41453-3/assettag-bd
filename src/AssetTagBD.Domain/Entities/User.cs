using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

/// <summary>
/// A person who uses the system. Employees can be assigned assets, IT Managers
/// manage assets/assignments and SuperAdmins administer the whole tenant.
/// </summary>
public class User : BaseEntity
{
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Incremented on password reset so previously issued access tokens stop validating.</summary>
    public int TokenVersion { get; set; } = 1;

    public UserRole Role { get; set; } = UserRole.Employee;

    public string? Department { get; set; }

    public Guid? DepartmentId { get; set; }

    public string? SsoProvider { get; set; }

    public string? SsoSubject { get; set; }

    public bool TwoFactorEnabled { get; set; }

    /// <summary>TOTP secret. Redacted from logs; never returned by any API.</summary>
    public string? TwoFactorSecret { get; set; }

    /// <summary>Deactivated accounts cannot sign in and their existing tokens stop
    /// validating immediately (checked during JWT validation).</summary>
    public bool IsActive { get; set; } = true;

    public DateTime? DeactivatedAt { get; set; }

    /// <summary>Set only after a single-use verification token is confirmed.</summary>
    public bool EmailVerified { get; set; }

    /// <summary>The organisation this user belongs to.</summary>
    public Guid TenantId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Concurrency token for last-admin/active/role invariants under races.</summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Navigation properties
    public Tenant Tenant { get; set; } = null!;

    public ICollection<Assignment> AssignedAssets { get; set; } = new List<Assignment>();

    public ICollection<Assignment> MadeAssignments { get; set; } = new List<Assignment>();

    public ICollection<MaintenanceLog> ReportedMaintenanceLogs { get; set; } = new List<MaintenanceLog>();
}
