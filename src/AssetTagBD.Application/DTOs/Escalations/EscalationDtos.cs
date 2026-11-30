using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.Escalations;

public sealed record EscalationPolicyDto(
    Guid Id,
    string Name,
    string EntityType,
    int WarningHours,
    int BreachHours,
    Guid EscalateToUserId,
    bool IsActive)
{
    public static EscalationPolicyDto FromEntity(EscalationPolicy policy) => new(
        policy.Id, policy.Name, policy.EntityType, policy.WarningHours,
        policy.BreachHours, policy.EscalateToUserId, policy.IsActive);
}

public sealed record DelegationDto(
    Guid Id,
    Guid FromUserId,
    Guid ToUserId,
    DateTime StartsAt,
    DateTime EndsAt,
    string? Reason,
    bool IsActive)
{
    public static DelegationDto FromEntity(Delegation delegation) => new(
        delegation.Id, delegation.FromUserId, delegation.ToUserId,
        delegation.StartsAt, delegation.EndsAt, delegation.Reason, delegation.IsActive);
}

public sealed record EscalationRecordDto(
    Guid Id,
    string EntityType,
    Guid EntityId,
    string Level,
    Guid? NotifiedUserId,
    DateTime CreatedAt)
{
    public static EscalationRecordDto FromEntity(EscalationRecord record) => new(
        record.Id, record.EntityType, record.EntityId, record.Level,
        record.NotifiedUserId, record.CreatedAt);
}
