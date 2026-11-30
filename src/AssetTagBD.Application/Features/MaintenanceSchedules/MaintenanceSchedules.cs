using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Maintenance;
using AssetTagBD.Application.DTOs.MaintenanceSchedules;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.MaintenanceSchedules;

public sealed record GetMaintenanceSchedulesQuery(
    Guid? AssetId = null,
    bool? IsActive = null) : IRequest<Result<IReadOnlyList<MaintenanceScheduleDto>>>;

public sealed record CreateMaintenanceScheduleCommand(
    Guid AssetId,
    string Title,
    int IntervalDays,
    DateTime NextDueDate,
    bool IsActive = true) : IRequest<Result<MaintenanceScheduleDto>>;

public sealed record UpdateMaintenanceScheduleCommand(
    Guid Id,
    string Title,
    int IntervalDays,
    DateTime NextDueDate,
    bool IsActive) : IRequest<Result<MaintenanceScheduleDto>>;

public sealed record DeleteMaintenanceScheduleCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GenerateMaintenanceTicketCommand(Guid Id) : IRequest<Result<MaintenanceLogDto>>;

public sealed class GetMaintenanceSchedulesQueryValidator
    : AbstractValidator<GetMaintenanceSchedulesQuery>
{
    public GetMaintenanceSchedulesQueryValidator() =>
        RuleFor(x => x.AssetId).NotEmpty().When(x => x.AssetId.HasValue);
}

public sealed class CreateMaintenanceScheduleCommandValidator
    : AbstractValidator<CreateMaintenanceScheduleCommand>
{
    public CreateMaintenanceScheduleCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.IntervalDays).InclusiveBetween(1, 3650);
    }
}

public sealed class UpdateMaintenanceScheduleCommandValidator
    : AbstractValidator<UpdateMaintenanceScheduleCommand>
{
    public UpdateMaintenanceScheduleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.IntervalDays).InclusiveBetween(1, 3650);
    }
}

public sealed class DeleteMaintenanceScheduleCommandValidator
    : AbstractValidator<DeleteMaintenanceScheduleCommand>
{
    public DeleteMaintenanceScheduleCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GenerateMaintenanceTicketCommandValidator
    : AbstractValidator<GenerateMaintenanceTicketCommand>
{
    public GenerateMaintenanceTicketCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetMaintenanceSchedulesQueryHandler
    : IRequestHandler<GetMaintenanceSchedulesQuery, Result<IReadOnlyList<MaintenanceScheduleDto>>>
{
    private readonly IMaintenanceScheduleRepository _schedules;
    private readonly IAssetRepository _assets;

    public GetMaintenanceSchedulesQueryHandler(
        IMaintenanceScheduleRepository schedules, IAssetRepository assets)
    {
        _schedules = schedules;
        _assets = assets;
    }

    public async Task<Result<IReadOnlyList<MaintenanceScheduleDto>>> Handle(
        GetMaintenanceSchedulesQuery request, CancellationToken cancellationToken)
    {
        var all = (await _schedules.GetAllAsync(cancellationToken))
            .Where(x => (!request.AssetId.HasValue || x.AssetId == request.AssetId.Value) &&
                        (!request.IsActive.HasValue || x.IsActive == request.IsActive.Value))
            .OrderBy(x => x.NextDueDate)
            .ToList();
        var items = new List<MaintenanceScheduleDto>(all.Count);
        foreach (var schedule in all)
        {
            var asset = await _assets.GetByIdAsync(schedule.AssetId, cancellationToken);
            items.Add(MaintenanceScheduleDto.FromEntity(schedule, asset?.AssetTag, asset?.Name));
        }
        return Result.Success<IReadOnlyList<MaintenanceScheduleDto>>(items);
    }
}

public sealed class CreateMaintenanceScheduleCommandHandler
    : IRequestHandler<CreateMaintenanceScheduleCommand, Result<MaintenanceScheduleDto>>
{
    private readonly IMaintenanceScheduleRepository _schedules;
    private readonly IAssetRepository _assets;
    private readonly IUnitOfWork _unitOfWork;

    public CreateMaintenanceScheduleCommandHandler(
        IMaintenanceScheduleRepository schedules, IAssetRepository assets, IUnitOfWork unitOfWork)
    {
        _schedules = schedules;
        _assets = assets;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceScheduleDto>> Handle(
        CreateMaintenanceScheduleCommand request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetByIdAsync(request.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<MaintenanceScheduleDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        var schedule = new MaintenanceSchedule
        {
            TenantId = asset.TenantId,
            AssetId = asset.Id,
            Title = request.Title.Trim(),
            IntervalDays = request.IntervalDays,
            NextDueDate = request.NextDueDate.AsUtc(),
            IsActive = request.IsActive
        };

        await _schedules.AddAsync(schedule, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(MaintenanceScheduleDto.FromEntity(schedule));
    }
}

public sealed class UpdateMaintenanceScheduleCommandHandler
    : IRequestHandler<UpdateMaintenanceScheduleCommand, Result<MaintenanceScheduleDto>>
{
    private readonly IMaintenanceScheduleRepository _schedules;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMaintenanceScheduleCommandHandler(
        IMaintenanceScheduleRepository schedules, IUnitOfWork unitOfWork)
    {
        _schedules = schedules;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceScheduleDto>> Handle(
        UpdateMaintenanceScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await _schedules.GetByIdAsync(request.Id, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<MaintenanceScheduleDto>(
                AppErrors.NotFound("Maintenance schedule", request.Id));
        }

        schedule.Title = request.Title.Trim();
        schedule.IntervalDays = request.IntervalDays;
        schedule.NextDueDate = request.NextDueDate.AsUtc();
        schedule.IsActive = request.IsActive;

        _schedules.Update(schedule);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(MaintenanceScheduleDto.FromEntity(schedule));
    }
}

public sealed class DeleteMaintenanceScheduleCommandHandler
    : IRequestHandler<DeleteMaintenanceScheduleCommand, Result<bool>>
{
    private readonly IMaintenanceScheduleRepository _schedules;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMaintenanceScheduleCommandHandler(
        IMaintenanceScheduleRepository schedules, IUnitOfWork unitOfWork)
    {
        _schedules = schedules;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteMaintenanceScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await _schedules.GetByIdAsync(request.Id, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Maintenance schedule", request.Id));
        }

        _schedules.Remove(schedule);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GenerateMaintenanceTicketCommandHandler
    : IRequestHandler<GenerateMaintenanceTicketCommand, Result<MaintenanceLogDto>>
{
    private readonly IMaintenanceScheduleRepository _schedules;
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;
    private readonly IMaintenanceLogRepository _logs;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public GenerateMaintenanceTicketCommandHandler(
        IMaintenanceScheduleRepository schedules,
        IAssetRepository assets,
        IUserRepository users,
        IMaintenanceLogRepository logs,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _schedules = schedules;
        _assets = assets;
        _users = users;
        _logs = logs;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<MaintenanceLogDto>> Handle(
        GenerateMaintenanceTicketCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<MaintenanceLogDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var schedule = await _schedules.GetByIdAsync(request.Id, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<MaintenanceLogDto>(
                AppErrors.NotFound("Maintenance schedule", request.Id));
        }

        var existingLogs = await _logs.GetByAssetIdAsync(schedule.AssetId, cancellationToken);
        var open = existingLogs.FirstOrDefault(log =>
            log.ScheduleId == schedule.Id && log.Status != MaintenanceStatus.Resolved);
        if (open is not null)
        {
            return Result.Success(MaintenanceLogDto.FromEntity(open));
        }

        var asset = await _assets.GetByIdAsync(schedule.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<MaintenanceLogDto>(AppErrors.NotFound("Asset", schedule.AssetId));
        }
        if (asset.Status is AssetStatus.Disposed or AssetStatus.Retired)
        {
            return Result.Failure<MaintenanceLogDto>(AppErrors.Conflict(
                "Maintenance cannot be scheduled for a disposed or retired asset."));
        }

        var reporter = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (reporter is null)
        {
            return Result.Failure<MaintenanceLogDto>(AppErrors.Unauthorized("The current user no longer exists."));
        }

        var log = new MaintenanceLog
        {
            TenantId = schedule.TenantId,
            AssetId = asset.Id,
            Asset = asset,
            ReportedByUserId = reporter.Id,
            ReportedByUser = reporter,
            IssueDescription = schedule.Title,
            Status = MaintenanceStatus.Reported,
            ScheduleId = schedule.Id,
            DueDate = schedule.NextDueDate.AsUtc(),
            CreatedAt = DateTime.UtcNow
        };

        schedule.LastGeneratedAt = DateTime.UtcNow;
        schedule.NextDueDate = schedule.NextDueDate.AddDays(schedule.IntervalDays);
        asset.Status = AssetStatus.UnderMaintenance;

        await _logs.AddAsync(log, cancellationToken);
        _schedules.Update(schedule);
        _assets.Update(asset);

        await _outbox.EnqueueAsync(
            "webhook:MaintenanceReported",
            new { LogId = log.Id, AssetId = asset.Id, asset.AssetTag },
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(MaintenanceLogDto.FromEntity(log));
    }
}
