using System.Security.Cryptography;
using System.Text.Json;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Hris;
using AssetTagBD.Application.Features.Platform;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Hris;

public sealed record HrisSyncCommand(
    HrisSyncUserInput[] Users,
    bool DeactivateMissing = false) : IRequest<Result<HrisSyncResultDto>>;

public sealed record GetHrisSyncRunsQuery() : IRequest<Result<IReadOnlyList<HrisSyncResultDto>>>;

public sealed class HrisSyncCommandValidator : AbstractValidator<HrisSyncCommand>
{
    public HrisSyncCommandValidator()
    {
        RuleFor(x => x.Users).NotNull().Must(x => x.Length <= 1000)
            .WithMessage("An HRIS sync accepts at most 1000 rows.");
        RuleFor(x => x.Users).Must(users => users is null || users.All(row => row is not null))
            .WithMessage("Users[] cannot contain null rows.");
    }
}

public sealed class GetHrisSyncRunsQueryHandler
    : IRequestHandler<GetHrisSyncRunsQuery, Result<IReadOnlyList<HrisSyncResultDto>>>
{
    private readonly IHrisSyncRunRepository _runs;

    public GetHrisSyncRunsQueryHandler(IHrisSyncRunRepository runs) => _runs = runs;

    public async Task<Result<IReadOnlyList<HrisSyncResultDto>>> Handle(
        GetHrisSyncRunsQuery request, CancellationToken cancellationToken)
    {
        var items = (await _runs.GetAllAsync(cancellationToken))
            .OrderByDescending(x => x.StartedAt).ThenBy(x => x.Id)
            .Select(HrisSyncResultDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<HrisSyncResultDto>>(items);
    }
}

public sealed class HrisSyncCommandHandler
    : IRequestHandler<HrisSyncCommand, Result<HrisSyncResultDto>>
{
    private readonly IHrisSyncRunRepository _runs;
    private readonly IUserRepository _users;
    private readonly IDepartmentRepository _departments;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServiceProvider _services;

    public HrisSyncCommandHandler(
        IHrisSyncRunRepository runs,
        IUserRepository users,
        IDepartmentRepository departments,
        IPasswordHasher passwordHasher,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork,
        IServiceProvider services)
    {
        _runs = runs;
        _users = users;
        _departments = departments;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _services = services;
    }

    public async Task<Result<HrisSyncResultDto>> Handle(
        HrisSyncCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue || !_currentUser.UserId.HasValue)
        {
            return Result.Failure<HrisSyncResultDto>(
                AppErrors.Unauthorized("An active tenant and signed-in user are required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var callerId = _currentUser.UserId.Value;
        var now = DateTime.UtcNow;

        var run = new HrisSyncRun
        {
            TenantId = tenantId,
            StartedAt = now,
            InitiatedByUserId = callerId,
            Status = "Running"
        };
        await _runs.AddAsync(run, cancellationToken);

        var errors = new List<string>();
        var processedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tenantUsers = (await _users.GetAllAsync(cancellationToken)).ToList();
        var departments = (await _departments.GetAllAsync(cancellationToken)).ToList();
        var (maxUsers, _) = await PlanLimits.ResolveAsync(_services, cancellationToken);
        var activeUsers = tenantUsers.Count(x => x.IsActive);
        var created = 0;

        // Serialize user quota + last-admin invariants across HRIS syncs/users.
        await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{tenantId}:max-users", cancellationToken);
        await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{tenantId}:superadmins", cancellationToken);
        var updated = 0;
        var deactivated = 0;
        var skipped = 0;

        for (var index = 0; index < request.Users.Length; index++)
        {
            var row = request.Users[index];
            var label = $"Row {index + 1}";
            if (row is null)
            {
                skipped++;
                AddError(errors, $"{label}: null row was skipped.");
                continue;
            }

            var email = row.Email?.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(email) || email.Length > 256 ||
                !email.Contains('@') || email.StartsWith('@') || email.EndsWith('@'))
            {
                skipped++;
                AddError(errors, $"{label}: invalid email.");
                continue;
            }

            if (!processedEmails.Add(email))
            {
                skipped++;
                AddError(errors, $"{label}: duplicate email '{email}'.");
                continue;
            }

            var fullName = row.FullName?.Trim();
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150)
            {
                skipped++;
                AddError(errors, $"{label}: invalid full name.");
                continue;
            }

            UserRole? role = null;
            if (!string.IsNullOrWhiteSpace(row.Role))
            {
                if (!Enum.TryParse<UserRole>(row.Role.Trim(), ignoreCase: true, out var parsed) ||
                    !Enum.IsDefined(parsed))
                {
                    skipped++;
                    AddError(errors, $"{label}: unknown role '{row.Role}'.");
                    continue;
                }
                if (parsed == UserRole.SuperAdmin)
                {
                    skipped++;
                    AddError(errors, $"{label}: SuperAdmin cannot be assigned through HRIS sync.");
                    continue;
                }
                role = parsed;
            }

            Guid? departmentId = null;
            if (!string.IsNullOrWhiteSpace(row.DepartmentName))
            {
                var name = row.DepartmentName.Trim();
                if (name.Length > 200) name = name[..200];
                var department = departments.FirstOrDefault(x =>
                    string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                if (department is null)
                {
                    department = new Department
                    {
                        TenantId = tenantId,
                        Name = name,
                        IsActive = true
                    };
                    await _departments.AddAsync(department, cancellationToken);
                    departments.Add(department);
                }
                departmentId = department.Id;
            }

            var existing = await _users.GetByEmailAsync(email, cancellationToken);
            if (existing is null)
            {
                // Emails are globally unique because login uses email alone. A row
                // owned by another tenant must never be overwritten or duplicated.
                if (await _users.EmailExistsGloballyAsync(email, cancellationToken))
                {
                    skipped++;
                    AddError(errors, $"{label}: email '{email}' belongs to another tenant.");
                    continue;
                }

                var isActive = row.Active ?? true;
                // Quota is counted against active users, matching reactivation.
                if (isActive && activeUsers >= maxUsers)
                {
                    skipped++;
                    AddError(errors, $"{label}: plan limit of {maxUsers} active users reached.");
                    continue;
                }

                var user = new User
                {
                    TenantId = tenantId,
                    Email = email,
                    FullName = fullName,
                    Role = role ?? UserRole.Employee,
                    // Users.Department is capped at 150 characters.
                    Department = TruncateDepartment(row.DepartmentName),
                    DepartmentId = departmentId,
                    PasswordHash = _passwordHasher.Hash(GeneratePassword()),
                    IsActive = isActive,
                    CreatedAt = now
                };
                await _users.AddAsync(user, cancellationToken);
                tenantUsers.Add(user);
                if (isActive) activeUsers++;
                created++;
                continue;
            }

            var tracked = await _users.GetByIdAsync(existing.Id, cancellationToken);
            if (tracked is null)
            {
                skipped++;
                AddError(errors, $"{label}: user could not be loaded for update.");
                continue;
            }

            // Reactivating an inactive account consumes the same quota as a new hire.
            if (row.Active.HasValue && row.Active.Value && !tracked.IsActive &&
                activeUsers >= maxUsers)
            {
                skipped++;
                AddError(errors, $"{label}: plan limit of {maxUsers} active users reached.");
                continue;
            }

            tracked.FullName = fullName;
            if (departmentId.HasValue) tracked.DepartmentId = departmentId;
            if (!string.IsNullOrWhiteSpace(row.DepartmentName))
            {
                tracked.Department = TruncateDepartment(row.DepartmentName);
            }
            // Never create or promote a SuperAdmin through this integration, and
            // never demote an existing one either.
            if (role.HasValue && tracked.Role != UserRole.SuperAdmin)
            {
                tracked.Role = role.Value;
            }

            if (row.Active.HasValue && !row.Active.Value)
            {
                if (tracked.Id == callerId)
                {
                    AddError(errors, $"{label}: the current user cannot be deactivated.");
                }
                else if (tracked.Role == UserRole.SuperAdmin &&
                         !HasOtherActiveSuperAdmin(tenantUsers, tracked.Id))
                {
                    AddError(errors, $"{label}: the last active SuperAdmin cannot be deactivated.");
                }
                else if (tracked.IsActive)
                {
                    tracked.IsActive = false;
                    tracked.DeactivatedAt = now;
                    tracked.TokenVersion++;
                    MarkInactive(tenantUsers, tracked.Id);
                    activeUsers--;
                    deactivated++;
                }
            }
            else if (row.Active.HasValue && row.Active.Value && !tracked.IsActive)
            {
                tracked.IsActive = true;
                tracked.DeactivatedAt = null;
                tracked.TokenVersion++;
                activeUsers++;
            }

            _users.Update(tracked);
            updated++;
        }

        if (request.DeactivateMissing)
        {
            foreach (var candidate in tenantUsers.Where(x => x.IsActive).ToList())
            {
                if (processedEmails.Contains(candidate.Email) || candidate.Id == callerId) continue;
                if (candidate.Role == UserRole.SuperAdmin &&
                    !HasOtherActiveSuperAdmin(tenantUsers, candidate.Id)) continue;

                var tracked = await _users.GetByIdAsync(candidate.Id, cancellationToken);
                if (tracked is null || !tracked.IsActive) continue;

                tracked.IsActive = false;
                tracked.DeactivatedAt = now;
                tracked.TokenVersion++;
                _users.Update(tracked);
                MarkInactive(tenantUsers, tracked.Id);
                activeUsers--;
                deactivated++;
            }
        }

        run.Created = created;
        run.Updated = updated;
        run.Deactivated = deactivated;
        run.Skipped = skipped;
        run.ErrorsJson = SerializeErrors(errors);
        run.FinishedAt = DateTime.UtcNow;
        run.Status = "Completed";

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(HrisSyncResultDto.FromEntity(run));
    }

    private static bool HasOtherActiveSuperAdmin(IEnumerable<User> users, Guid exceptUserId) =>
        users.Any(x => x.Id != exceptUserId && x.IsActive && x.Role == UserRole.SuperAdmin);

    private static void MarkInactive(IEnumerable<User> users, Guid userId)
    {
        var user = users.FirstOrDefault(x => x.Id == userId);
        if (user is not null) user.IsActive = false;
    }

    private static string GeneratePassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));

    private static void AddError(List<string> errors, string message) =>
        errors.Add(message.Length <= 400 ? message : message[..400]);

    /// <summary>Users.Department is limited to 150 characters by the schema.</summary>
    private static string? TruncateDepartment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= 150 ? trimmed : trimmed[..150];
    }

    /// <summary>ErrorsJson is a varchar(4000) column. Keep the oldest errors and
    /// drop the newest ones (with a summary) until the serialized JSON fits.</summary>
    private static string? SerializeErrors(IReadOnlyList<string> errors)
    {
        if (errors.Count == 0) return null;

        var kept = new List<string>(errors);
        while (kept.Count > 0)
        {
            var candidate = new List<string>(kept);
            var omitted = errors.Count - kept.Count;
            if (omitted > 0) candidate.Add($"... {omitted} more error(s) truncated.");
            var json = JsonSerializer.Serialize(candidate);
            if (json.Length <= 4000) return json;
            kept.RemoveAt(kept.Count - 1);
        }

        const string fallback = "[\"Error details truncated.\"]";
        return fallback;
    }
}
