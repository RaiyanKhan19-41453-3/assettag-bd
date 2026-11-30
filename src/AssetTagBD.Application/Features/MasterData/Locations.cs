using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.MasterData;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.MasterData;

public sealed record CreateLocationCommand(
    string Name,
    string? Code,
    string? Address,
    Guid? ParentId,
    bool IsActive = true) : IRequest<Result<LocationDto>>;

public sealed record UpdateLocationCommand(
    Guid Id,
    string Name,
    string? Code,
    string? Address,
    Guid? ParentId,
    bool IsActive) : IRequest<Result<LocationDto>>;

public sealed record DeleteLocationCommand(Guid Id) : IRequest<Result<bool>>;

public sealed record GetLocationsQuery(
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<PagedResult<LocationDto>>>;

public sealed record GetLocationByIdQuery(Guid Id) : IRequest<Result<LocationDto>>;

public sealed class CreateLocationCommandValidator : AbstractValidator<CreateLocationCommand>
{
    public CreateLocationCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class UpdateLocationCommandValidator : AbstractValidator<UpdateLocationCommand>
{
    public UpdateLocationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(500);
    }
}

public sealed class DeleteLocationCommandValidator : AbstractValidator<DeleteLocationCommand>
{
    public DeleteLocationCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetLocationsQueryValidator : AbstractValidator<GetLocationsQuery>
{
    public GetLocationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetLocationByIdQueryValidator : AbstractValidator<GetLocationByIdQuery>
{
    public GetLocationByIdQueryValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CreateLocationCommandHandler
    : IRequestHandler<CreateLocationCommand, Result<LocationDto>>
{
    private readonly ILocationRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateLocationCommandHandler(
        ILocationRepository repository, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<LocationDto>> Handle(
        CreateLocationCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<LocationDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), null, cancellationToken))
        {
            return Result.Failure<LocationDto>(AppErrors.Conflict("A location with this name already exists."));
        }

        if (request.ParentId.HasValue &&
            await _repository.GetByIdAsync(request.ParentId.Value, cancellationToken) is null)
        {
            return Result.Failure<LocationDto>(AppErrors.NotFound("Location", request.ParentId.Value));
        }

        var entity = new Location
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            ParentId = request.ParentId,
            IsActive = request.IsActive
        };

        await _repository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(LocationDto.FromEntity(entity));
    }
}

public sealed class UpdateLocationCommandHandler
    : IRequestHandler<UpdateLocationCommand, Result<LocationDto>>
{
    private readonly ILocationRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateLocationCommandHandler(ILocationRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<LocationDto>> Handle(
        UpdateLocationCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<LocationDto>(AppErrors.NotFound("Location", request.Id));
        }

        if (await _repository.NameExistsAsync(request.Name.Trim(), request.Id, cancellationToken))
        {
            return Result.Failure<LocationDto>(AppErrors.Conflict("A location with this name already exists."));
        }

        if (request.ParentId == request.Id)
        {
            return Result.Failure<LocationDto>(AppErrors.Conflict("A location cannot be its own parent."));
        }

        if (request.ParentId.HasValue &&
            await _repository.GetByIdAsync(request.ParentId.Value, cancellationToken) is null)
        {
            return Result.Failure<LocationDto>(AppErrors.NotFound("Location", request.ParentId.Value));
        }

        entity.Name = request.Name.Trim();
        entity.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        entity.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        entity.ParentId = request.ParentId;
        entity.IsActive = request.IsActive;

        _repository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(LocationDto.FromEntity(entity));
    }
}

public sealed class DeleteLocationCommandHandler : IRequestHandler<DeleteLocationCommand, Result<bool>>
{
    private readonly ILocationRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteLocationCommandHandler(ILocationRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteLocationCommand request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Location", request.Id));
        }

        _repository.Remove(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}

public sealed class GetLocationsQueryHandler
    : IRequestHandler<GetLocationsQuery, Result<PagedResult<LocationDto>>>
{
    private readonly ILocationRepository _repository;

    public GetLocationsQueryHandler(ILocationRepository repository) => _repository = repository;

    public async Task<Result<PagedResult<LocationDto>>> Handle(
        GetLocationsQuery request, CancellationToken cancellationToken)
    {
        var all = (await _repository.GetAllAsync(cancellationToken))
            .Where(x => !request.IsActive.HasValue || x.IsActive == request.IsActive.Value)
            .OrderBy(x => x.Name)
            .ToList();
        var items = all.Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(LocationDto.FromEntity)
            .ToList();
        return Result.Success(PagedResult<LocationDto>.Create(
            items, request.PageNumber, request.PageSize, all.Count));
    }
}

public sealed class GetLocationByIdQueryHandler
    : IRequestHandler<GetLocationByIdQuery, Result<LocationDto>>
{
    private readonly ILocationRepository _repository;

    public GetLocationByIdQueryHandler(ILocationRepository repository) => _repository = repository;

    public async Task<Result<LocationDto>> Handle(
        GetLocationByIdQuery request, CancellationToken cancellationToken)
    {
        var entity = await _repository.GetByIdAsync(request.Id, cancellationToken);
        return entity is null
            ? Result.Failure<LocationDto>(AppErrors.NotFound("Location", request.Id))
            : Result.Success(LocationDto.FromEntity(entity));
    }
}
